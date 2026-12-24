using Kumunita.Core;
using Kumunita.Core.Authorization;
using Kumunita.Core.Identity;
using Kumunita.Core.Posts;
using Kumunita.Core.UserInfo;
using Marten;
using Marten.Services;
using Xunit;
using AccessAudit = Kumunita.Core.Authorization.AccessAudit;
using AccessOutcome = Kumunita.Core.Authorization.AccessOutcome;
using AccessVia = Kumunita.Core.Authorization.AccessVia;

namespace Kumunita.Core.Tests.Posts;

/// <summary>
/// The <c>ActedById</c> (additive, ADR 0004 §B.1) batch-1 write lanes — the
/// managed-account helper seam's write side. The pair shape is the FD2 shape
/// (plan FD2, ADR 0308 D4 as written): while a helper acts for a managed
/// account, a post's <c>AuthorId</c> is the **managed account** and its
/// <c>ActedById</c> is the **helper**; the write lane resolves the pair
/// through the shared <see cref="IActingAuthorship"/> seam, which re-checks
/// the live grant's scope per call (invariant C-4) — an action the grant does
/// not carry refuses at the write seam. The acting-as state is read from the
/// request-scoped <see cref="IActingAsContext"/> seam, never an identity claim
/// (the thin-token invariant, ADR 0308 D9 + ADR 0001 §B).
/// <para>
/// Same harness shape as <c>ActingAsGrantResolutionTests</c> /
/// <c>PostServiceTests</c>: a fresh scratch Postgres DB per test
/// (<see cref="PostgresFixture.NewDatabaseAsync"/>), the Marten store
/// bootstrapped with the features + doc registrations, applied via
/// <c>ApplyAllConfiguredChangesToDatabaseAsync</c>. The batch-1 lanes: the
/// community-post create lane (<c>PostService.CreatePostAsync</c>), the reply
/// lane (<c>PostService.CreateReplyAsync</c>, lane-neutral — community +
/// group replies share it), and the group-post create lane
/// (<c>GroupPostService.CreateGroupPostAsync</c>). Round 3 (G07b/G07c)
/// extends the same harness to the edit/delete editor-resolution lanes
/// (GD1/GD2): the shared post + reply edit/delete (G07b) and the
/// group-post edit lane (<c>GroupPostService.UpdateGroupPostAsync</c>,
/// G07c).
/// </para>
/// </summary>
public class ActedByIdWriteLaneTests(PostgresFixture fixture)
{
    // The acting pair, pinned here once: the signed-in principal (the helper /
    // the actorId the write lane receives) and the managed account the helper
    // acts for (the acting-as marker / IActingAsContext).
    private const string Helper = "u-helper-acted";
    private const string Managed = "u-acting-managed";

    // The acting write seam, composed over the live services exactly like the
    // DI registration wires it: the marker + the shared acting-as authorship
    // seam (which re-checks the live grant per call, invariant C-4). Without
    // the seam the lanes fall back to the legacy no-seam posture, so the acting
    // tests must supply it.
    private static IActingAuthorship NewSeam(IDocumentStore store, string? actingAsOwnerId)
        => new Kumunita.Core.Authorization.ActingAuthorship(
            new MutableActingAsContext(actingAsOwnerId), new UserInfoService(store));

    // ── 1 — acting community post stores the FD2 pair ───────────────────────

