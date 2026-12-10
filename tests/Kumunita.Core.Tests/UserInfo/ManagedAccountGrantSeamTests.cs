using Kumunita.Core;
using Kumunita.Core.Authorization;
using Kumunita.Core.UserInfo;
using Marten;
using Marten.Services;
using Xunit;

namespace Kumunita.Core.Tests.UserInfo;

/// <summary>
/// The managed-account grant write seams (ADR 0308 D3):
/// <see cref="IUserInfoService.CreateGrantAsync"/>,
/// <see cref="IUserInfoService.NarrowGrantAsync"/>,
/// <see cref="IUserInfoService.RenewGrantAsync"/>,
/// <see cref="IUserInfoService.RevokeGrantAsync"/>.
/// <para>
/// Each test hands itself a fresh scratch Postgres DB
/// (<see cref="PostgresFixture.NewDatabaseAsync"/>) so no test clobbers another's
/// catalog; the Marten store is bootstrapped with the M0 <see cref="KumunitaFeature"/>,
/// the M1 hand-rolled <see cref="AuthorizationFeature"/>, and the M1 domain-document
/// registrations (<see cref="CoreDocTypes.Configure"/>), then applied against the
/// fresh DB via <c>ApplyAllConfiguredChangesToDatabaseAsync</c> — the same template
/// the <c>UserInfoServiceTests</c> grant/revoke tests use.
/// </para>
/// </summary>
public class ManagedAccountGrantSeamTests(PostgresFixture fixture)
{
    // ── 1 — CreateGrantAsync seeds the preset scope, To = +12 months ─────

    [Fact]
    public async Task CreateGrantAsync_SeedsPresetScope_ToIsTwelveMonthsOut()
    {
        var store = await BootStoreAsync();
        var svc = new UserInfoService(store);

        const string owner = "u-managed-owner";
        const string helper = "u-helper-1";
        var before = DateTimeOffset.UtcNow;

        var grant = await svc.CreateGrantAsync(owner, helper, actorId: owner);

        // Shape survives the round-trip (id is freshly minted by the service).
        Assert.Equal(owner, grant.OwnerId);
        Assert.Equal(helper, grant.DelegateId);

        // The scope is seeded from the fixed HelperScope.Preset (ADR 0308 D3):
        // the closed helper vocabulary, no free strings.
        Assert.Equal(HelperScope.Preset, grant.Scope);

        // To defaults to From + 12 months (the ADR 0308 D3 renewable window).
        Assert.NotNull(grant.To);
        Assert.Equal(grant.From.AddMonths(12), grant.To!.Value);
        Assert.InRange(grant.From, before.AddSeconds(-5), DateTimeOffset.UtcNow.AddSeconds(5));

        // Strong consistency (invariant C-4) — the very next read sees it live as
        // the helper's active grant (invariant C-2's within-window predicate).
        var active = await svc.GetActiveGrantAsync(helper);
        Assert.NotNull(active);
        Assert.Equal(grant.Id, active!.Id);

        // The audit row (always-on, invariant C-3) is in the same commit as the
        // grant: one row, targeting the new grant, actor = the actor id passed.
        await using (var session = store.QuerySession())
        {
            var audit = await session.Query<AccessAudit>()
                .Where(a => a.Action == "delegation.grant" && a.TargetId == grant.Id)
                .FirstOrDefaultAsync(TestContext.Current.CancellationToken);
            Assert.NotNull(audit);
            Assert.Equal(owner, audit!.ActorId);
            Assert.Equal(grant.Id, audit.TargetId);
            Assert.Equal(AccessOutcome.Allow, audit.Outcome);
        }
    }

    // ── 2 — CreateGrantAsync rejects a scope the vocabulary cannot express ─

