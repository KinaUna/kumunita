using Kumunita.Core;
using Kumunita.Core.Authorization;
using Kumunita.Core.Announcements;
using Kumunita.Core.Events;
using Kumunita.Core.Identity;
using Kumunita.Core.Inventory;
using Kumunita.Core.Projects;
using Kumunita.Core.UserInfo;
using Marten;
using Xunit;
using AccessAudit = Kumunita.Core.Authorization.AccessAudit;
using AccessOutcome = Kumunita.Core.Authorization.AccessOutcome;
using AccessVia = Kumunita.Core.Authorization.AccessVia;
using IActingAuthorship = Kumunita.Core.Authorization.IActingAuthorship;

namespace Kumunita.Core.Tests;

/// <summary>
/// The <c>ActedById</c> (additive, ADR 0004 §B.1) **batch-2** write lanes — the
/// managed-account helper seam's write side. The pair shape is the FD2 shape
/// (plan FD2, ADR 0308 D4 as written): while a helper acts for a managed
/// account, the batch-2 write lanes record <c>ActedById</c> = the **helper**
/// alongside <c>AuthorId</c> / <c>UserId</c> / <c>BorrowerId</c> = the **managed
/// account**; the write lanes resolve the pair through the shared
/// <see cref="IActingAuthorship"/> seam, which re-checks the live grant's scope
/// per call (invariant C-4) — an action the grant does not carry refuses at the
/// write seam. The acting-as state is read from the request-scoped
/// <see cref="IActingAsContext"/> seam, never an identity claim (the thin-token
/// invariant, ADR 0308 D9 + ADR 0001 §B).
/// <para>
/// Same harness shape as <c>ActedByIdWriteLaneTests</c> (the batch-1 pins): a
/// fresh scratch Postgres DB per test (<see cref="PostgresFixture"/>), the Marten
/// store bootstrapped with the features + doc registrations, applied via
/// <c>ApplyAllConfiguredChangesToDatabaseAsync</c>.
/// </para>
/// </summary>
public class ActedByIdWriteLaneTestsBatch2(PostgresFixture fixture)
{
    // The acting pair, pinned here once: the signed-in principal (the helper /
    // the actorId the write lane receives) and the managed account the helper
    // acts for (the acting-as marker / IActingAsContext).
    private const string Helper = "u-helper-acted-b2";
    private const string Managed = "u-acting-managed-b2";

    private static readonly IReadOnlySet<string> NoRoles = new HashSet<string>(StringComparer.Ordinal);

    private static IReadOnlySet<string> RolesOf(params string[] roles)
        => new HashSet<string>(roles, StringComparer.Ordinal);

    // The acting write seam, composed over the live services exactly like the
    // DI registration wires it: the marker + the shared acting-as authorship
    // seam (which re-checks the live grant per call, invariant C-4). Without
    // the seam the lanes fall back to the legacy no-seam posture, so the acting
    // tests must supply it.
    private static IActingAuthorship NewSeam(IDocumentStore store, string? actingAsOwnerId)
        => new Kumunita.Core.Authorization.ActingAuthorship(
            new MutableActingAsContext(actingAsOwnerId), new UserInfoService(store));

    // ── 1 — acting announcement comment stores the FD2 pair ────────────────

    [Fact(DisplayName = "CreateAnnouncementCommentAsync: acting comment stores AuthorId=managed and ActedById=helper (FD2)")]
    public async Task CreateAnnouncementCommentAsync_WhileActing_StoresBothIds()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // The acting write seam needs a live grant carrying `comment` —
        // otherwise the write lane refuses (the seam re-checks the grant per
        // call).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var svc = new AnnouncementService(store, userInfo, new ProfileSettingsService(store), actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));
        await Plant(store, new Announcement { Id = "acted-b2-ann", AuthorId = Managed, Title = "t", Body = "b", Scope = AnnouncementScope.Public, Created = DateTimeOffset.UtcNow });

        var comment = await CreateCommentAsync(store, svc, "acted-b2-ann", Helper);

        // The FD2 pair (ADR 0308 D4 as written): AuthorId = the managed account
        // (the author IS the managed person) and ActedById = the helper (recorded
        // as having acted).
        Assert.Equal(Managed, comment.AuthorId);
        Assert.Equal(Helper, comment.ActedById);