    [Fact(DisplayName = "CreatePostAsync: acting post stores AuthorId=managed and ActedById=helper (FD2)")]
    public async Task CreatePostAsync_WhileActing_StoresBothIds()
    {
        var store = await BootStoreAsync();
        var (userInfo, _, _) = Services(store, actingAsOwnerId: Managed);
        // The acting write seam needs a live grant carrying `post` — otherwise
        // the write lane refuses (the seam re-checks the grant per call).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var svc = new PostService(userInfo, new AuthorizationService(store, userInfo), store, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));
        var roles = new HashSet<string> { Roles.GlobalAdmin }; // the posting-right gate bypass

        var post = await RunInSession(store, s => svc.CreatePostAsync(
            new PostDraft("c-acted-post", "Acting title", "body acted", Audience(GrantKind.User, "u-member")),
            Helper, roles, s));

        // The FD2 pair (ADR 0308 D4 as written): AuthorId = the managed account
        // (the author IS the managed person) and ActedById = the helper (recorded
        // as having acted). The display contract's "· via {helper}" render keys
        // off this pair (the _Byline unit resolves the helper's display name).
        Assert.Equal(Managed, post.AuthorId);
        Assert.Equal(Helper, post.ActedById);

        // Persisted — read back through a fresh query session.
        var loaded = await LoadPostAsync(store, post.Id);
        Assert.Equal(Managed, loaded.AuthorId);
        Assert.Equal(Helper, loaded.ActedById);
    }

    // ── 1b — the unticked action refuses at the write seam ─────────────────

