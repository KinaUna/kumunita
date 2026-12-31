using Kumunita.Core;
using Kumunita.Core.Authorization;
using Kumunita.Core.Identity;
using Kumunita.Core.Inventory;
using Kumunita.Core.UserInfo;
using Marten;
using Xunit;

namespace Kumunita.Core.Tests;

/// <summary>
/// The <see cref="InventoryService.CheckInAsync"/> acting-as pins
/// (IMPROVE-SOCIETY round 5, H01a / HD1): a helper acting as a managed person
/// can return what they borrowed for them — the holder branch resolves the
/// editor through <see cref="IActingAuthorship.ResolveEditorAsync"/> and
/// compares it inline with <see cref="InventoryCheckout.BorrowerId"/> /
/// <see cref="InventoryItem.CurrentHolderId"/> (GD1 covers check-in — the
/// action that created the open checkout, <c>inventory.checkout</c>, covers
/// closing it). Same harness shape as
/// <see cref="InventoryServiceTests"/>: a fresh scratch Postgres per test,
/// <c>CoreDocTypes</c> + <c>InventoryDocTypes</c>, the live
/// <see cref="UserInfoService"/> behind the real <see cref="ActingAuthorship"/>
/// seam.
/// </summary>
public class InventoryServiceCheckInActingTests(PostgresFixture fixture)
{
    private static readonly IReadOnlySet<string> MemberRoles =
        new HashSet<string>(StringComparer.Ordinal) { Roles.Member };

    // ── 1 — helper borrows as Ingrid, then returns as Ingrid ──────────────

    [Fact(DisplayName = "CheckIn as the managed person closes the helper's open checkout (HD1)")]
    public async Task CheckIn_AsManagedPerson_ClosesOpenCheckout_OneDelegationEditRow()
    {
        var store = await BootStoreAsync();
        const string ingrid = "u-h01a-ingrid";   // the managed account
        const string helper = "u-h01a-helper";   // acting as Ingrid

        await userInfo_grant(store, ingrid, helper);
        var (svc, ctx) = Services(store, actingAsOwnerId: ingrid);

        // The item is a community item — the checkout lane's broad standing
        // admits any signed-in member.
        await Plant(store, new InventoryItem
        {
            Id = "h01a-item",
            Name = "Ladder",
            OwnerKind = "community",
            AuthorId = "h01a-creator",
            Audience = null,
            Created = DateTimeOffset.UtcNow,
        });

        // (a) The helper checks out as Ingrid — the open record's BorrowerId
        // is the managed account (the FD2 pair, ADR 0308 D4).
        var checkout = await svc.CheckOutAsync("h01a-item", helper, MemberRoles, note: null,
            ct: TestContext.Current.CancellationToken);
        Assert.Equal(ingrid, checkout.BorrowerId);
        Assert.Equal(helper, checkout.ActedById);

        // (b) Still acting as Ingrid, the helper returns the item: the open
        // checkout closes, the item is back in the pool.
        var closed = await svc.CheckInAsync("h01a-item", helper, MemberRoles,
            TestContext.Current.CancellationToken);

        Assert.Equal(checkout.Id, closed.Id);
        Assert.NotNull(closed.CheckedInAt);
        Assert.Empty(await OpenCheckouts(store, "h01a-item"));
        var item = (await LoadItem(store, "h01a-item"))!;
        Assert.Null(item.CurrentHolderId);

        // (c) Exactly one delegation.edit Allow row — the editor seam's record
        // of the delegated check-in (GD2: actor = the helper, effective
        // principal = the managed account, target = the item).
        var edits = await DelegationRows(store, action: "delegation.edit");
        var allow = Assert.Single(edits, r => r.Outcome == AccessOutcome.Allow);
        Assert.Equal(AccessVia.Delegation, allow.Via);
        Assert.Equal(helper, allow.ActorId);
        Assert.Equal(ingrid, allow.EffectivePrincipalId);
        Assert.Equal("h01a-item", allow.TargetId);

        // The inventory check-in lane still wrote its own Allow row.
        var checkin = await InventoryAudits(store, actor: helper, targetId: "h01a-item");
        Assert.Contains(checkin, a => a.Action == "inventory.checkin" && a.Outcome == AccessOutcome.Allow);
    }