    [Fact]
    public async Task CreateGrantAsync_RejectsScopeOutsideHelperVocabulary()
    {
        var store = await BootStoreAsync();
        var svc = new UserInfoService(store);

        // A caller-supplied scope entry outside the closed helper vocabulary
        // (e.g. an AccessAction id like "moderate") must be rejected — the
        // vocabulary is closed; no free strings at the seam (ADR 0308 D3).
        var ex = await Assert.ThrowsAsync<ArgumentException>(
            () => svc.CreateGrantAsync("u-o", "u-d", "u-o", scope: ["moderate"]));
        Assert.Contains("moderate", ex.Message, StringComparison.Ordinal);

        // The rejection happened before any row was stored: no grant, no audit.
        await using (var session = store.QuerySession())
        {
            var grants = await session.Query<DelegationGrant>().ToListAsync(TestContext.Current.CancellationToken);
            Assert.Empty(grants);
        }
    }

    // ── 3 — CreateGrantAsync honours an explicit caller-supplied from ──────

    [Fact]
    public async Task CreateGrantAsync_UsesExplicitFrom_ForToDefault()
    {
        var store = await BootStoreAsync();
        var svc = new UserInfoService(store);

        var from = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
        var grant = await svc.CreateGrantAsync("u-o", "u-d", "u-o", from: from);

        Assert.Equal(from, grant.From);
        Assert.Equal(from.AddMonths(12), grant.To!.Value);
    }

    // ── 4 — NarrowGrantAsync removes only; the scope stays a preset subset ─

    [Fact]
    public async Task NarrowGrantAsync_RemovesOnly_StaysSubsetOfPreset()
    {
        var store = await BootStoreAsync();
        var svc = new UserInfoService(store);

        const string owner = "u-managed-narrow";
        const string helper = "u-helper-narrow";
        var grant = await svc.CreateGrantAsync(owner, helper, actorId: owner);
        Assert.Equal(HelperScope.Preset.Count, grant.Scope.Count);

        // Narrowing removes the named ids — the result is a subset of the preset.
        await svc.NarrowGrantAsync(grant.Id, owner, [HelperScope.HelperActionId.Post, HelperScope.HelperActionId.React]);

        await using (var session = store.QuerySession())
        {
            var stored = await session.LoadAsync<DelegationGrant>(grant.Id, TestContext.Current.CancellationToken);
            Assert.NotNull(stored);
            Assert.DoesNotContain(HelperScope.HelperActionId.Post, stored!.Scope);
            Assert.DoesNotContain(HelperScope.HelperActionId.React, stored.Scope);
            // Every remaining id is still a preset id (removes only — never widens).
            Assert.All(stored.Scope, id => Assert.Contains(id, HelperScope.Preset));
        }

        // A Never id cannot enter through Narrow (the ADR 0308 D3 pin, re-pinned
        // at the service seam): narrowing with a Never id is a no-op for the preset.
        await svc.NarrowGrantAsync(grant.Id, owner, [HelperScope.HelperActionId.AccountManagement]);

        await using (var session = store.QuerySession())
        {
            var stored = await session.LoadAsync<DelegationGrant>(grant.Id, TestContext.Current.CancellationToken);
            Assert.NotNull(stored);
            Assert.DoesNotContain(HelperScope.HelperActionId.AccountManagement, stored!.Scope);
            Assert.All(stored.Scope, id => Assert.Contains(id, HelperScope.Preset));
        }
    }

    // ── 5 — NarrowGrantAsync appends one audit row per narrowing ───────────

    [Fact]
    public async Task NarrowGrantAsync_AppendsOneAuditRowPerNarrowing()
    {
        var store = await BootStoreAsync();
        var svc = new UserInfoService(store);

        var grant = await svc.CreateGrantAsync("u-o", "u-d", "u-o");

        await svc.NarrowGrantAsync(grant.Id, "u-admin-narrow", [HelperScope.HelperActionId.Message]);
        await svc.NarrowGrantAsync(grant.Id, "u-admin-narrow", [HelperScope.HelperActionId.Export]);

        await using (var session = store.QuerySession())
        {
            var audits = await session.Query<AccessAudit>()
                .Where(a => a.Action == "delegation.narrow" && a.TargetId == grant.Id)
                .ToListAsync(TestContext.Current.CancellationToken);
            Assert.Equal(2, audits.Count);
            Assert.All(audits, a =>
            {
                Assert.Equal("u-admin-narrow", a.ActorId);
                Assert.Equal(AccessOutcome.Allow, a.Outcome);
            });
        }
    }

