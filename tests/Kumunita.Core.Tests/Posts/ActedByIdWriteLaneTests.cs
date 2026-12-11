using Kumunita.Core;
using Kumunita.Core.Authorization;
using Kumunita.Core.Identity;
using Kumunita.Core.Posts;
using Kumunita.Core.UserInfo;
using Marten;
using Marten.Services;
using Xunit;

namespace Kumunita.Core.Tests.Posts;

/// <summary>
/// The <c>ActedById</c> (additive, ADR 0004 §B.1) batch-1 write lanes — the
/// managed-account helper seam's write side (ADR 0308 D4): while a helper acts
/// for a managed account, the batch-1 write lanes record the acting-as owner
/// (<c>ActedById</c>) alongside the authoring actor (<c>AuthorId</c>). The
/// acting-as state is read from the request-scoped <see cref="IActingAsContext"/>
/// seam, never an identity claim (the thin-token invariant, ADR 0308 D9 +
/// ADR 0001 §B).
/// <para>
/// Same harness shape as <c>ActingAsGrantResolutionTests</c> /
/// <c>PostServiceTests</c>: a fresh scratch Postgres DB per test
/// (<see cref="PostgresFixture.NewDatabaseAsync"/>), the Marten store
/// bootstrapped with the features + doc registrations, applied via
/// <c>ApplyAllConfiguredChangesToDatabaseAsync</c>. The four batch-1 lanes:
/// the community-post create lane (<c>PostService.CreatePostAsync</c>), the
/// reply lane (<c>PostService.CreateReplyAsync</c>, lane-neutral — community
/// + group replies share it), and the group-post create lane
/// (<c>GroupPostService.CreateGroupPostAsync</c>).
/// </para>
/// </summary>
public class ActedByIdWriteLaneTests(PostgresFixture fixture)
{
    // The acting pair, pinned here once: the signed-in principal (the helper /
    // the actorId the write lane receives) and the managed account the helper
    // acts for (the acting-as marker / IActingAsContext).
    private const string Helper = "u-helper-acted";
    private const string Managed = "u-acting-managed";

    // ── 1 — acting community post stores both ids ───────────────────────────

    [Fact(DisplayName = "CreatePostAsync: acting post stores AuthorId=actor and ActedById=managed")]
    public async Task CreatePostAsync_WhileActing_StoresBothIds()
    {
        var store = await BootStoreAsync();
        var (userInfo, _, _) = Services(store, actingAsOwnerId: Managed);
        var svc = new PostService(userInfo, new AuthorizationService(store, userInfo), store,
            actingAs: new MutableActingAsContext(Managed));
        var roles = new HashSet<string> { Roles.GlobalAdmin }; // the posting-right gate bypass

        var post = await RunInSession(store, s => svc.CreatePostAsync(
            new PostDraft("c-acted-post", "Acting title", "body acted", Audience(GrantKind.User, "u-member")),
            Helper, roles, s));

        // The pair (ADR 0308 D4): AuthorId = the authoring actor (the signed-in
        // principal the lane receives) and ActedById = the acting-as owner (the
        // managed account the helper acts for). The display contract's "· via
        // {helper}" render keys off this pair (the _Byline unit resolves the
        // helper's display name from the grant).
        Assert.Equal(Helper, post.AuthorId);
        Assert.Equal(Managed, post.ActedById);

        // Persisted — read back through a fresh query session.
        var loaded = await LoadPostAsync(store, post.Id);
        Assert.Equal(Helper, loaded.AuthorId);
        Assert.Equal(Managed, loaded.ActedById);
    }

    // ── 2 — no switch: the author is themself (ActedById null) ─────────────

    [Fact(DisplayName = "CreatePostAsync: no acting-as marker keeps ActedById null (the helper is themself)")]
    public async Task CreatePostAsync_WithoutSwitch_StoresNullActedById()
    {
        var store = await BootStoreAsync();
        var (userInfo, _, _) = Services(store, actingAsOwnerId: null);
        var svc = new PostService(userInfo, new AuthorizationService(store, userInfo), store,
            actingAs: new MutableActingAsContext(null)); // no switch — the default no-marker posture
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
        var svc = new PostService(userInfo, new AuthorizationService(store, userInfo), store);
        var roles = new HashSet<string> { Roles.GlobalAdmin };

        var post = await RunInSession(store, s => svc.CreatePostAsync(
            new PostDraft("c-acted-post", "Own title", "body own", Audience(GrantKind.User, "u-member")),
            Helper, roles, s));

        Assert.Equal(Helper, post.AuthorId);
        Assert.Null(post.ActedById);
    }

    // ── 4 — acting reply stores both ids ────────────────────────────────────

    [Fact(DisplayName = "CreateReplyAsync: acting reply stores AuthorId=actor and ActedById=managed")]
    public async Task CreateReplyAsync_WhileActing_StoresBothIds()
    {
        var store = await BootStoreAsync();
        var (userInfo, _, _) = Services(store, actingAsOwnerId: null);
        var svc = new PostService(userInfo, new AuthorizationService(store, userInfo), store,
            actingAs: new MutableActingAsContext(Managed));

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

        Assert.Equal(Helper, reply.AuthorId);
        Assert.Equal(Managed, reply.ActedById);

        var loaded = await LoadReplyAsync(store, reply.Id);
        Assert.Equal(Helper, loaded.AuthorId);
        Assert.Equal(Managed, loaded.ActedById);
    }

    // ── 5 — acting group post stores both ids ───────────────────────────────

    [Fact(DisplayName = "CreateGroupPostAsync: acting group post stores AuthorId=actor and ActedById=managed")]
    public async Task CreateGroupPostAsync_WhileActing_StoresBothIds()
    {
        var store = await BootStoreAsync();
        var (userInfo, _, _) = Services(store, actingAsOwnerId: null);
        var svc = new PostService(userInfo, new AuthorizationService(store, userInfo), store,
            actingAs: new MutableActingAsContext(Managed));

        // The group-lane create gate is the group-lane decision (G·3): the
        // **actor** must be a member of the group. The acting-as marker does not
        // grant group membership (the group lane's membership is the actor's own
        // standing — G·1/G·4), so the helper is added as a member first.
        var group = await userInfo.CreateGroupAsync(Managed, "Acted group", null);
        await userInfo.AddGroupMemberAsync(group.Id, Helper, addedBy: Managed);

        var post = await RunInSession(store, s => svc.CreateGroupPostAsync(
            new GroupPostDraft(group.Id, "Acting group title", "body acted"),
            Helper, s));

        Assert.Equal(Helper, post.AuthorId);
        Assert.Equal(Managed, post.ActedById);

        var loaded = await LoadPostAsync(store, post.Id);
        Assert.Equal(Helper, loaded.AuthorId);
        Assert.Equal(Managed, loaded.ActedById);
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
        var svc = new PostService(userInfo, new AuthorizationService(store, userInfo), store,
            actingAs: new MutableActingAsContext(Helper));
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
        var svc = new PostService(userInfo, new AuthorizationService(store, userInfo), store);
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

    // ── shared helpers ──────────────────────────────────────────────────────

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
        var posts = new PostService(userInfo, authz, store, actingAs: new MutableActingAsContext(actingAsOwnerId));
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