    // ── 2 — inventory.checkout unticked → refused ─────────────────────────

    [Fact(DisplayName = "CheckIn refuses when the acting-as grant lacks inventory.checkout")]
    public async Task CheckIn_UntickedGrantAction_Refuses()
    {
        var store = await BootStoreAsync();
        const string ingrid = "u-h01b-ingrid";
        const string helper = "u-h01b-helper";

        // A narrowed grant: the helper may read but not check out inventory —
        // unticking the action removes the right to close the loan (GD1).
        await userInfo_grant(store, ingrid, helper,
            scope: [HelperScope.HelperActionId.Read]);
        var (svc, _) = Services(store, actingAsOwnerId: ingrid);

        // Plant the open checkout as if Ingrid held it (the write lane under
        // test refuses before anything is written). The item is a **private**
        // item so the check-in lane's D5 standing probe (holder ∪ creator ∪
        // GlobalAdmin) — not the acting-as seam — is what refuses: the inline
        // plain-identity holder comparison does not resolve the acting-as
        // editor, so today the helper is refused before any delegation audit
        // row is written (the H01a seam gap).
        await Plant(store, new InventoryItem
        {
            Id = "h01b-item",
            Name = "Ladder",
            OwnerKind = "private",
            AuthorId = "h01b-creator",
            Audience = Audience(ingrid),
            CurrentHolderId = ingrid,
            Created = DateTimeOffset.UtcNow,
        });
        await Plant(store, new InventoryCheckout
        {
            Id = "h01b-co",
            ItemId = "h01b-item",
            BorrowerId = ingrid,
            CheckedOutAt = DateTimeOffset.UtcNow,
            CheckedInAt = null,
        });

        // The seam refuses on the out-of-scope grant (the refusal row is
        // CanActForAsync's — delegation.resolve, Deny — the seam does not
        // re-log, GD2).
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => svc.CheckInAsync("h01b-item", helper, MemberRoles,
                TestContext.Current.CancellationToken));

        var resolves = await DelegationRows(store, action: "delegation.resolve");
        var deny = Assert.Single(resolves, r => r.Outcome == AccessOutcome.Deny);
        Assert.Equal(helper, deny.ActorId);
        Assert.Equal(ingrid, deny.EffectivePrincipalId);