    [Fact(DisplayName = "CreatePostAsync: a narrowed grant without `post` refuses + writes the delegation.resolve deny row")]
    public async Task CreatePostAsync_UntickedPostAction_RefusesWithAuditRow()
    {
        var store = await BootStoreAsync();
        var (userInfo, _, _) = Services(store, actingAsOwnerId: Managed);
        // A narrowed grant: the helper may read but not post — the unticked
        // action must refuse at the write seam (invariant C-4: the live grant
        // is re-resolved per call, never trusted from an earlier gate).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed,
            scope: [HelperScope.HelperActionId.Read]);
        var svc = new PostService(userInfo, new AuthorizationService(store, userInfo), store, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));
        var roles = new HashSet<string> { Roles.GlobalAdmin }; // the posting-right gate bypass

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => RunInSession(store, s => svc.CreatePostAsync(
                new PostDraft("c-acted-post", "Acting title", "body acted", Audience(GrantKind.User, "u-member")),
                Helper, roles, s)));

        // The refusal's record (audit-by-default): CanActForAsync's posture —
        // one delegation.resolve row, Outcome Deny, Via Delegation. Asserted
        // from a fresh query session so the row is the committed one.
        var ct = TestContext.Current.CancellationToken;
        await using var read = store.QuerySession();
        var rows = await read.Query<AccessAudit>()
            .Where(a => a.Action == "delegation.resolve")
            .ToListAsync(ct);
        Assert.Single(rows);
        Assert.Equal(AccessOutcome.Deny, rows[0].Outcome);
        Assert.Equal(AccessVia.Delegation, rows[0].Via);
        Assert.Equal(Helper, rows[0].ActorId);
        Assert.Equal(Managed, rows[0].EffectivePrincipalId);
    }

    // ── 2 — no switch: the author is themself (ActedById null) ─────────────

    [Fact(DisplayName = "CreatePostAsync: no acting-as marker keeps ActedById null (the helper is themself)")]
    public async Task CreatePostAsync_WithoutSwitch_StoresNullActedById()
    {
        var store = await BootStoreAsync();
        var (userInfo, _, _) = Services(store, actingAsOwnerId: null);
        var svc = new PostService(userInfo, new AuthorizationService(store, userInfo), store, actingAs: new MutableActingAsContext(null), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!)); // no switch — the default no-marker posture
        var roles = new HashSet<string> { Roles.GlobalAdmin };

        var post = await RunInSession(store, s => svc.CreatePostAsync(
            new PostDraft("c-acted-post", "Own title", "body own", Audience(GrantKind.User, "u-member")),
            Helper, roles, s));

        Assert.Equal(Helper, post.AuthorId);
        Assert.Null(post.ActedById);

        var loaded = await LoadPostAsync(store, post.Id);
        Assert.Null(loaded.ActedById);
    }

    // ── 3 — no seam supplied (legacy positional construction): null ─────────

    [Fact(DisplayName = "CreatePostAsync: no IActingAsContext seam keeps ActedById null (additive, CS1736 shape)")]
    public async Task CreatePostAsync_WithoutSeam_StoresNullActedById()
    {
        var store = await BootStoreAsync();
        var (userInfo, _, _) = Services(store, actingAsOwnerId: null);
        // The legacy positional shape (userInfo, authz, store) — no acting-as
        // seam. The helper is themself; ActedById stays null (the additive
        // default — no existing call site's meaning changes).
        var svc = new PostService(userInfo, new AuthorizationService(store, userInfo), store, actingAs: new Kumunita.Core.Authorization.NoActingAsContext(), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!));
        var roles = new HashSet<string> { Roles.GlobalAdmin };

        var post = await RunInSession(store, s => svc.CreatePostAsync(
            new PostDraft("c-acted-post", "Own title", "body own", Audience(GrantKind.User, "u-member")),
            Helper, roles, s));

        Assert.Equal(Helper, post.AuthorId);
        Assert.Null(post.ActedById);
    }

    // ── 4 — acting reply stores the FD2 pair ───────────────────────────────

    [Fact(DisplayName = "CreateReplyAsync: acting reply stores AuthorId=managed and ActedById=helper (FD2)")]
    public async Task CreateReplyAsync_WhileActing_StoresBothIds()
    {
        var store = await BootStoreAsync();
        var (userInfo, _, _) = Services(store, actingAsOwnerId: null);
        // The acting write seam needs a live grant carrying `reply` — otherwise
        // the write lane refuses (the seam re-checks the grant per call).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var svc = new PostService(userInfo, new AuthorizationService(store, userInfo), store, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));

        // The reply lane is lane-neutral (community + group replies share it),
        // so the parent post carries the acting-as state regardless of lane.
        var parent = new Post
        {
            Id = "acted-reply-parent", ComponentId = "c-acted-reply", AuthorId = "u-parent-author",
            Body = "parent body", Created = DateTimeOffset.UtcNow,
            Audience = Audience(GrantKind.User, "u-member"),
        };
        await Plant(store, parent);

        var reply = await RunInSession(store, s => svc.CreateReplyAsync(
            parent.Id, Helper, "reply acted", s));

        // The FD2 pair: AuthorId = the managed account, ActedById = the helper.
        Assert.Equal(Managed, reply.AuthorId);
        Assert.Equal(Helper, reply.ActedById);

        var loaded = await LoadReplyAsync(store, reply.Id);
        Assert.Equal(Managed, loaded.AuthorId);
        Assert.Equal(Helper, loaded.ActedById);
    }

    // ── 5 — acting group post stores the FD2 pair ──────────────────────────

    [Fact(DisplayName = "CreateGroupPostAsync: acting group post stores AuthorId=managed and ActedById=helper (FD2)")]
    public async Task CreateGroupPostAsync_WhileActing_StoresBothIds()
    {
        var store = await BootStoreAsync();
        var (userInfo, _, _) = Services(store, actingAsOwnerId: null);
        // The acting write seam needs a live grant carrying `post` — otherwise
        // the write lane refuses (the seam re-checks the grant per call).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var svc = new PostService(userInfo, new AuthorizationService(store, userInfo), store, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));

        // The group-lane create gate is the group-lane decision (G·3): the
        // **actor** must be a member of the group. The acting-as marker does not
        // grant group membership (the group lane's membership is the actor's own
        // standing — G·1/G·4), so the helper is added as a member first.
        var group = await userInfo.CreateGroupAsync(Managed, "Acted group", null);
        await userInfo.AddGroupMemberAsync(group.Id, Helper, addedBy: Managed);

        var post = await RunInSession(store, s => svc.CreateGroupPostAsync(
            new GroupPostDraft(group.Id, "Acting group title", "body acted"),
            Helper, s));

        // The FD2 pair: AuthorId = the managed account, ActedById = the helper.
        Assert.Equal(Managed, post.AuthorId);
        Assert.Equal(Helper, post.ActedById);

        var loaded = await LoadPostAsync(store, post.Id);
        Assert.Equal(Managed, loaded.AuthorId);
        Assert.Equal(Helper, loaded.ActedById);
    }

    // ── 6 — marker equal to the actor: no pair (the author is themself) ─────

    [Fact(DisplayName = "CreatePostAsync: acting-as marker naming the actor itself leaves ActedById null")]
    public async Task CreatePostAsync_MarkerNamesTheActor_StoresNullActedById()
    {
        var store = await BootStoreAsync();
        var (userInfo, _, _) = Services(store, actingAsOwnerId: null);
        // The marker names the actor itself — no switch happened; the author is
        // themself and the pair never diverges (ADR 0308 D4: the display
        // contract renders "· via {helper}" only when the two differ).
        var svc = new PostService(userInfo, new AuthorizationService(store, userInfo), store, actingAs: new MutableActingAsContext(Helper), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!));
        var roles = new HashSet<string> { Roles.GlobalAdmin };

        var post = await RunInSession(store, s => svc.CreatePostAsync(
            new PostDraft("c-acted-post", "Own title", "body own", Audience(GrantKind.User, "u-member")),
            Helper, roles, s));

        Assert.Equal(Helper, post.AuthorId);
        Assert.Null(post.ActedById);
    }

    // ── 7 — no seam means the pair never diverges, across all lanes ─────────

    [Fact(DisplayName = "All three batch-1 lanes: the no-seam default keeps ActedById null on every surface")]
    public async Task AllBatch1Lanes_NoSeam_StoresNullActedById()
    {
        var store = await BootStoreAsync();
        var (userInfo, _, _) = Services(store, actingAsOwnerId: null);
        // The legacy positional construction (no acting-as seam) — the default
        // no-marker posture on every batch-1 surface.
        var svc = new PostService(userInfo, new AuthorizationService(store, userInfo), store, actingAs: new Kumunita.Core.Authorization.NoActingAsContext(), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!));
        var roles = new HashSet<string> { Roles.GlobalAdmin };

        var post = await RunInSession(store, s => svc.CreatePostAsync(
            new PostDraft("c-acted-post", "Title", "body", Audience(GrantKind.User, "u-member")),
            Helper, roles, s));
        Assert.Null(post.ActedById);

        var reply = await RunInSession(store, s => svc.CreateReplyAsync(
            post.Id, Helper, "reply", s));
        Assert.Null(reply.ActedById);

        var group = await userInfo.CreateGroupAsync(Helper, "G", null);
        var groupPost = await RunInSession(store, s => svc.CreateGroupPostAsync(
            new GroupPostDraft(group.Id, "Title", "body"), Helper, s));
        Assert.Null(groupPost.ActedById);
    }

    // ── 8 — G07b: post and reply edit/delete resolve the editor (GD1) ─────

    [Fact(DisplayName = "Update/DeletePostAsync: acting in scope edits and deletes the managed account's post with Allow rows")]
    public async Task PostEditAndDelete_ActingInScope_ResolvesManagedEditorAndAudits()
    {
        var store = await BootStoreAsync();
        var (userInfo, _, _) = Services(store, actingAsOwnerId: Managed);
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var svc = ActingPostService(store, userInfo);
        await PlantPostAsync(store, "g07b-post", Managed, "old body");

        await RunInSession(store, s => svc.UpdatePostAsync(
            "g07b-post", Helper, "edited title", "edited body",
            Audience(GrantKind.User, Managed), null, s));
        await RunInSession(store, s => svc.DeletePostAsync("g07b-post", Helper, s));

        var post = await LoadPostAsync(store, "g07b-post");
        Assert.Equal("edited title", post.Title);
        Assert.Equal("edited body", post.Body);
        Assert.NotNull(post.DeletedAt);
        await AssertEditAuditRows(store, "g07b-post", count: 2);
    }

    [Fact(DisplayName = "Update/DeleteReplyAsync: acting in scope edits and deletes the managed account's reply with Allow rows")]
    public async Task ReplyEditAndDelete_ActingInScope_ResolvesManagedEditorAndAudits()
    {
        var store = await BootStoreAsync();
        var (userInfo, _, _) = Services(store, actingAsOwnerId: Managed);
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var svc = ActingPostService(store, userInfo);
        await Plant(store, new PostReply
        {
            Id = "g07b-reply", PostId = "g07b-reply-parent", AuthorId = Managed,
            Body = "old reply", Created = DateTimeOffset.UtcNow,
        });

        await RunInSession(store, s => svc.UpdateReplyAsync(
            "g07b-reply", Helper, "edited reply", s));
        await RunInSession(store, s => svc.DeleteReplyAsync("g07b-reply", Helper, s));

        var reply = await LoadReplyAsync(store, "g07b-reply");
        Assert.Equal("edited reply", reply.Body);
        Assert.NotNull(reply.DeletedAt);
        await AssertEditAuditRows(store, "g07b-reply", count: 2);
    }

    [Fact(DisplayName = "UpdatePostAsync: a narrowed grant without `post` refuses with exactly one Deny row")]
    public async Task PostEdit_UntickedPostAction_ThrowsWithSingleDenyRow()
    {
        var store = await BootStoreAsync();
        var (userInfo, _, _) = Services(store, actingAsOwnerId: Managed);
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed,
            scope: [HelperScope.HelperActionId.Read]);
        var svc = ActingPostService(store, userInfo);
        await PlantPostAsync(store, "g07b-refused-post", Managed, "unchanged");

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => RunInSession(store,
            s => svc.UpdatePostAsync("g07b-refused-post", Helper, "new title", "new body",
                Audience(GrantKind.User, Managed), null, s)));

        Assert.Equal("unchanged", (await LoadPostAsync(store, "g07b-refused-post")).Body);
        await using var read = store.QuerySession();
        var rows = await read.Query<AccessAudit>()
            .Where(a => a.Action == "delegation.edit" || a.Action == "delegation.resolve")
            .ToListAsync();
        var row = Assert.Single(rows);
        Assert.Equal("delegation.resolve", row.Action);
        Assert.Equal(AccessOutcome.Deny, row.Outcome);
        Assert.Equal(AccessVia.Delegation, row.Via);
        Assert.Equal(Helper, row.ActorId);
        Assert.Equal(Managed, row.EffectivePrincipalId);
    }

    [Fact(DisplayName = "UpdatePostAsync: not acting, the helper edits their own post without a delegation.edit row")]
    public async Task PostEdit_NotActing_AllowsOwnPostWithoutDelegationAudit()
    {
        var store = await BootStoreAsync();
        var (userInfo, _, _) = Services(store, actingAsOwnerId: null);
        var svc = ActingPostService(store, userInfo, actingAsOwnerId: null);
        await PlantPostAsync(store, "g07b-own-post", Helper, "old body");

        await RunInSession(store, s => svc.UpdatePostAsync(
            "g07b-own-post", Helper, "new title", "new body",
            Audience(GrantKind.User, Helper), null, s));

        Assert.Equal("new body", (await LoadPostAsync(store, "g07b-own-post")).Body);
        await using var read = store.QuerySession();
        var rows = await read.Query<AccessAudit>()
            .Where(a => a.Action == "delegation.edit")
            .ToListAsync();
        Assert.Empty(rows);
    }

    // ── 9 — G07c: group-post edit/delete resolve the editor (GD1/GD2) ─────

    [Fact(DisplayName = "UpdateGroupPost + DeletePost (group lane): acting in scope edits the managed account's group post with Allow rows")]
    public async Task GroupPostEdit_Delete_ActingInScope_ResolvesManagedEditorAndAudits()
    {
        var store = await BootStoreAsync();
        var (userInfo, _, _) = Services(store, actingAsOwnerId: Managed);
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var seam = NewSeam(store, Managed);
        var marker = new MutableActingAsContext(Managed);
        var groupPosts = new GroupPostService(store, new AuthorizationService(store, userInfo), actingAs: marker, actingAuthorship: seam);
        var posts = ActingPostService(store, userInfo);
        await PlantGroupPostAsync(store, "g07c-post", Managed, "old body");

        await RunInSession(store, s => groupPosts.UpdateGroupPostAsync(
            "g07c-post", Helper, "edited title", "edited body", null, s));
        await RunInSession(store, s => posts.DeletePostAsync("g07c-post", Helper, s));

        var post = await LoadPostAsync(store, "g07c-post");
        Assert.Equal("edited title", post.Title);
        Assert.Equal("edited body", post.Body);
        Assert.NotNull(post.DeletedAt);
        // One Allow delegation.edit row per change: the group-post edit lane
        // and the shared delete lane each resolve the editor once (GD2).
        await AssertEditAuditRows(store, "g07c-post", count: 2);
    }

    [Fact(DisplayName = "UpdateGroupPost: a narrowed grant without `post` refuses with exactly one Deny row")]
    public async Task GroupPostEdit_UntickedPostAction_ThrowsWithSingleDenyRow()
    {
        var store = await BootStoreAsync();
        var (userInfo, _, _) = Services(store, actingAsOwnerId: Managed);
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed,
            scope: [HelperScope.HelperActionId.Read]);
        var groupPosts = new GroupPostService(store, new AuthorizationService(store, userInfo), actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));
        await PlantGroupPostAsync(store, "g07c-refused-post", Managed, "unchanged");

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => RunInSession(store,
            s => groupPosts.UpdateGroupPostAsync("g07c-refused-post", Helper, "new title", "new body", null, s)));

        Assert.Equal("unchanged", (await LoadPostAsync(store, "g07c-refused-post")).Body);
        await using var read = store.QuerySession();
        var rows = await read.Query<AccessAudit>()
            .Where(a => a.Action == "delegation.edit" || a.Action == "delegation.resolve")
            .ToListAsync();
        var row = Assert.Single(rows);
        Assert.Equal("delegation.resolve", row.Action);
        Assert.Equal(AccessOutcome.Deny, row.Outcome);
        Assert.Equal(AccessVia.Delegation, row.Via);
        Assert.Equal(Helper, row.ActorId);
        Assert.Equal(Managed, row.EffectivePrincipalId);
    }

    [Fact(DisplayName = "UpdateGroupPost: not acting, the helper edits their own group post without a delegation.edit row")]
    public async Task GroupPostEdit_NotActing_AllowsOwnPostWithoutDelegationAudit()
    {
        var store = await BootStoreAsync();
        var (_, _, _) = Services(store, actingAsOwnerId: null);
        var groupPosts = new GroupPostService(store, new AuthorizationService(store,
            new UserInfoService(store)), actingAs: new MutableActingAsContext(null), actingAuthorship: NewSeam(store, null));
        await PlantGroupPostAsync(store, "g07c-own-post", Helper, "old body");

        await RunInSession(store, s => groupPosts.UpdateGroupPostAsync(
            "g07c-own-post", Helper, "new title", "new body", null, s));

        Assert.Equal("new body", (await LoadPostAsync(store, "g07c-own-post")).Body);
        await using var read = store.QuerySession();
        var rows = await read.Query<AccessAudit>()
            .Where(a => a.Action == "delegation.edit")
            .ToListAsync();
        Assert.Empty(rows);
    }

    // ── shared helpers ──────────────────────────────────────────────────────

    private static PostService ActingPostService(
        IDocumentStore store, UserInfoService userInfo, string? actingAsOwnerId = Managed)
        => new(userInfo, new AuthorizationService(store, userInfo), store,
            actingAs: new MutableActingAsContext(actingAsOwnerId),
            actingAuthorship: NewSeam(store, actingAsOwnerId));

    private static async Task PlantGroupPostAsync(IDocumentStore store, string id, string authorId, string body)
        => await Plant(store, new Post
        {
            Id = id, ComponentId = string.Empty, GroupId = "g07c-group",
            AuthorId = authorId, Title = "old title", Body = body,
            Created = DateTimeOffset.UtcNow, Audience = new Audience(),
        });

    private static async Task PlantPostAsync(IDocumentStore store, string id, string authorId, string body)
        => await Plant(store, new Post
        {
            Id = id, ComponentId = "g07b-component", AuthorId = authorId,
            Title = "old title", Body = body, Created = DateTimeOffset.UtcNow,
            Audience = Audience(GrantKind.User, authorId),
        });

    private static async Task AssertEditAuditRows(IDocumentStore store, string targetId, int count)
    {
        await using var read = store.QuerySession();
        var rows = await read.Query<AccessAudit>()
            .Where(a => a.Action == "delegation.edit" && a.TargetId == targetId)
            .ToListAsync();
        Assert.Equal(count, rows.Count);
        Assert.All(rows, row =>
        {
            Assert.Equal(AccessOutcome.Allow, row.Outcome);
            Assert.Equal(AccessVia.Delegation, row.Via);
            Assert.Equal(Helper, row.ActorId);
            Assert.Equal(Managed, row.EffectivePrincipalId);
            Assert.Equal(targetId, row.TargetId);
        });
    }

    private async Task<IDocumentStore> BootStoreAsync()
    {
        var conn = await fixture.NewDatabaseAsync(TestContext.Current.CancellationToken);
        var store = DocumentStore.For(opts =>
        {
            opts.Connection(conn);
            opts.DatabaseSchemaName = "mt";
            opts.Storage.Add<KumunitaFeature>();
            opts.Storage.Add<AuthorizationFeature>();
            CoreDocTypes.Configure(opts);
            PostDocTypes.Configure(opts);
        });
        await store.Storage.Database.ApplyAllConfiguredChangesToDatabaseAsync(
            null, null, TestContext.Current.CancellationToken);
        return store;
    }

    /// <summary>Compose the service trio: <see cref="UserInfoService"/> +
    /// <see cref="AuthorizationService"/> + <see cref="PostService"/> (the same
    /// three-constructor shape the DI registration uses). The acting-as marker is
    /// the mutable test context; a null owner is the no-switch default.</summary>
    private static (UserInfoService User, AuthorizationService Authz, PostService Posts)
        Services(IDocumentStore store, string? actingAsOwnerId)
    {
        var userInfo = new UserInfoService(store);
        var authz = new AuthorizationService(store, userInfo, new MutableActingAsContext(actingAsOwnerId));
        var posts = new PostService(userInfo, authz, store, actingAs: new MutableActingAsContext(actingAsOwnerId), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!));
        return (userInfo, authz, posts);
    }

    private static Audience Audience(GrantKind kind, string id)
        => new(AudienceMode.Any, [new AudienceGrant(kind, id)]);

    private static async Task Plant(IDocumentStore store, object document)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var w = store.OpenSession(new Marten.Services.SessionOptions());
        w.Store(document);
        await w.SaveChangesAsync(ct);
    }

    private static async Task<T> RunInSession<T>(IDocumentStore store, Func<IDocumentSession, Task<T>> action)
    {
        await using var session = store.OpenSession(new Marten.Services.SessionOptions());
        return await action(session);
    }

    private static async Task<Post> LoadPostAsync(IDocumentStore store, string id)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var r = store.QuerySession();
        var loaded = await r.LoadAsync<Post>(id, ct);
        Assert.NotNull(loaded);
        return loaded!;
    }

    private static async Task<PostReply> LoadReplyAsync(IDocumentStore store, string id)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var r = store.QuerySession();
        var loaded = await r.LoadAsync<PostReply>(id, ct);
        Assert.NotNull(loaded);
        return loaded!;
    }

    /// <summary>The mutable acting-as marker for the tests: the managed account
    /// the helper acts for (null = no switch — the thin-token default).</summary>
    private sealed class MutableActingAsContext(string? actingAsOwnerId) : IActingAsContext
    {
        public string? ActingAsOwnerId { get; set; } = actingAsOwnerId;

        public void SetActingAs(string? ownerId) => ActingAsOwnerId = ownerId;
    }
}