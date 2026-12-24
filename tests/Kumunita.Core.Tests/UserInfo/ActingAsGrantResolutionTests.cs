using Kumunita.Core;
using Kumunita.Core.Authorization;
using Kumunita.Core.Identity;
using Kumunita.Core.Posts;
using Kumunita.Core.UserInfo;
using Marten;
using Marten.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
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
            var rows = await Marten.QueryableExtensions.ToListAsync(
                session.Query<AccessAudit>()
                    .Where(a => a.Action == "delegation.resolve"),
                TestContext.Current.CancellationToken);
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
            var rows = await Marten.QueryableExtensions.ToListAsync(
                session.Query<AccessAudit>()
                    .Where(a => a.Action == "delegation.resolve"),
                TestContext.Current.CancellationToken);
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
            var rows = await Marten.QueryableExtensions.ToListAsync(
                session.Query<AccessAudit>()
                    .Where(a => a.Action == "delegation.switch-on"),
                TestContext.Current.CancellationToken);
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
            var rows = await Marten.QueryableExtensions.ToListAsync(
                session.Query<AccessAudit>()
                    .Where(a => a.Action == "delegation.switch-clear"),
                TestContext.Current.CancellationToken);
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

    // ── the plural grant read (the account-menu "Act as …" list) ───────────────

    [Fact]
    public async Task GetActiveGrantsAsync_ReturnsEveryLiveGrantForTheHelper()
    {
        var store = await BootStoreAsync();
        var svc = new UserInfoService(store);

        const string managedA = "u-managed-actas-a";
        const string managedB = "u-managed-actas-b";
        const string helper = "u-helper-actas-1";

        // One helper serves two managed accounts (ADR 0308 D9: "one helper may
        // serve several managed accounts") — the plural read returns BOTH, not
        // first-grant-only (the account-menu "Act as …" list's contract).
        await svc.CreateGrantAsync(managedA, helper, actorId: managedA);
        await svc.CreateGrantAsync(managedB, helper, actorId: managedB);

        var grants = await svc.GetActiveGrantsAsync(helper);
        Assert.Equal(2, grants.Count);
        Assert.Equal(
            new[] { managedA, managedB },
            grants.Select(g => g.OwnerId).OrderBy(o => o));

        // Each returned grant is live (the invariant-C-2 window predicate held
        // at read time — the list never carries a revoked / expired / gone row).
        foreach (var g in grants)
            Assert.True(g.IsActiveAt(helper, DateTimeOffset.UtcNow));
    }

    [Fact]
    public async Task GetActiveGrantsAsync_ExcludesRevokedAndExpiredGrants()
    {
        var store = await BootStoreAsync();
        var svc = new UserInfoService(store);

        const string liveOwner = "u-managed-actas-live";
        const string revokedOwner = "u-managed-actas-revoked";
        const string helper = "u-helper-actas-2";

        // A live grant + a revoked grant for the same helper.
        await svc.CreateGrantAsync(liveOwner, helper, actorId: liveOwner);
        var revokedGrant = await svc.CreateGrantAsync(revokedOwner, helper, actorId: revokedOwner);
        await svc.RevokeGrantAsync(revokedGrant.Id, revokedOwner);

        // An expired grant (To in the past) seeded directly — the window
        // predicate (invariant C-2) refuses it.
        var expired = new DelegationGrant
        {
            Id = "grant-expired-actas",
            OwnerId = "u-managed-actas-expired",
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

        var grants = await svc.GetActiveGrantsAsync(helper);

        // Only the live grant survives (the revoked + expired are filtered out —
        // the "Act as …" list never offers a switch the controller would 404).
        Assert.Single(grants);
        Assert.Equal(liveOwner, grants[0].OwnerId);
    }

    [Fact]
    public async Task GetActiveGrantsAsync_EmptyWhenNoGrant()
    {
        var store = await BootStoreAsync();
        var svc = new UserInfoService(store);

        // A helper who granted no account to anyone: the plural read is empty
        // (they act as themselves — the account-menu "Act as …" section is
        // absent, the nav's navActAsOwners stays empty).
        var grants = await svc.GetActiveGrantsAsync("u-helper-actas-none");
        Assert.Empty(grants);
    }

    [Fact]
    public async Task GetActiveGrantsAsync_CoexistsWithTheSingularReads()
    {
        var store = await BootStoreAsync();
        var svc = new UserInfoService(store);

        const string managedA = "u-managed-actas-c-a";
        const string managedB = "u-managed-actas-c-b";
        const string helper = "u-helper-actas-3";

        var grantA = await svc.CreateGrantAsync(managedA, helper, actorId: managedA);
        await svc.CreateGrantAsync(managedB, helper, actorId: managedB);

        // The plural read carries both…
        var all = await svc.GetActiveGrantsAsync(helper);
        Assert.Equal(2, all.Count);

        // …the singular first-grant read still resolves a grant (unchanged —
        // additive, the two read forms coexist).
        var first = await svc.GetActiveGrantAsync(helper);
        Assert.NotNull(first);

        // …the named-owner read still resolves the specific owner's grant.
        var forA = await svc.GetActiveGrantForOwnerAsync(helper, managedA);
        Assert.NotNull(forA);
        Assert.Equal(grantA.Id, forA!.Id);

        // Revoking closes all three reads on the very next call (invariant C-4).
        await svc.RevokeGrantAsync(grantA.Id, managedA);
        var after = await svc.GetActiveGrantsAsync(helper);
        Assert.Equal(1, after.Count);
        Assert.Equal(managedB, after[0].OwnerId);
        Assert.Null(await svc.GetActiveGrantForOwnerAsync(helper, managedA));
    }

    // ── 11 — the guardian-keeps-their-own-standing integration test: a guardian keeps their own standing ──
    //
    // The plan's first seam-crossing test (IMPROVE-SOCIETY fix round, ADR 0308 D9):
    // a guardian adds a no-email child (the managed account, a grant exists for
    // it), then the guardian reads a post in their OWN restricted group and their
    // own draft — both must be allowed. On the unfixed code the always-on fallback
    // in ResolveActiveGrantAsync hands the guardian the CHILD's grant standing
    // (GetActiveGrantAsync returns the guardian's own grant, whose OwnerId is the
    // managed child) — the guardian's reads then resolve under the child's
    // principal instead of the guardian's own, which breaks the owner branch.

    [Fact]
    public async Task NoActingAsMarker_GuardianKeepsTheirOwnStanding()
    {
        var boot = await BootIdentityAsync();
        const string guardian = "u-guardian-standing";

        // 1. The guardian adds a no-email child: the managed account is created
        //    and the guardian holds a preset grant for it (ADR 0308 D3).
        var child = await boot.Svc.CreateManagedChildAsync(guardian, "Ingrid Hansen");
        var grant = await boot.UserInfo.GetActiveGrantAsync(guardian);
        Assert.NotNull(grant);
        Assert.Equal(child.SubjectId, grant!.OwnerId);

        // 2. The guardian owns a restricted group with a published post and a
        //    draft post (both authored by the guardian).
        var userInfo = boot.UserInfo;
        var group = await userInfo.CreateGroupAsync(guardian, "Guardian family", null);
        await Plant(boot.Store, new Post
        {
            Id = "standing-live-post",
            ComponentId = string.Empty,
            GroupId = group.Id,
            AuthorId = guardian,
            Body = "guardian's published post",
            Audience = new Audience(),
            Created = DateTimeOffset.UtcNow
        });
        await Plant(boot.Store, new Post
        {
            Id = "standing-draft-post",
            ComponentId = string.Empty,
            GroupId = group.Id,
            AuthorId = guardian,
            Body = "guardian's draft",
            Audience = new Audience(),
            IsDraft = true,
            Created = DateTimeOffset.UtcNow
        });

        // 3. The guardian reads WITHOUT an acting-as marker (no switch — the
        //    thin-token default): their own standing applies. The group feed and
        //    the draft detail must both be allowed.
        var authz = new AuthorizationService(boot.Store, userInfo);
        var posts = new PostService(userInfo, authz, boot.Store, actingAs: new Kumunita.Core.Authorization.NoActingAsContext(), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!));

        var feed = await posts.ListGroupFeedAsync(group.Id, guardian, page: 1);
        Assert.Contains(feed.Visible, p => p.Id == "standing-live-post");

        var draftDetail = await posts.GetGroupPostAsync(group.Id, "standing-draft-post", guardian);
        Assert.NotNull(draftDetail.Post);
        Assert.Equal(guardian, draftDetail.Post!.AuthorId);

        // 4. The audit evidence: the guardian's own read decisions record the
        //    guardian as the effective principal — never the managed child.
        await using (var session = boot.Store.QuerySession())
        {
            var rows = await Marten.QueryableExtensions.ToListAsync(
                session.Query<AccessAudit>()
                    .Where(a => a.ActorId == guardian && a.TargetKind == "grouppost"),
                TestContext.Current.CancellationToken);
            Assert.NotEmpty(rows);
            Assert.All(rows, r => Assert.NotEqual(child.SubjectId, r.EffectivePrincipalId));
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

    /// <summary>The guardian-standing integration boot: the Marten <c>mt</c> schema + the EF
    /// <c>identity</c> schema (the <c>GuardianManagedChildLaneTests</c> two-store
    /// shape) so <see cref="IManagedAccountService.CreateManagedChildAsync"/> can
    /// mint the managed account and the grant.</summary>
    private async Task<IdentityBoot> BootIdentityAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        var conn = await fixture.NewDatabaseAsync(ct);

        var store = DocumentStore.For(opts =>
        {
            opts.Connection(conn);
            opts.DatabaseSchemaName = "mt";
            opts.Storage.Add<KumunitaFeature>();
            opts.Storage.Add<AuthorizationFeature>();
            CoreDocTypes.Configure(opts);
            PostDocTypes.Configure(opts);
        });
        await store.Storage.Database.ApplyAllConfiguredChangesToDatabaseAsync(null, null, ct);

        var dbOptions = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(conn).Options;
        await using (var db = new AppDbContext(dbOptions))
        {
            await db.Database.MigrateAsync(ct);
        }

        var userStore = new UserStore<User, IdentityRole, AppDbContext, string,
            IdentityUserClaim<string>, IdentityUserRole<string>,
            IdentityUserLogin<string>, IdentityUserToken<string>,
            IdentityRoleClaim<string>>(new AppDbContext(dbOptions));

        var userManager = new UserManager<User>(
            userStore,
            Options.Create(new IdentityOptions { User = { RequireUniqueEmail = true } }),
            new PasswordHasher<User>(),
            new[] { new UserValidator<User>() },
            new[] { new PasswordValidator<User>() },
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            EmptyServiceProvider.Instance,
            NullLogger<UserManager<User>>.Instance);

        var userInfo = new UserInfoService(store);
        var recordingMailer = new RecordingMailer();

        var identity = new IdentityService(
            userManager,
            store,
            userInfo,
            NoClaimsSource.Instance,
            recordingMailer,
            Options.Create(new VerificationOptions()),
            NullLogger<IdentityService>.Instance,
            null,                 // ITranslationProvider
            null);                // INotificationEmitter

        var managed = new ManagedAccountService(store, identity, userInfo, new GuardianService(store));

        return new IdentityBoot { Store = store, UserInfo = userInfo, Svc = managed };
    }

    private sealed record IdentityBoot
    {
        public required IDocumentStore Store { get; init; }
        public required IUserInfoService UserInfo { get; init; }
        public required IManagedAccountService Svc { get; init; }
    }

    private sealed class NoClaimsSource : IClaimsSource
    {
        public static readonly NoClaimsSource Instance = new();
        public System.Security.Claims.ClaimsPrincipal? Current => null;
    }

    private sealed class RecordingMailer : IMailerStage
    {
        public List<string> Staged { get; } = [];
        public Task StageAsync(
            IDocumentSession session,
            string idempotencyKey,
            string recipient,
            string subject,
            string body,
            CancellationToken ct = default)
        {
            Staged.Add(idempotencyKey);
            return Task.CompletedTask;
        }
    }

    private sealed class EmptyServiceProvider : IServiceProvider
    {
        public static readonly EmptyServiceProvider Instance = new();
        public object? GetService(Type serviceType) => null;
    }

    private static async Task Plant(IDocumentStore store, object document)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var w = store.OpenSession(new Marten.Services.SessionOptions());
        w.Store(document);
        await w.SaveChangesAsync(ct);
    }
}