    // ── 6 — NarrowGrantAsync throws on a missing grant ─────────────────────

    [Fact]
    public async Task NarrowGrantAsync_ThrowsOnMissingGrant()
    {
        var store = await BootStoreAsync();
        var svc = new UserInfoService(store);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => svc.NarrowGrantAsync("does-not-exist", "u-admin", [HelperScope.HelperActionId.Post]));
    }

    // ── 7 — RenewGrantAsync pushes To out by 12 months from the current To ─

    [Fact]
    public async Task RenewGrantAsync_PushesToTwelveMonthsFromCurrentTo()
    {
        var store = await BootStoreAsync();
        var svc = new UserInfoService(store);

        var grant = await svc.CreateGrantAsync("u-o", "u-d", "u-o");
        var originalTo = grant.To!.Value;

        await svc.RenewGrantAsync(grant.Id, "u-admin-renew");

        await using (var session = store.QuerySession())
        {
            var stored = await session.LoadAsync<DelegationGrant>(grant.Id, TestContext.Current.CancellationToken);
            Assert.NotNull(stored);
            // Renewal pushes To out by another 12 months from the *current* To.
            Assert.Equal(originalTo.AddMonths(12), stored!.To!.Value);
        }
    }

    // ── 8 — RenewGrantAsync from a null To renews from now ─────────────────

    [Fact]
    public async Task RenewGrantAsync_NullTo_RenewsFromNow()
    {
        var store = await BootStoreAsync();
        var svc = new UserInfoService(store);

        // Seed an open-ended grant directly (To = null) — the renewal lane must
        // handle it by pushing To out 12 months from *now*.
        var openEnded = new DelegationGrant
        {
            Id = "grant-open-ended",
            OwnerId = "u-o",
            DelegateId = "u-d",
            Scope = [.. HelperScope.Preset],
            From = DateTimeOffset.UtcNow.AddHours(-1),
            To = null
        };
        await using (var session = store.OpenSession(new SessionOptions()))
        {
            session.Store(openEnded);
            await session.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var before = DateTimeOffset.UtcNow;
        await svc.RenewGrantAsync(openEnded.Id, "u-admin-renew");

        await using (var session = store.QuerySession())
        {
            var stored = await session.LoadAsync<DelegationGrant>(openEnded.Id, TestContext.Current.CancellationToken);
            Assert.NotNull(stored);
            Assert.NotNull(stored!.To);
            // Renewed from now: To is now + 12 months (within test tolerance).
            Assert.InRange(stored.To!.Value, before.AddMonths(12).AddSeconds(-5), DateTimeOffset.UtcNow.AddMonths(12).AddSeconds(5));
        }
    }

    // ── 9 — RenewGrantAsync appends one audit row ──────────────────────────

    [Fact]
    public async Task RenewGrantAsync_AppendsAuditRow()
    {
        var store = await BootStoreAsync();
        var svc = new UserInfoService(store);

        var grant = await svc.CreateGrantAsync("u-o", "u-d", "u-o");
        await svc.RenewGrantAsync(grant.Id, "u-admin-renew");

        await using (var session = store.QuerySession())
        {
            var audits = await session.Query<AccessAudit>()
                .Where(a => a.Action == "delegation.renew" && a.TargetId == grant.Id)
                .ToListAsync(TestContext.Current.CancellationToken);
            Assert.Single(audits);
            Assert.Equal("u-admin-renew", audits[0].ActorId);
            Assert.Equal(AccessOutcome.Allow, audits[0].Outcome);
        }
    }

    // ── 10 — RenewGrantAsync throws on a missing grant ─────────────────────

    [Fact]
    public async Task RenewGrantAsync_ThrowsOnMissingGrant()
    {
        var store = await BootStoreAsync();
        var svc = new UserInfoService(store);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => svc.RenewGrantAsync("does-not-exist", "u-admin"));
    }

    // ── 11 — RevokeGrantAsync keeps the row (history), closes it ───────────

    [Fact]
    public async Task RevokeGrantAsync_KeepsRowAndWritesAuditRow()
    {
        var store = await BootStoreAsync();
        var svc = new UserInfoService(store);

        const string owner = "u-managed-revoke";
        const string helper = "u-helper-revoke";
        var grant = await svc.CreateGrantAsync(owner, helper, actorId: owner);

        // Sanity: the grant is active before the revoke (invariant C-2).
        Assert.NotNull(await svc.GetActiveGrantAsync(helper));

        await svc.RevokeGrantAsync(grant.Id, owner);

        // Strong consistency (invariant C-4) — the loss is live on the very next
        // call: the helper no longer has an active grant.
        Assert.Null(await svc.GetActiveGrantAsync(helper));

        // The row is kept (history — the RevokedBy precedent, ADR 0308 D3) and
        // closed; the audit row is in the same commit (invariant C-3).
        await using (var session = store.QuerySession())
        {
            var stored = await session.LoadAsync<DelegationGrant>(grant.Id, TestContext.Current.CancellationToken);
            Assert.NotNull(stored);
            Assert.Equal(owner, stored!.RevokedBy);

            var audits = await session.Query<AccessAudit>()
                .Where(a => a.Action == "delegation.revoke" && a.TargetId == grant.Id)
                .ToListAsync(TestContext.Current.CancellationToken);
            Assert.Single(audits);
            Assert.Equal(owner, audits[0].ActorId);
            Assert.Equal(AccessOutcome.Allow, audits[0].Outcome);
        }
    }

    // ── 12 — RevokeGrantAsync is idempotent: a second revoke is a no-op ────

    [Fact]
    public async Task RevokeGrantAsync_SecondRevoke_IsNoOp()
    {
        var store = await BootStoreAsync();
        var svc = new UserInfoService(store);

        var grant = await svc.CreateGrantAsync("u-o", "u-d", "u-o");

        await svc.RevokeGrantAsync(grant.Id, "u-admin-1");
        await svc.RevokeGrantAsync(grant.Id, "u-admin-2"); // second revoke — no-op

        await using (var session = store.QuerySession())
        {
            var stored = await session.LoadAsync<DelegationGrant>(grant.Id, TestContext.Current.CancellationToken);
            Assert.NotNull(stored);
            // The first revoker is recorded; the second call did not overwrite.
            Assert.Equal("u-admin-1", stored!.RevokedBy);

            // Exactly one audit row — the no-op appended none.
            var audits = await session.Query<AccessAudit>()
                .Where(a => a.Action == "delegation.revoke" && a.TargetId == grant.Id)
                .ToListAsync(TestContext.Current.CancellationToken);
            Assert.Single(audits);
        }
    }

    // ── 13 — RevokeGrantAsync throws on a missing grant ────────────────────

    [Fact]
    public async Task RevokeGrantAsync_ThrowsOnMissingGrant()
    {
        var store = await BootStoreAsync();
        var svc = new UserInfoService(store);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => svc.RevokeGrantAsync("does-not-exist", "u-admin"));
    }

    // ── 14 — The pre-existing grant/revoke pair keeps working unchanged ─────

    [Fact]
    public async Task PreExistingGrantRevoke_PairsStillWork_BesideTheNewSeams()
    {
        var store = await BootStoreAsync();
        var svc = new UserInfoService(store);

        const string owner = "u-legacy-owner";
        const string delegatee = "u-legacy-delegate";
        var now = DateTimeOffset.UtcNow;

        // The pre-existing GrantDelegationAsync / RevokeDelegationAsync keep
        // working unchanged (additive only — their meaning does not change).
        var legacy = await svc.GrantDelegationAsync(owner, delegatee, [AccessAction.Moderate.Id], now.AddHours(-1), now.AddHours(1));
        Assert.NotNull(await svc.GetActiveGrantAsync(delegatee));

        await svc.RevokeDelegationAsync(legacy.Id, owner);
        Assert.Null(await svc.GetActiveGrantAsync(delegatee));

        // And the new managed-account seams coexist on the same surface.
        var managed = await svc.CreateGrantAsync("u-owner-managed", "u-delegate-managed", "u-owner-managed");
        Assert.NotNull(await svc.GetActiveGrantAsync("u-delegate-managed"));
        Assert.Equal(HelperScope.Preset, managed.Scope);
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