        var loaded = await LoadAsync<AnnouncementComment>(store, comment.Id);
        Assert.Equal(Managed, loaded.AuthorId);
        Assert.Equal(Helper, loaded.ActedById);
    }

    [Fact(DisplayName = "CreateAnnouncementCommentAsync: a narrowed grant without `comment` refuses + writes the delegation.resolve deny row")]
    public async Task CreateAnnouncementCommentAsync_UntickedCommentAction_RefusesWithAuditRow()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // A narrowed grant: the helper may read but not comment — the unticked
        // action must refuse at the write seam (invariant C-4: the live grant
        // is re-resolved per call, never trusted from an earlier gate).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed,
            scope: [HelperScope.HelperActionId.Read]);
        var svc = new AnnouncementService(store, userInfo, new ProfileSettingsService(store), actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));
        await Plant(store, new Announcement { Id = "acted-b2-ann", AuthorId = Managed, Title = "t", Body = "b", Scope = AnnouncementScope.Public, Created = DateTimeOffset.UtcNow });

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => CreateCommentAsync(store, svc, "acted-b2-ann", Helper));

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

    [Fact(DisplayName = "CreateAnnouncementCommentAsync: no acting-as marker keeps ActedById null (the helper is themself)")]
    public async Task CreateAnnouncementCommentAsync_WithoutSwitch_StoresNullActedById()
    {
        var store = await BootStoreAsync();
        var svc = new AnnouncementService(store, new UserInfoService(store), new ProfileSettingsService(store), actingAs: new MutableActingAsContext(null), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!));
        await Plant(store, new Announcement { Id = "acted-b2-ann", AuthorId = Managed, Title = "t", Body = "b", Scope = AnnouncementScope.Public, Created = DateTimeOffset.UtcNow });

        var comment = await CreateCommentAsync(store, svc, "acted-b2-ann", Helper);

        Assert.Equal(Helper, comment.AuthorId);
        Assert.Null(comment.ActedById);

        var loaded = await LoadAsync<AnnouncementComment>(store, comment.Id);
        Assert.Null(loaded.ActedById);
    }

    // ── 1b — acting announcement create stores the FD2 pair ───────────────

    [Fact(DisplayName = "CreateAsync: acting announcement create stores AuthorId=managed and ActedById=helper (FD2)")]
    public async Task CreateAnnouncementAsync_WhileActing_StoresBothIds()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // The acting write seam needs a live grant carrying `post` (the
        // announcement create lane is a post-shaped authoring action) —
        // otherwise the write lane refuses (the seam re-checks the grant per
        // call).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var svc = new AnnouncementService(store, userInfo, new ProfileSettingsService(store), actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));
        var roles = new HashSet<string> { Roles.GlobalAdmin }; // the public-scope create gate bypass

        await using var session = store.OpenSession(new Marten.Services.SessionOptions());
        var announcement = await svc.CreateAsync(
            new Announcement { Title = "Acting title", Body = "acted body", Scope = AnnouncementScope.Public, Created = DateTimeOffset.UtcNow },
            Helper, roles, session);

        // The FD2 pair (ADR 0308 D4 as written): AuthorId = the managed account
        // (the author IS the managed person) and ActedById = the helper (recorded
        // as having acted).
        Assert.Equal(Managed, announcement.AuthorId);
        Assert.Equal(Helper, announcement.ActedById);

        var loaded = await LoadAsync<Announcement>(store, announcement.Id);
        Assert.Equal(Managed, loaded.AuthorId);
        Assert.Equal(Helper, loaded.ActedById);
    }

    [Fact(DisplayName = "CreateAsync: a narrowed grant without `post` refuses + writes the delegation.resolve deny row")]
    public async Task CreateAnnouncementAsync_UntickedPostAction_RefusesWithAuditRow()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // A narrowed grant: the helper may read but not post — the unticked
        // action must refuse at the write seam (invariant C-4: the live grant
        // is re-resolved per call, never trusted from an earlier gate).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed,
            scope: [HelperScope.HelperActionId.Read]);
        var svc = new AnnouncementService(store, userInfo, new ProfileSettingsService(store), actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));
        var roles = new HashSet<string> { Roles.GlobalAdmin };

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
        {
            using var session = store.OpenSession(new Marten.Services.SessionOptions());
            return svc.CreateAsync(
                new Announcement { Title = "Acting title", Body = "acted body", Scope = AnnouncementScope.Public, Created = DateTimeOffset.UtcNow },
                Helper, roles, session);
        });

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

    // ── 2 — acting to-do comment stores the FD2 pair ──────────────────────

    [Fact(DisplayName = "CreateTodoCommentAsync: acting comment stores AuthorId=managed and ActedById=helper (FD2)")]
    public async Task CreateTodoCommentAsync_WhileActing_StoresBothIds()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // The acting write seam needs a live grant carrying `comment` —
        // otherwise the write lane refuses (the seam re-checks the grant per
        // call).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var svc = new TodoCommentService(store, new AuthorizationService(store, userInfo), userInfo, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));
        await Plant(store, new TodoItem { Id = "acted-b2-todo", AuthorId = Helper, Title = "todo", Created = DateTimeOffset.UtcNow, Audience = null });

        var comment = await svc.CreateTodoCommentAsync(
            "acted-b2-todo", Helper, NoRoles, "a comment", null, null, TestContext.Current.CancellationToken);

        // The FD2 pair (ADR 0308 D4 as written): AuthorId = the managed account
        // (the author IS the managed person) and ActedById = the helper (recorded
        // as having acted).
        Assert.Equal(Managed, comment.AuthorId);
        Assert.Equal(Helper, comment.ActedById);

        var loaded = await LoadAsync<TodoComment>(store, comment.Id);
        Assert.Equal(Managed, loaded.AuthorId);
        Assert.Equal(Helper, loaded.ActedById);
    }

    [Fact(DisplayName = "CreateTodoCommentAsync: a narrowed grant without `comment` refuses + writes the delegation.resolve deny row")]
    public async Task CreateTodoCommentAsync_UntickedCommentAction_RefusesWithAuditRow()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // A narrowed grant: the helper may read but not comment — the unticked
        // action must refuse at the write seam (invariant C-4: the live grant
        // is re-resolved per call, never trusted from an earlier gate).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed,
            scope: [HelperScope.HelperActionId.Read]);
        var svc = new TodoCommentService(store, new AuthorizationService(store, userInfo), userInfo, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));
        await Plant(store, new TodoItem { Id = "acted-b2-todo", AuthorId = Helper, Title = "todo", Created = DateTimeOffset.UtcNow, Audience = null });

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => svc.CreateTodoCommentAsync(
                "acted-b2-todo", Helper, NoRoles, "a comment", null, null, TestContext.Current.CancellationToken));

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

    [Fact(DisplayName = "CreateTodoCommentAsync: no acting-as marker keeps ActedById null (the helper is themself)")]
    public async Task CreateTodoCommentAsync_WithoutSwitch_StoresNullActedById()
    {
        var store = await BootStoreAsync();
        var (userInfo, authz) = Services(store, actingAsOwnerId: null);
        var svc = new TodoCommentService(store, authz, userInfo, actingAs: new MutableActingAsContext(null), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!));
        await Plant(store, new TodoItem { Id = "acted-b2-todo", AuthorId = Helper, Title = "todo", Created = DateTimeOffset.UtcNow, Audience = null });

        var comment = await svc.CreateTodoCommentAsync(
            "acted-b2-todo", Helper, NoRoles, "a comment", null, null, TestContext.Current.CancellationToken);

        Assert.Equal(Helper, comment.AuthorId);
        Assert.Null(comment.ActedById);

        var loaded = await LoadAsync<TodoComment>(store, comment.Id);
        Assert.Null(loaded.ActedById);
    }

    // ── 3 — acting event RSVP stores the FD2 pair ─────────────────────────

    [Fact(DisplayName = "EventService.CreateAsync: acting event create stores AuthorId=managed and ActedById=helper (FD2)")]
    public async Task CreateEventAsync_WhileActing_StoresBothIds()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // The acting write seam needs a live grant carrying `post` (the event
        // create lane is a post-shaped authoring action) — otherwise the write
        // lane refuses (the seam re-checks the grant per call).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var svc = new EventService(store, new AuthorizationService(store, userInfo), userInfo, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));

        var ev = await svc.CreateAsync(Helper, new CreateEventRequest
        {
            Title = "Acting title",
            Body = "acted body",
            Start = DateTimeOffset.UtcNow,
            End = DateTimeOffset.UtcNow.AddHours(1),
            Audience = null,            // public (branch 5)
            IsDraft = true,             // ADR 0037 — a new event is a draft
        }, TestContext.Current.CancellationToken);

        // The FD2 pair (ADR 0308 D4 as written): AuthorId = the managed account
        // (the author IS the managed person) and ActedById = the helper (recorded
        // as having acted).
        Assert.Equal(Managed, ev.AuthorId);
        Assert.Equal(Helper, ev.ActedById);

        var loaded = await LoadAsync<Event>(store, ev.Id);
        Assert.Equal(Managed, loaded.AuthorId);
        Assert.Equal(Helper, loaded.ActedById);
    }

    [Fact(DisplayName = "EventService.CreateAsync: a narrowed grant without `post` refuses + writes the delegation.resolve deny row")]
    public async Task CreateEventAsync_UntickedPostAction_RefusesWithAuditRow()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // A narrowed grant: the helper may read but not post — the unticked
        // action must refuse at the write seam (invariant C-4: the live grant
        // is re-resolved per call, never trusted from an earlier gate).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed,
            scope: [HelperScope.HelperActionId.Read]);
        var svc = new EventService(store, new AuthorizationService(store, userInfo), userInfo, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            svc.CreateAsync(Helper, new CreateEventRequest
            {
                Title = "Acting title",
                Body = "acted body",
                Start = DateTimeOffset.UtcNow,
                End = DateTimeOffset.UtcNow.AddHours(1),
                Audience = null,
                IsDraft = true,
            }, TestContext.Current.CancellationToken));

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

    [Fact(DisplayName = "RsvpAsync: acting RSVP stores UserId=managed and ActedById=helper (FD2)")]
    public async Task RsvpAsync_WhileActing_StoresBothIds()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // The acting write seam needs a live grant carrying `rsvp` — otherwise
        // the write lane refuses (the seam re-checks the grant per call).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var svc = new EventRsvpGuardianService(store, userInfo, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));
        await Plant(store, new Event { Id = "acted-b2-event", Title = "t", Body = "b", AuthorId = Managed, Start = DateTimeOffset.UtcNow, End = DateTimeOffset.UtcNow.AddHours(1), IsDraft = false });

        var rsvp = await svc.RsvpAsync("acted-b2-event", Helper, RsvpStatus.Going, TestContext.Current.CancellationToken);

        // The FD2 pair: UserId = the managed account (the attendee IS the
        // managed person) and ActedById = the helper (recorded as having acted).
        Assert.Equal(Managed, rsvp.UserId);
        Assert.Equal(Helper, rsvp.ActedById);

        var loaded = await LoadAsync<EventRsvp>(store, rsvp.Id);
        Assert.Equal(Managed, loaded.UserId);
        Assert.Equal(Helper, loaded.ActedById);
    }

    [Fact(DisplayName = "RsvpAsync: a narrowed grant without `rsvp` refuses + writes the delegation.resolve deny row")]
    public async Task RsvpAsync_UntickedRsvpAction_RefusesWithAuditRow()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // A narrowed grant: the helper may read but not RSVP — the unticked
        // action must refuse at the write seam (invariant C-4: the live grant
        // is re-resolved per call, never trusted from an earlier gate).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed,
            scope: [HelperScope.HelperActionId.Read]);
        var svc = new EventRsvpGuardianService(store, userInfo, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));
        await Plant(store, new Event { Id = "acted-b2-event", Title = "t", Body = "b", AuthorId = Managed, Start = DateTimeOffset.UtcNow, End = DateTimeOffset.UtcNow.AddHours(1), IsDraft = false });

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => svc.RsvpAsync("acted-b2-event", Helper, RsvpStatus.Going, TestContext.Current.CancellationToken));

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

    [Fact(DisplayName = "RsvpAsync: no acting-as marker keeps ActedById null (the helper is themself)")]
    public async Task RsvpAsync_WithoutSwitch_StoresNullActedById()
    {
        var store = await BootStoreAsync();
        var (userInfo, _) = Services(store, actingAsOwnerId: null);
        var svc = new EventRsvpGuardianService(store, userInfo, actingAs: new MutableActingAsContext(null), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!));
        await Plant(store, new Event { Id = "acted-b2-event", Title = "t", Body = "b", AuthorId = Managed, Start = DateTimeOffset.UtcNow, End = DateTimeOffset.UtcNow.AddHours(1), IsDraft = false });

        var rsvp = await svc.RsvpAsync("acted-b2-event", Helper, RsvpStatus.Going, TestContext.Current.CancellationToken);

        Assert.Equal(Helper, rsvp.UserId);
        Assert.Null(rsvp.ActedById);

        var loaded = await LoadAsync<EventRsvp>(store, rsvp.Id);
        Assert.Null(loaded.ActedById);
    }

    // ── 4 — acting inventory check-out stores the FD2 pair ────────────────

    [Fact(DisplayName = "CheckOutAsync: acting check-out stores BorrowerId=managed and ActedById=helper (FD2)")]
    public async Task CheckOutAsync_WhileActing_StoresBothIds()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // The acting write seam needs a live grant carrying `inventory.checkout`
        // — otherwise the write lane refuses (the seam re-checks the grant per
        // call).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var svc = new InventoryService(store, new AuthorizationService(store, userInfo), userInfo, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));
        await Plant(store, new InventoryItem { Id = "acted-b2-item", Name = "item", OwnerKind = "shared", AuthorId = Managed, Created = DateTimeOffset.UtcNow });

        var checkout = await svc.CheckOutAsync("acted-b2-item", Helper, NoRoles, null, TestContext.Current.CancellationToken);

        // The FD2 pair: BorrowerId = the managed account (the borrower IS the
        // managed person) and ActedById = the helper (recorded as having acted).
        Assert.Equal(Managed, checkout.BorrowerId);
        Assert.Equal(Helper, checkout.ActedById);

        var loaded = await LoadAsync<InventoryCheckout>(store, checkout.Id);
        Assert.Equal(Managed, loaded.BorrowerId);
        Assert.Equal(Helper, loaded.ActedById);
    }

    [Fact(DisplayName = "CheckOutAsync: a narrowed grant without `inventory.checkout` refuses + writes the delegation.resolve deny row")]
    public async Task CheckOutAsync_UntickedCheckoutAction_RefusesWithAuditRow()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // A narrowed grant: the helper may read but not check out — the
        // unticked action must refuse at the write seam (invariant C-4: the
        // live grant is re-resolved per call, never trusted from an earlier
        // gate).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed,
            scope: [HelperScope.HelperActionId.Read]);
        var svc = new InventoryService(store, new AuthorizationService(store, userInfo), userInfo, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));
        await Plant(store, new InventoryItem { Id = "acted-b2-item", Name = "item", OwnerKind = "shared", AuthorId = Managed, Created = DateTimeOffset.UtcNow });

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => svc.CheckOutAsync("acted-b2-item", Helper, NoRoles, null, TestContext.Current.CancellationToken));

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

    [Fact(DisplayName = "CheckOutAsync: no acting-as marker keeps ActedById null (the helper is themself)")]
    public async Task CheckOutAsync_WithoutSwitch_StoresNullActedById()
    {
        var store = await BootStoreAsync();
        var (userInfo, authz) = Services(store, actingAsOwnerId: null);
        var svc = new InventoryService(store, authz, userInfo, actingAs: new MutableActingAsContext(null), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!));
        await Plant(store, new InventoryItem { Id = "acted-b2-item", Name = "item", OwnerKind = "shared", AuthorId = Managed, Created = DateTimeOffset.UtcNow });

        var checkout = await svc.CheckOutAsync("acted-b2-item", Helper, NoRoles, null, TestContext.Current.CancellationToken);

        Assert.Equal(Helper, checkout.BorrowerId);
        Assert.Null(checkout.ActedById);

        var loaded = await LoadAsync<InventoryCheckout>(store, checkout.Id);
        Assert.Null(loaded.ActedById);
    }

    // ── 3b — G07d: events & announcements edit/cancel/delete resolve the
    //          editor through the shared seam (GD1/GD2) ────────────────────

    [Fact(DisplayName = "Event DeleteAsync: acting in scope soft-deletes the managed account's event with Allow delegation rows")]
    public async Task EventDelete_ActingInScope_SoftDeletesWithDelegationAudit()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // The acting write seam needs a live grant carrying `post` (GD1: `post`
        // covers events, announcements and the other post-shaped surfaces) —
        // otherwise the write lane refuses (the seam re-checks the grant per
        // call).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var svc = new EventService(store, new AuthorizationService(store, userInfo), userInfo, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));
        // No roles: the standing gate (author ∪ GlobalAdmin) must be satisfied
        // by the **resolved editor** — the seam maps the marker to the managed
        // account — not by an admin override.
        await Plant(store, new Event
        {
            Id = "g07d-event", Title = "t", Body = "b", AuthorId = Managed,
            Start = DateTimeOffset.UtcNow, End = DateTimeOffset.UtcNow.AddHours(1),
            IsDraft = false
        });

        await svc.DeleteAsync("g07d-event", Helper, NoRoles, TestContext.Current.CancellationToken);

        // The soft-delete landed on the managed account's event.
        var ev = await LoadAsync<Event>(store, "g07d-event");
        Assert.True(ev.IsDeleted);

        // One Allow delegation.edit row per change the seam resolves an editor
        // for (GD2): the event soft-delete lane resolves it once.
        await AssertEditAuditRows(store, "g07d-event", count: 1);
        var deleteRows = await CountRowsAsync(store, "event.delete");
        Assert.Equal(1, deleteRows);
    }

    [Fact(DisplayName = "Event UpdateAsync: a narrowed grant without `post` refuses with exactly one Deny row")]
    public async Task EventUpdate_UntickedPostAction_ThrowsWithSingleDenyRow()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // A narrowed grant: the helper may read but not post — the unticked
        // action must refuse at the write seam (invariant C-4: the live grant
        // is re-resolved per call, never trusted from an earlier gate).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed,
            scope: [HelperScope.HelperActionId.Read]);
        var svc = new EventService(store, new AuthorizationService(store, userInfo), userInfo, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));
        await Plant(store, new Event
        {
            Id = "g07d-refused-event", Title = "t", Body = "unchanged",
            AuthorId = Managed, Start = DateTimeOffset.UtcNow,
            End = DateTimeOffset.UtcNow.AddHours(1), IsDraft = false
        });

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            svc.UpdateAsync("g07d-refused-event", Helper, NoRoles, new UpdateEventRequest
            {
                Title = "new title", Body = "new body",
                Start = DateTimeOffset.UtcNow, End = DateTimeOffset.UtcNow.AddHours(2)
            }, TestContext.Current.CancellationToken));

        // The body is untouched — the refusal is the seam's, before any write.
        var ev = await LoadAsync<Event>(store, "g07d-refused-event");
        Assert.Equal("unchanged", ev.Body);

        var ct = TestContext.Current.CancellationToken;
        await using var read = store.QuerySession();
        var rows = await read.Query<AccessAudit>()
            .Where(a => a.Action == "delegation.edit" || a.Action == "delegation.resolve")
            .ToListAsync(ct);
        var row = Assert.Single(rows);
        Assert.Equal("delegation.resolve", row.Action);
        Assert.Equal(AccessOutcome.Deny, row.Outcome);
        Assert.Equal(AccessVia.Delegation, row.Via);
        Assert.Equal(Helper, row.ActorId);
        Assert.Equal(Managed, row.EffectivePrincipalId);
    }

    [Fact(DisplayName = "Event UpdateAsync: not acting, the helper edits their own event without a delegation.edit row")]
    public async Task EventUpdate_NotActing_EditsOwnWithoutDelegationAudit()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // No acting-as marker: the editor is the actor themself, nothing
        // delegated happened — no audit row (GD2).
        var svc = new EventService(store, new AuthorizationService(store, userInfo), userInfo, actingAs: new MutableActingAsContext(null), actingAuthorship: NewSeam(store, null));
        await Plant(store, new Event
        {
            Id = "g07d-own-event", Title = "t", Body = "old body", AuthorId = Helper,
            Start = DateTimeOffset.UtcNow, End = DateTimeOffset.UtcNow.AddHours(1),
            IsDraft = false
        });

        await svc.UpdateAsync("g07d-own-event", Helper, NoRoles, new UpdateEventRequest
        {
            Title = "new title", Body = "new body",
            Start = DateTimeOffset.UtcNow, End = DateTimeOffset.UtcNow.AddHours(2)
        }, TestContext.Current.CancellationToken);

        var ev = await LoadAsync<Event>(store, "g07d-own-event");
        Assert.Equal("new body", ev.Body);

        var ct = TestContext.Current.CancellationToken;
        await using var read = store.QuerySession();
        var rows = await read.Query<AccessAudit>()
            .Where(a => a.Action == "delegation.edit")
            .ToListAsync(ct);
        Assert.Empty(rows);
    }

    [Fact(DisplayName = "Announcement UpdateAsync: acting in scope edits the managed account's community announcement with Allow delegation rows")]
    public async Task AnnouncementUpdate_ActingInScope_EditsWithDelegationAudit()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var svc = new AnnouncementService(store, userInfo, new ProfileSettingsService(store), actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));
        // Community-targeted (the announcement edit standing: the community's
        // moderator — the helper acts as the managed account, whose authorship
        // the seam resolves).
        await Plant(store, new Announcement
        {
            Id = "g07d-ann", AuthorId = Managed, Title = "old title", Body = "old body",
            Scope = AnnouncementScope.Community, CommunityId = "g07d-community",
            Created = DateTimeOffset.UtcNow
        });

        await using var session = store.OpenSession(new Marten.Services.SessionOptions());
        await svc.UpdateAsync(new Announcement
        {
            Id = "g07d-ann", Title = "new title", Body = "new body",
            Scope = AnnouncementScope.Community, CommunityId = "g07d-community",
            Created = DateTimeOffset.UtcNow
        }, Helper, RolesOf(Roles.ModeratorComponent("g07d-community")), session);

        var announcement = await LoadAsync<Announcement>(store, "g07d-ann");
        Assert.Equal("new title", announcement.Title);
        Assert.Equal("new body", announcement.Body);

        await AssertEditAuditRows(store, "g07d-ann", count: 1);
    }

    [Fact(DisplayName = "Announcement UpdateAsync: a narrowed grant without `post` refuses with exactly one Deny row")]
    public async Task AnnouncementUpdate_UntickedPostAction_ThrowsWithSingleDenyRow()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // A narrowed grant: the helper may read but not post — the unticked
        // action must refuse at the write seam (invariant C-4).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed,
            scope: [HelperScope.HelperActionId.Read]);
        var svc = new AnnouncementService(store, userInfo, new ProfileSettingsService(store), actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));
        await Plant(store, new Announcement
        {
            Id = "g07d-refused-ann", AuthorId = Managed, Title = "t", Body = "unchanged",
            Scope = AnnouncementScope.Community, CommunityId = "g07d-community",
            Created = DateTimeOffset.UtcNow
        });

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
        {
            using var session = store.OpenSession(new Marten.Services.SessionOptions());
            return svc.UpdateAsync(new Announcement
            {
                Id = "g07d-refused-ann", Title = "new title", Body = "new body",
                Scope = AnnouncementScope.Community, CommunityId = "g07d-community",
                Created = DateTimeOffset.UtcNow
            }, Helper, RolesOf(Roles.ModeratorComponent("g07d-community")), session);
        });

        var announcement = await LoadAsync<Announcement>(store, "g07d-refused-ann");
        Assert.Equal("unchanged", announcement.Body);

        var ct = TestContext.Current.CancellationToken;
        await using var read = store.QuerySession();
        var rows = await read.Query<AccessAudit>()
            .Where(a => a.Action == "delegation.edit" || a.Action == "delegation.resolve")
            .ToListAsync(ct);
        var row = Assert.Single(rows);
        Assert.Equal("delegation.resolve", row.Action);
        Assert.Equal(AccessOutcome.Deny, row.Outcome);
        Assert.Equal(AccessVia.Delegation, row.Via);
        Assert.Equal(Helper, row.ActorId);
        Assert.Equal(Managed, row.EffectivePrincipalId);
    }

    [Fact(DisplayName = "Announcement DeleteCommentAsync: acting in scope soft-deletes the managed account's comment with Allow delegation rows")]
    public async Task AnnouncementCommentDelete_ActingInScope_SoftDeletesWithDelegationAudit()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // The acting write seam needs a live grant carrying `comment` (GD1:
        // `comment` covers comments) — otherwise the delete lane refuses (the
        // seam re-checks the grant per call).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var svc = new AnnouncementService(store, userInfo, new ProfileSettingsService(store), actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));
        await Plant(store, new Announcement
        {
            Id = "g07d-comment-ann", AuthorId = Managed, Title = "t", Body = "b",
            Scope = AnnouncementScope.Public, Created = DateTimeOffset.UtcNow
        });
        // The comment was authored **as the managed account** (the FD2 pair):
        // AuthorId = managed, ActedById = the helper. The delete lane must
        // resolve the editor through the seam — not compare the raw actor.
        await Plant(store, new AnnouncementComment
        {
            Id = "g07d-comment", AnnouncementId = "g07d-comment-ann",
            AuthorId = Managed, ActedById = Helper, Body = "old comment",
            Created = DateTimeOffset.UtcNow
        });

        await using var session = store.OpenSession(new Marten.Services.SessionOptions());
        await svc.DeleteAnnouncementCommentAsync("g07d-comment-ann", "g07d-comment",
            Helper, NoRoles, session);

        var comment = await LoadAsync<AnnouncementComment>(store, "g07d-comment");
        Assert.NotNull(comment.DeletedAt);

        // One Allow delegation.edit row: the seam writes one when it resolves
        // the editor (GD2). The lane's own announcementcomment.delete row is
        // audited too.
        await AssertEditAuditRows(store, "g07d-comment", count: 1);
        var deleteRows = await CountRowsAsync(store, "announcementcomment.delete");
        Assert.Equal(1, deleteRows);
    }

    [Fact(DisplayName = "Announcement DeleteCommentAsync: a narrowed grant without `comment` refuses with exactly one Deny row")]
    public async Task AnnouncementCommentDelete_UntickedCommentAction_ThrowsWithSingleDenyRow()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // A narrowed grant: the helper may read but not comment — the unticked
        // action must refuse at the write seam (invariant C-4).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed,
            scope: [HelperScope.HelperActionId.Read]);
        var svc = new AnnouncementService(store, userInfo, new ProfileSettingsService(store), actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));
        await Plant(store, new Announcement
        {
            Id = "g07d-comment-ann", AuthorId = Managed, Title = "t", Body = "b",
            Scope = AnnouncementScope.Public, Created = DateTimeOffset.UtcNow
        });
        await Plant(store, new AnnouncementComment
        {
            Id = "g07d-refused-comment", AnnouncementId = "g07d-comment-ann",
            AuthorId = Managed, ActedById = Helper, Body = "old comment",
            Created = DateTimeOffset.UtcNow
        });

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
        {
            using var session = store.OpenSession(new Marten.Services.SessionOptions());
            return svc.DeleteAnnouncementCommentAsync("g07d-comment-ann", "g07d-refused-comment",
                Helper, NoRoles, session);
        });

        var comment = await LoadAsync<AnnouncementComment>(store, "g07d-refused-comment");
        Assert.Null(comment.DeletedAt);

        var ct = TestContext.Current.CancellationToken;
        await using var read = store.QuerySession();
        var rows = await read.Query<AccessAudit>()
            .Where(a => a.Action == "delegation.edit" || a.Action == "delegation.resolve")
            .ToListAsync(ct);
        var row = Assert.Single(rows);
        Assert.Equal("delegation.resolve", row.Action);
        Assert.Equal(AccessOutcome.Deny, row.Outcome);
        Assert.Equal(AccessVia.Delegation, row.Via);
        Assert.Equal(Helper, row.ActorId);
        Assert.Equal(Managed, row.EffectivePrincipalId);
    }

    // ── 5 — the no-seam default (legacy positional construction) ──────────

    [Fact(DisplayName = "All four batch-2 lanes: the no-seam default keeps ActedById null on every surface")]
    public async Task AllBatch2Lanes_NoSeam_StoresNullActedById()
    {
        var store = await BootStoreAsync();
        var (userInfo, authz) = Services(store, actingAsOwnerId: null);
        // The legacy positional construction (no acting-as seam) — the default
        // no-marker posture on every batch-2 surface.
        var announcements = new AnnouncementService(store, userInfo, new ProfileSettingsService(store), actingAs: new Kumunita.Core.Authorization.NoActingAsContext(), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!));
        var todos = new TodoCommentService(store, authz, userInfo, actingAs: new Kumunita.Core.Authorization.NoActingAsContext(), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!));
        var rsvpLane = new EventRsvpGuardianService(store, userInfo, actingAs: new Kumunita.Core.Authorization.NoActingAsContext(), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!));
        var inventory = new InventoryService(store, authz, userInfo, actingAs: new Kumunita.Core.Authorization.NoActingAsContext(), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!));

        await Plant(store, new Announcement { Id = "acted-b2-ann", AuthorId = Managed, Title = "t", Body = "b", Scope = AnnouncementScope.Public, Created = DateTimeOffset.UtcNow });
        await Plant(store, new TodoItem { Id = "acted-b2-todo", AuthorId = Helper, Title = "todo", Created = DateTimeOffset.UtcNow, Audience = null });
        await Plant(store, new Event { Id = "acted-b2-event", Title = "t", Body = "b", AuthorId = Managed, Start = DateTimeOffset.UtcNow, End = DateTimeOffset.UtcNow.AddHours(1), IsDraft = false });
        await Plant(store, new InventoryItem { Id = "acted-b2-item", Name = "item", OwnerKind = "shared", AuthorId = Managed, Created = DateTimeOffset.UtcNow });

        var comment = await CreateCommentAsync(store, announcements, "acted-b2-ann", Helper);
        Assert.Null(comment.ActedById);

        var todoComment = await todos.CreateTodoCommentAsync(
            "acted-b2-todo", Helper, NoRoles, "a comment", null, null, TestContext.Current.CancellationToken);
        Assert.Null(todoComment.ActedById);

        var rsvp = await rsvpLane.RsvpAsync("acted-b2-event", Helper, RsvpStatus.Going, TestContext.Current.CancellationToken);
        Assert.Null(rsvp.ActedById);

        var checkout = await inventory.CheckOutAsync("acted-b2-item", Helper, NoRoles, null, TestContext.Current.CancellationToken);
        Assert.Null(checkout.ActedById);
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
            EventDocTypes.Configure(opts);
            ProjectDocTypes.Configure(opts);
            InventoryDocTypes.Configure(opts);
        });
        await store.Storage.Database.ApplyAllConfiguredChangesToDatabaseAsync(
            null, null, TestContext.Current.CancellationToken);
        return store;
    }

    /// <summary>Compose the service pair: <see cref="UserInfoService"/> +
    /// <see cref="AuthorizationService"/> (the acting-as marker is the mutable
    /// test context; a null owner is the no-switch default).</summary>
    private static (UserInfoService User, AuthorizationService Authz) Services(IDocumentStore store, string? actingAsOwnerId)
    {
        var userInfo = new UserInfoService(store);
        var authz = new AuthorizationService(store, userInfo, new MutableActingAsContext(actingAsOwnerId));
        return (userInfo, authz);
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

    private static async Task<T> LoadAsync<T>(IDocumentStore store, string id) where T : class
    {
        var ct = TestContext.Current.CancellationToken;
        await using var r = store.QuerySession();
        var loaded = await r.LoadAsync<T>(id, ct);
        Assert.NotNull(loaded);
        return loaded!;
    }

    /// <summary>The count of committed <c>AccessAudit</c> rows carrying the
    /// action (the G07d delegation-pin helper).</summary>
    private static async Task<int> CountRowsAsync(IDocumentStore store, string action)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var read = store.QuerySession();
        var rows = await read.Query<AccessAudit>()
            .Where(a => a.Action == action)
            .ToListAsync(ct);
        return rows.Count;
    }

    /// <summary>The G07d edit-audit pin (GD2): the <c>delegation.edit</c>
    /// rows the seam wrote while resolving the editor — Outcome Allow, Via
    /// Delegation, actor = the helper, effective principal = the managed
    /// account, target = the item id.</summary>
    private static async Task AssertEditAuditRows(IDocumentStore store, string targetId, int count)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var read = store.QuerySession();
        var rows = await read.Query<AccessAudit>()
            .Where(a => a.Action == "delegation.edit" && a.TargetId == targetId)
            .ToListAsync(ct);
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

    /// <summary>The announcement comment create lane over a caller-owned session
    /// (the lane takes the caller's <see cref="IDocumentSession"/>, the same-transaction lane).</summary>
    private static async Task<AnnouncementComment> CreateCommentAsync(
        IDocumentStore store, AnnouncementService svc, string announcementId, string actorId)
    {
        await using var session = store.OpenSession(new Marten.Services.SessionOptions());
        return await svc.CreateAnnouncementCommentAsync(announcementId, actorId, NoRoles, "a comment", null, session);
    }

    /// <summary>The mutable acting-as marker for the tests: the managed account
    /// the helper acts for (null = no switch — the thin-token default).</summary>
    private sealed class MutableActingAsContext(string? actingAsOwnerId) : IActingAsContext
    {
        public string? ActingAsOwnerId { get; set; } = actingAsOwnerId;

        public void SetActingAs(string? ownerId) => ActingAsOwnerId = ownerId;
    }
}