        // Nothing closed: the record is still open, the item still held.
        Assert.Single(await OpenCheckouts(store, "h01b-item"));
        var item = (await LoadItem(store, "h01b-item"))!;
        Assert.Equal(ingrid, item.CurrentHolderId);
    }

    // ── 3 — not acting → helper can't return Ingrid's loan ────────────────

    [Fact(DisplayName = "Not acting, a helper cannot return Ingrid's loan")]
    public async Task CheckIn_NotActing_HelperCannotReturnManagedPersonsLoan()
    {
        var store = await BootStoreAsync();
        const string ingrid = "u-h01c-ingrid";
        const string helper = "u-h01c-helper";

        // The helper holds a live grant (so the marker would resolve in scope),
        // but the request is NOT acting — the holder branch compares against
        // the recorded BorrowerId / CurrentHolderId and refuses.
        await userInfo_grant(store, ingrid, helper);
        var (svc, _) = Services(store, actingAsOwnerId: null);

        await Plant(store, new InventoryItem
        {
            Id = "h01c-item",
            Name = "Drill",
            OwnerKind = "community",
            AuthorId = "h01c-creator",
            Audience = null,
            CurrentHolderId = ingrid,
            Created = DateTimeOffset.UtcNow,
        });
        await Plant(store, new InventoryCheckout
        {
            Id = "h01c-co",
            ItemId = "h01c-item",
            BorrowerId = ingrid,
            CheckedOutAt = DateTimeOffset.UtcNow,
            CheckedInAt = null,
        });

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => svc.CheckInAsync("h01c-item", helper, MemberRoles,
                TestContext.Current.CancellationToken));

        // The standing Deny row commits (C-M16·2); the loan stays open.
        var denies = await InventoryAudits(store, actor: helper, targetId: "h01c-item");
        Assert.Contains(denies, a => a.Action == "inventory.checkin" && a.Outcome == AccessOutcome.Deny);
        Assert.Single(await OpenCheckouts(store, "h01c-item"));
        var item = (await LoadItem(store, "h01c-item"))!;
        Assert.Equal(ingrid, item.CurrentHolderId);
    }

    // ── helpers ────────────────────────────────────────────────────────────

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
            InventoryDocTypes.Configure(opts);
        });
        await store.Storage.Database.ApplyAllConfiguredChangesToDatabaseAsync(
            null, null, TestContext.Current.CancellationToken);
        return store;
    }

    /// <summary>The helper grant the managed account's HelperScope preset carries
    /// (inventory.checkout included); an explicit <paramref name="scope"/>
    /// replaces it for the narrowed-grant pin.</summary>
    private static async Task userInfo_grant(IDocumentStore store, string ownerId, string delegateId,
        IReadOnlyList<string>? scope = null)
    {
        var userInfo = new UserInfoService(store);
        await userInfo.CreateGrantAsync(ownerId, delegateId, actorId: ownerId, scope: scope);
    }

    /// <summary>Compose the service over the live seam: the mutable acting-as
    /// marker + the real <see cref="ActingAuthorship"/> over the live
    /// <see cref="UserInfoService"/> (the grant rows and the refusal audit
    /// posture come from the live service, not a substitute).</summary>
    private static (InventoryService Svc, MutableActingAsContext Ctx) Services(
        IDocumentStore store, string? actingAsOwnerId)
    {
        var userInfo = new UserInfoService(store);
        var authz = new AuthorizationService(store, userInfo);
        var ctx = new MutableActingAsContext(actingAsOwnerId);
        var inv = new InventoryService(store, authz, userInfo, ctx,
            new ActingAuthorship(ctx, userInfo));
        return (inv, ctx);
    }

    /// <summary>The mutable acting-as marker (the request-scoped seam — the
    /// managed account the helper acts for; null = no switch).</summary>
    private sealed class MutableActingAsContext(string? actingAsOwnerId) : IActingAsContext
    {
        public string? ActingAsOwnerId { get; set; } = actingAsOwnerId;

        public void SetActingAs(string? ownerId) => ActingAsOwnerId = ownerId;
    }

    private static Audience Audience(string id)
        => new(AudienceMode.Any, [new AudienceGrant(GrantKind.User, id)]);

    private static async Task Plant(IDocumentStore store, object document)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var w = store.OpenSession(new Marten.Services.SessionOptions());
        w.Store(document);
        await w.SaveChangesAsync(ct);
    }

    private static async Task<InventoryItem?> LoadItem(IDocumentStore store, string id)
    {
        await using var s = store.QuerySession();
        return await s.LoadAsync<InventoryItem>(id, TestContext.Current.CancellationToken);
    }

    private static async Task<IReadOnlyList<AccessAudit>> InventoryAudits(
        IDocumentStore store, string? actor = null, string? targetId = null)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var s = store.QuerySession();
        var q = s.Query<AccessAudit>().Where(a => a.TargetKind == "inventory");
        if (actor is not null) q = q.Where(a => a.ActorId == actor);
        if (targetId is not null) q = q.Where(a => a.TargetId == targetId);
        return await q.ToListAsync(ct);
    }

    private static async Task<IReadOnlyList<AccessAudit>> DelegationRows(
        IDocumentStore store, string action)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var s = store.QuerySession();
        return await s.Query<AccessAudit>()
            .Where(a => a.Action == action)
            .ToListAsync(ct);
    }

    private static async Task<IReadOnlyList<InventoryCheckout>> OpenCheckouts(IDocumentStore store, string itemId)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var s = store.QuerySession();
        return await s.Query<InventoryCheckout>()
            .Where(c => c.ItemId == itemId && c.CheckedInAt == null)
            .ToListAsync(ct);
    }
}