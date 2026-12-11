using Kumunita.Core;
using Kumunita.Core.Authorization;
using Kumunita.Core.UserInfo;
using Marten;
using Marten.Services;
using Xunit;

namespace Kumunita.Core.Tests.UserInfo;

/// <summary>
/// The acting-as grant resolution (ADR 0308 D3/D9) — the read side of the
/// managed-account helper seam:
/// <see cref="IUserInfoService.GetActiveGrantForOwnerAsync"/> (the named-owner
/// grant query the "acting as" switch needs) and
/// <see cref="IUserInfoService.CanActForAsync"/> (the action-scoped resolution:
/// "may this actor perform action X for managed account Y?").
/// <para>
/// Same harness as <see cref="ManagedAccountGrantSeamTests"/>: a fresh scratch
/// Postgres DB per test (<see cref="PostgresFixture.NewDatabaseAsync"/>), the
/// Marten store bootstrapped with the M0 <see cref="KumunitaFeature"/>, the M1
/// hand-rolled <see cref="AuthorizationFeature"/>, and the M1 domain-document
/// registrations (<see cref="CoreDocTypes.Configure"/>), applied against the
/// fresh DB via <c>ApplyAllConfiguredChangesToDatabaseAsync</c>.
/// </para>
/// </summary>
public class ActingAsGrantResolutionTests(PostgresFixture fixture)
{
    // ── 1 — a helper's action on a managed account resolves through the grant ──

    [Fact]
    public async Task CanActForAsync_ResolvesThroughTheGrant()
    {
        var store = await BootStoreAsync();
        var svc = new UserInfoService(store);

        const string managed = "u-managed-1";
        const string helper = "u-helper-1";

        // The approve lane (I33) shape: the managed account grants the helper
        // the fixed preset scope (I35 CreateGrantAsync).
        await svc.CreateGrantAsync(managed, helper, actorId: managed);

        // A preset action resolves true through the grant (the standing exists).
        Assert.True(await svc.CanActForAsync(helper, managed, HelperScope.HelperActionId.Post));
        Assert.True(await svc.CanActForAsync(helper, managed, HelperScope.HelperActionId.Read));
        Assert.True(await svc.CanActForAsync(helper, managed, HelperScope.HelperActionId.InventoryCheckout));
    }

    // ── 2 — an action outside the grant's scope is refused ────────────────────

    [Fact]
    public async Task CanActForAsync_RefusesActionOutsideTheGrantScope()
    {
        var store = await BootStoreAsync();
        var svc = new UserInfoService(store);

        const string managed = "u-managed-2";
        const string helper = "u-helper-2";

        await svc.CreateGrantAsync(managed, helper, actorId: managed);

        // A Never id can never resolve true by construction (the narrowable-only
        // rule — HelperScope.Narrow removes, never adds): the resolution refuses
        // it even though the id is part of the closed vocabulary.
        Assert.False(await svc.CanActForAsync(helper, managed, HelperScope.HelperActionId.AccountManagement));
        Assert.False(await svc.CanActForAsync(helper, managed, HelperScope.HelperActionId.GrantChanges));
        Assert.False(await svc.CanActForAsync(helper, managed, HelperScope.HelperActionId.Export));
        Assert.False(await svc.CanActForAsync(helper, managed, HelperScope.HelperActionId.Delete));
        Assert.False(await svc.CanActForAsync(helper, managed, HelperScope.HelperActionId.Vote));
    }

    // ── 3 — a narrowed grant refuses what a preset grant would allow ─────────

    [Fact]
    public async Task CanActForAsync_NarrowedGrantRefusesTheNarrowedAction()
    {
        var store = await BootStoreAsync();
        var svc = new UserInfoService(store);

        const string managed = "u-managed-3";
        const string helper = "u-helper-3";

        var grant = await svc.CreateGrantAsync(managed, helper, actorId: managed);

        // The narrowed action resolves before narrowing...
        Assert.True(await svc.CanActForAsync(helper, managed, HelperScope.HelperActionId.Post));

        // ...and is refused after the approver narrows the grant (the scope is
        // checked against the LIVE grant, not the preset alone).
        await svc.NarrowGrantAsync(grant.Id, managed, [HelperScope.HelperActionId.Post]);
        Assert.False(await svc.CanActForAsync(helper, managed, HelperScope.HelperActionId.Post));

        // A still-preset action keeps resolving (narrowing removes one id only).
        Assert.True(await svc.CanActForAsync(helper, managed, HelperScope.HelperActionId.React));
    }

    // ── 4 — an expired grant refuses ─────────────────────────────────────────

