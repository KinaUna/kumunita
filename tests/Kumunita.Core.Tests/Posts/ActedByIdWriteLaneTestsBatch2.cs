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

namespace Kumunita.Core.Tests;

/// <summary>
/// The <c>ActedById</c> (additive, ADR 0004 §B.1) **batch-2** write lanes — the
/// managed-account helper seam's write side (ADR 0308 D4): while a helper acts
/// for a managed account, the batch-2 write lanes record the acting-as owner
/// (<c>ActedById</c>) alongside the authoring actor (<c>AuthorId</c> /
/// <c>UserId</c> / <c>BorrowerId</c>). The four surfaces: the announcement
/// comment lane (<c>AnnouncementService.CreateAnnouncementCommentAsync</c>),
/// the to-do comment lane (<c>TodoCommentService.CreateTodoCommentAsync</c>),
/// the event RSVP self-lane (<c>EventRsvpGuardianService.RsvpAsync</c>), and the
/// inventory check-out lane (<c>InventoryService.CheckOutAsync</c>). The
/// acting-as state is read from the request-scoped <see cref="IActingAsContext"/>
/// seam, never an identity claim (the thin-token invariant, ADR 0308 D9 +
/// ADR 0001 §B).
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

    // ── 1 — acting announcement comment stores both ids ────────────────────

    [Fact(DisplayName = "CreateAnnouncementCommentAsync: acting comment stores AuthorId=actor and ActedById=managed")]
    public async Task CreateAnnouncementCommentAsync_WhileActing_StoresBothIds()
    {
        var store = await BootStoreAsync();
        var svc = new AnnouncementService(store, new UserInfoService(store), new ProfileSettingsService(store), actingAs: new MutableActingAsContext(Managed));
        await Plant(store, new Announcement { Id = "acted-b2-ann", AuthorId = Managed, Title = "t", Body = "b", Scope = AnnouncementScope.Public, Created = DateTimeOffset.UtcNow });

        var comment = await CreateCommentAsync(store, svc, "acted-b2-ann", Helper);

        Assert.Equal(Helper, comment.AuthorId);
        Assert.Equal(Managed, comment.ActedById);

        var loaded = await LoadAsync<AnnouncementComment>(store, comment.Id);
        Assert.Equal(Helper, loaded.AuthorId);
        Assert.Equal(Managed, loaded.ActedById);
    }

    [Fact(DisplayName = "CreateAnnouncementCommentAsync: no acting-as marker keeps ActedById null (the helper is themself)")]
    public async Task CreateAnnouncementCommentAsync_WithoutSwitch_StoresNullActedById()
    {
        var store = await BootStoreAsync();
        var svc = new AnnouncementService(store, new UserInfoService(store), new ProfileSettingsService(store), actingAs: new MutableActingAsContext(null));
        await Plant(store, new Announcement { Id = "acted-b2-ann", AuthorId = Managed, Title = "t", Body = "b", Scope = AnnouncementScope.Public, Created = DateTimeOffset.UtcNow });

        var comment = await CreateCommentAsync(store, svc, "acted-b2-ann", Helper);

        Assert.Equal(Helper, comment.AuthorId);
        Assert.Null(comment.ActedById);

        var loaded = await LoadAsync<AnnouncementComment>(store, comment.Id);
        Assert.Null(loaded.ActedById);
    }

    // ── 2 — acting to-do comment stores both ids ──────────────────────────

    [Fact(DisplayName = "CreateTodoCommentAsync: acting comment stores AuthorId=actor and ActedById=managed")]
    public async Task CreateTodoCommentAsync_WhileActing_StoresBothIds()
    {
        var store = await BootStoreAsync();
        var (userInfo, authz) = Services(store, actingAsOwnerId: Managed);
        var svc = new TodoCommentService(store, authz, userInfo, actingAs: new MutableActingAsContext(Managed));
        await Plant(store, new TodoItem { Id = "acted-b2-todo", AuthorId = Helper, Title = "todo", Created = DateTimeOffset.UtcNow, Audience = null });

        var comment = await svc.CreateTodoCommentAsync(
            "acted-b2-todo", Helper, NoRoles, "a comment", null, null, TestContext.Current.CancellationToken);

        Assert.Equal(Helper, comment.AuthorId);
        Assert.Equal(Managed, comment.ActedById);

        var loaded = await LoadAsync<TodoComment>(store, comment.Id);
        Assert.Equal(Helper, loaded.AuthorId);
        Assert.Equal(Managed, loaded.ActedById);
    }

    [Fact(DisplayName = "CreateTodoCommentAsync: no acting-as marker keeps ActedById null (the helper is themself)")]
    public async Task CreateTodoCommentAsync_WithoutSwitch_StoresNullActedById()
    {
        var store = await BootStoreAsync();
        var (userInfo, authz) = Services(store, actingAsOwnerId: null);
        var svc = new TodoCommentService(store, authz, userInfo, actingAs: new MutableActingAsContext(null));
        await Plant(store, new TodoItem { Id = "acted-b2-todo", AuthorId = Helper, Title = "todo", Created = DateTimeOffset.UtcNow, Audience = null });

        var comment = await svc.CreateTodoCommentAsync(
            "acted-b2-todo", Helper, NoRoles, "a comment", null, null, TestContext.Current.CancellationToken);

        Assert.Equal(Helper, comment.AuthorId);
        Assert.Null(comment.ActedById);

        var loaded = await LoadAsync<TodoComment>(store, comment.Id);
        Assert.Null(loaded.ActedById);
    }

    // ── 3 — acting event RSVP stores both ids ─────────────────────────────

    [Fact(DisplayName = "RsvpAsync: acting RSVP stores UserId=actor and ActedById=managed")]
    public async Task RsvpAsync_WhileActing_StoresBothIds()
    {
        var store = await BootStoreAsync();
        var (userInfo, _) = Services(store, actingAsOwnerId: null);
        var svc = new EventRsvpGuardianService(store, userInfo, actingAs: new MutableActingAsContext(Managed));
        await Plant(store, new Event { Id = "acted-b2-event", Title = "t", Body = "b", AuthorId = Managed, Start = DateTimeOffset.UtcNow, End = DateTimeOffset.UtcNow.AddHours(1), IsDraft = false });

        var rsvp = await svc.RsvpAsync("acted-b2-event", Helper, RsvpStatus.Going, TestContext.Current.CancellationToken);

        Assert.Equal(Helper, rsvp.UserId);
        Assert.Equal(Managed, rsvp.ActedById);

        var loaded = await LoadAsync<EventRsvp>(store, rsvp.Id);
        Assert.Equal(Helper, loaded.UserId);
        Assert.Equal(Managed, loaded.ActedById);
    }

    [Fact(DisplayName = "RsvpAsync: no acting-as marker keeps ActedById null (the helper is themself)")]
    public async Task RsvpAsync_WithoutSwitch_StoresNullActedById()
    {
        var store = await BootStoreAsync();
        var (userInfo, _) = Services(store, actingAsOwnerId: null);
        var svc = new EventRsvpGuardianService(store, userInfo, actingAs: new MutableActingAsContext(null));
        await Plant(store, new Event { Id = "acted-b2-event", Title = "t", Body = "b", AuthorId = Managed, Start = DateTimeOffset.UtcNow, End = DateTimeOffset.UtcNow.AddHours(1), IsDraft = false });

        var rsvp = await svc.RsvpAsync("acted-b2-event", Helper, RsvpStatus.Going, TestContext.Current.CancellationToken);

        Assert.Equal(Helper, rsvp.UserId);
        Assert.Null(rsvp.ActedById);

        var loaded = await LoadAsync<EventRsvp>(store, rsvp.Id);
        Assert.Null(loaded.ActedById);
    }

    // ── 4 — acting inventory check-out stores both ids ────────────────────

    [Fact(DisplayName = "CheckOutAsync: acting check-out stores BorrowerId=actor and ActedById=managed")]
    public async Task CheckOutAsync_WhileActing_StoresBothIds()
    {
        var store = await BootStoreAsync();
        var (userInfo, authz) = Services(store, actingAsOwnerId: null);
        var svc = new InventoryService(store, authz, userInfo, actingAs: new MutableActingAsContext(Managed));
        await Plant(store, new InventoryItem { Id = "acted-b2-item", Name = "item", OwnerKind = "shared", AuthorId = Managed, Created = DateTimeOffset.UtcNow });

        var checkout = await svc.CheckOutAsync("acted-b2-item", Helper, NoRoles, null, TestContext.Current.CancellationToken);

        Assert.Equal(Helper, checkout.BorrowerId);
        Assert.Equal(Managed, checkout.ActedById);

        var loaded = await LoadAsync<InventoryCheckout>(store, checkout.Id);
        Assert.Equal(Helper, loaded.BorrowerId);
        Assert.Equal(Managed, loaded.ActedById);
    }

    [Fact(DisplayName = "CheckOutAsync: no acting-as marker keeps ActedById null (the helper is themself)")]
    public async Task CheckOutAsync_WithoutSwitch_StoresNullActedById()
    {
        var store = await BootStoreAsync();
        var (userInfo, authz) = Services(store, actingAsOwnerId: null);
        var svc = new InventoryService(store, authz, userInfo, actingAs: new MutableActingAsContext(null));
        await Plant(store, new InventoryItem { Id = "acted-b2-item", Name = "item", OwnerKind = "shared", AuthorId = Managed, Created = DateTimeOffset.UtcNow });

        var checkout = await svc.CheckOutAsync("acted-b2-item", Helper, NoRoles, null, TestContext.Current.CancellationToken);

        Assert.Equal(Helper, checkout.BorrowerId);
        Assert.Null(checkout.ActedById);

        var loaded = await LoadAsync<InventoryCheckout>(store, checkout.Id);
        Assert.Null(loaded.ActedById);
    }

    // ── 5 — the no-seam default (legacy positional construction) ──────────

    [Fact(DisplayName = "All four batch-2 lanes: the no-seam default keeps ActedById null on every surface")]
    public async Task AllBatch2Lanes_NoSeam_StoresNullActedById()
    {
        var store = await BootStoreAsync();
        var (userInfo, authz) = Services(store, actingAsOwnerId: null);
        // The legacy positional construction (no acting-as seam) — the default
        // no-marker posture on every batch-2 surface.
        var announcements = new AnnouncementService(store, userInfo, new ProfileSettingsService(store));
        var todos = new TodoCommentService(store, authz, userInfo);
        var rsvpLane = new EventRsvpGuardianService(store, userInfo);
        var inventory = new InventoryService(store, authz, userInfo);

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