    [Fact]
    public async Task CanActForAsync_ExpiredGrantRefuses()
    {
        var store = await BootStoreAsync();
        var svc = new UserInfoService(store);

        const string managed = "u-managed-4";
        const string helper = "u-helper-4";

        // Seed an expired grant directly (To in the past) — the resolution must
        // refuse it (the window predicate lives on the row, not the preset).
        var expired = new DelegationGrant
        {
            Id = "grant-expired-resolution",
            OwnerId = managed,
            DelegateId = helper,
            Scope = [.. HelperScope.Preset],
            From = DateTimeOffset.UtcNow.AddDays(-30),
            To = DateTimeOffset.UtcNow.AddDays(-1) // strictly past
        };
        await using (var session = store.OpenSession(new SessionOptions()))
        {
            session.Store(expired);
            await session.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        Assert.False(await svc.CanActForAsync(helper, managed, HelperScope.HelperActionId.Post));
    }

    // ── 5 — a revoked grant refuses ──────────────────────────────────────────

    [Fact]
    public async Task CanActForAsync_RevokedGrantRefuses()
    {
        var store = await BootStoreAsync();
        var svc = new UserInfoService(store);

        const string managed = "u-managed-5";
        const string helper = "u-helper-5";

        var grant = await svc.CreateGrantAsync(managed, helper, actorId: managed);
        Assert.True(await svc.CanActForAsync(helper, managed, HelperScope.HelperActionId.Post));

        await svc.RevokeGrantAsync(grant.Id, managed);

        // Strong consistency (invariant C-4): the loss is live on the very next
        // call — the revoked grant refuses.
        Assert.False(await svc.CanActForAsync(helper, managed, HelperScope.HelperActionId.Post));
    }

    // ── 6 — a refusal is audited (audit-by-default) ──────────────────────────

    [Fact]
    public async Task CanActForAsync_RefusalAppendsADenyAuditRow()
    {
        var store = await BootStoreAsync();
        var svc = new UserInfoService(store);

        const string managed = "u-managed-6";
        const string helper = "u-helper-6";

        var grant = await svc.CreateGrantAsync(managed, helper, actorId: managed);

        // A Never id refusal appends one delegation.resolve row (Outcome Deny,
        // Via Delegation) — the refusal's record.
        Assert.False(await svc.CanActForAsync(helper, managed, HelperScope.HelperActionId.Export));

        await using (var session = store.QuerySession())
        {
            var rows = await session.Query<AccessAudit>()
                .Where(a => a.Action == "delegation.resolve")
                .ToListAsync(TestContext.Current.CancellationToken);
            Assert.Single(rows);
            Assert.Equal(helper, rows[0].ActorId);
            Assert.Equal(AccessOutcome.Deny, rows[0].Outcome);
            Assert.Equal(AccessVia.Delegation, rows[0].Via);
            Assert.Equal("delegation_grant", rows[0].TargetKind);
        }
    }

    // ── 7 — a successful resolution appends no audit row ─────────────────────

    [Fact]
    public async Task CanActForAsync_SuccessAppendsNoAuditRow()
    {
        var store = await BootStoreAsync();
        var svc = new UserInfoService(store);

        const string managed = "u-managed-7";
        const string helper = "u-helper-7";

        await svc.CreateGrantAsync(managed, helper, actorId: managed);

        Assert.True(await svc.CanActForAsync(helper, managed, HelperScope.HelperActionId.Post));

        await using (var session = store.QuerySession())
        {
            var rows = await session.Query<AccessAudit>()
                .Where(a => a.Action == "delegation.resolve")
                .ToListAsync(TestContext.Current.CancellationToken);
            Assert.Empty(rows);
        }
    }

    // ── 8 — the named-owner grant query (the "acting as" switch's read) ─────

    [Fact]
    public async Task GetActiveGrantForOwnerAsync_NamedOwnerForm()
    {
        var store = await BootStoreAsync();
        var svc = new UserInfoService(store);

        const string managedA = "u-managed-a";
        const string managedB = "u-managed-b";
        const string helper = "u-helper-8";

        // One helper serves two managed accounts (D9: "one helper may serve
        // several people") — two grants, each owned by a different account.
        var grantA = await svc.CreateGrantAsync(managedA, helper, actorId: managedA);
        var grantB = await svc.CreateGrantAsync(managedB, helper, actorId: managedB);

        // The named-owner form resolves the grant the named account granted.
        var forA = await svc.GetActiveGrantForOwnerAsync(helper, managedA);
        Assert.NotNull(forA);
        Assert.Equal(grantA.Id, forA!.Id);

        var forB = await svc.GetActiveGrantForOwnerAsync(helper, managedB);
        Assert.NotNull(forB);
        Assert.Equal(grantB.Id, forB!.Id);

        // A blank owner is not a switch — the pre-existing always-on form applies.
        Assert.Null(await svc.GetActiveGrantForOwnerAsync(helper, null));
        Assert.Null(await svc.GetActiveGrantForOwnerAsync(helper, string.Empty));

        // An owner that granted nothing resolves null.
        Assert.Null(await svc.GetActiveGrantForOwnerAsync(helper, "u-never-granted"));
    }

    // ── 9 — the two forms coexist (additive: the always-on read is unchanged) ─

    [Fact]
    public async Task BothGrantReadForms_CoexistUnchanged()
    {
        var store = await BootStoreAsync();
        var svc = new UserInfoService(store);

        const string managed = "u-managed-9";
        const string helper = "u-helper-9";

        var grant = await svc.CreateGrantAsync(managed, helper, actorId: managed);

        // The pre-existing always-on form still resolves the helper's own grant.
        var alwaysOn = await svc.GetActiveGrantAsync(helper);
        Assert.NotNull(alwaysOn);
        Assert.Equal(grant.Id, alwaysOn!.Id);

        // And the named-owner form resolves the same grant for the named owner.
        var named = await svc.GetActiveGrantForOwnerAsync(helper, managed);
        Assert.NotNull(named);
        Assert.Equal(grant.Id, named!.Id);

        // Revoking closes both forms on the very next call (invariant C-4).
        await svc.RevokeGrantAsync(grant.Id, managed);
        Assert.Null(await svc.GetActiveGrantAsync(helper));
        Assert.Null(await svc.GetActiveGrantForOwnerAsync(helper, managed));
        Assert.False(await svc.CanActForAsync(helper, managed, HelperScope.HelperActionId.Post));
    }

    // ── 10 — the acting-as switch's audit row (audit-by-default, ADR 0308 D9) ──

    [Fact]
    public async Task RecordActingAsSwitchAsync_AppendsOneAuditRow()
    {
        var store = await BootStoreAsync();
        var svc = new UserInfoService(store);

        const string helper = "u-helper-10";
        const string managed = "u-managed-10";

        // The switch-on row: one AccessAudit row (Action "delegation.switch-on",
        // Via Delegation, Outcome Allow, TargetKind "delegation_grant", TargetId =
        // the managed account). The effective principal is the managed account (the
        // helper acts under that delegation).
        await svc.RecordActingAsSwitchAsync(helper, managed, "delegation.switch-on");

        await using (var session = store.QuerySession())
        {
            var rows = await session.Query<AccessAudit>()
                .Where(a => a.Action == "delegation.switch-on")
                .ToListAsync(TestContext.Current.CancellationToken);
            Assert.Single(rows);
            Assert.Equal(helper, rows[0].ActorId);
            Assert.Equal(managed, rows[0].EffectivePrincipalId);
            Assert.Equal("delegation.switch-on", rows[0].Action);
            Assert.Equal("delegation_grant", rows[0].TargetKind);
            Assert.Equal(managed, rows[0].TargetId);
            Assert.Equal(AccessVia.Delegation, rows[0].Via);
            Assert.Equal(AccessOutcome.Allow, rows[0].Outcome);
        }

        // The switch-clear row: one AccessAudit row (Action "delegation.switch-clear",
        // Via Delegation, Outcome Allow, TargetKind "delegation_grant", TargetId =
        // null — the helper returned to being themself, no managed account to name).
        await svc.RecordActingAsSwitchAsync(helper, null, "delegation.switch-clear");

        await using (var session = store.QuerySession())
        {
            var rows = await session.Query<AccessAudit>()
                .Where(a => a.Action == "delegation.switch-clear")
                .ToListAsync(TestContext.Current.CancellationToken);
            Assert.Single(rows);
            Assert.Equal(helper, rows[0].ActorId);
            Assert.Equal(helper, rows[0].EffectivePrincipalId);   // the helper is themself
            Assert.Equal("delegation.switch-clear", rows[0].Action);
            Assert.Equal("delegation_grant", rows[0].TargetKind);
            Assert.Null(rows[0].TargetId);
            Assert.Equal(AccessVia.Delegation, rows[0].Via);
            Assert.Equal(AccessOutcome.Allow, rows[0].Outcome);
        }
    }

    // ── shared bootstrap: fresh scratch DB + applied schema + document registrations ──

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
        });
        await store.Storage.Database.ApplyAllConfiguredChangesToDatabaseAsync(
            null, null, TestContext.Current.CancellationToken);
        return store;
    }
}