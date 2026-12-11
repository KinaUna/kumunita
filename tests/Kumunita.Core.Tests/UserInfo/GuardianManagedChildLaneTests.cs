using Kumunita.Core;
using Kumunita.Core.Authorization;
using Kumunita.Core.Identity;
using Kumunita.Core.UserInfo;
using EFQ = Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions;
using Marten;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Kumunita.Core.Tests.UserInfo;

/// <summary>
/// The guardian "add a child without email" lane (ADR 0308 D2 — "for a
/// <b>child</b>, the guardian lane applies unchanged — no approval needed"):
/// <see cref="IManagedAccountService.CreateManagedChildAsync"/> creates a
/// <b>managed account</b> for a child with no email of their own and makes the
/// guardian its <b>helper</b>.
/// <para>
/// The done-when contracts the tests pin: <b>child created with no email</b>
/// (the managed account exists — no password, <c>Profile.IsManaged</c>, the
/// synthetic <c>managed+{id}@kumunita.invalid</c> address is never mailed and
/// the account cannot sign in) and <b>guardian can act for it</b> (the
/// guardian holds a preset-scoped <see cref="DelegationGrant"/> owned by the
/// managed account — the acting-as resolution answers true for every preset
/// action and false for a Never id). Plus the guardian link (the existing GU
/// formation seam) and the "never mailed" contract (no <see cref="OutboxEmail"/>
/// row, no staged mail).
/// </para>
/// <para>
/// <b>Harness:</b> the <see cref="ManagedAccountRequestLaneTests"/> two-store
/// boot (the <c>mt</c> document schema + the EF-migrated <c>identity</c>
/// schema + the real EF UserManager) — the lane crosses both stores (the
/// account in EF, the grant + link in Marten).
/// </para>
/// </summary>
public sealed class GuardianManagedChildLaneTests(PostgresFixture fixture)
{
    // ── 1 — The child is created with no email: managed, password-less, never mailed ─

    [Fact]
    public async Task CreateManagedChild_CreatesManagedAccountWithNoEmail_NoMailStaged()
    {
        var boot = await BootAsync();
        const string guardian = "u-guardian-1";

        var principal = await boot.Svc.CreateManagedChildAsync(guardian, "Ingrid Hansen");

        // The child's subject id is the principal the seam returns (the
        // derivative rows key on it).
        Assert.False(string.IsNullOrWhiteSpace(principal.SubjectId));
        Assert.False(principal.IsVerifiedResident);

        // The Identity user exists with the synthetic managed+{id}@kumunita.invalid
        // address (the RequireUniqueEmail satisfaction) and NO password — the
        // account cannot sign in (the ADR 0308 D1 shape).
        var user = await boot.UserManager.FindByIdAsync(principal.SubjectId);
        Assert.NotNull(user);
        Assert.Equal($"managed+{principal.SubjectId}@kumunita.invalid", user!.Email);
        Assert.True(string.IsNullOrEmpty(user.PasswordHash), "a managed account holds no credential");
        Assert.False(await boot.UserManager.CheckPasswordAsync(user, "AnyCandidate1!"));

        // The Profile is flagged IsManaged (the ADR 0308 D1 mark).
        var profile = await boot.UserInfo.GetProfileAsync(principal.SubjectId);
        Assert.NotNull(profile);
        Assert.True(profile!.IsManaged);
        Assert.Equal("Ingrid Hansen", profile.DisplayName);

        // The "never mailed" contract: the mailer was never invoked and no
        // OutboxEmail row exists (the managed lane stages nothing outward).
        Assert.Empty(boot.RecordingMailer.Staged);
        await using (var session = boot.Store.QuerySession())
        {
            var staged = await Marten.QueryableExtensions.CountAsync(
                session.Query<OutboxEmail>(), TestContext.Current.CancellationToken);
            Assert.Equal(0, staged);
        }

        // Exactly one Identity user was created (the child) — the guardian's own
        // account is not minted here (the guardian already exists).
        Assert.Equal(1, await EFQ.CountAsync(
            boot.UserManager.Users, TestContext.Current.CancellationToken));
    }

    // ── 2 — The guardian is the helper: preset-scoped grant, can act for the child ─

    [Fact]
    public async Task CreateManagedChild_GuardianHoldsPresetScopedGrant_CanActForTheChild()
    {
        var boot = await BootAsync();
        const string guardian = "u-guardian-2";

        var principal = await boot.Svc.CreateManagedChildAsync(guardian, "Ingrid Hansen");

        // The helper grant exists (ADR 0308 D3): owner = the managed account,
        // delegate = the guardian, scope = the fixed preset.
        var grant = await boot.UserInfo.GetActiveGrantAsync(guardian);
        Assert.NotNull(grant);
        Assert.Equal(principal.SubjectId, grant!.OwnerId);
        Assert.Equal(guardian, grant.DelegateId);
        Assert.Equal(HelperScope.Preset, grant.Scope);

        // The done-when: the guardian CAN act for the child — the acting-as
        // resolution answers true for every preset action and false for a Never
        // id (the narrowable-only rule: a Never id never enters the preset).
        foreach (var action in HelperScope.Preset)
        {
            Assert.True(
                await boot.UserInfo.CanActForAsync(guardian, principal.SubjectId, action),
                $"the guardian's preset grant must resolve '{action}'");
        }
        foreach (var action in HelperScope.Never)
        {
            Assert.False(
                await boot.UserInfo.CanActForAsync(guardian, principal.SubjectId, action),
                $"a Never action ('{action}') can never resolve through the helper grant");
        }

        // The named-owner grant query (the acting-as switch's read) resolves the
        // same grant for the named owner.
        var named = await boot.UserInfo.GetActiveGrantForOwnerAsync(guardian, principal.SubjectId);
        Assert.NotNull(named);
        Assert.Equal(grant.Id, named!.Id);
    }

    // ── 3 — The guardian link exists (the existing GU formation seam) ────────

    [Fact]
    public async Task CreateManagedChild_CreatesTheGuardianLink_ActiveRow()
    {
        var boot = await BootAsync();
        const string guardian = "u-guardian-3";

        var principal = await boot.Svc.CreateManagedChildAsync(guardian, "Ingrid Hansen");

        // The (guardian, child) active link exists (the GU formation seam,
        // ADR 0028 G·4 — controls OVER the child, the opposite direction of
        // delegation). The standing gates query Active exclusively.
        await using (var session = boot.Store.QuerySession())
        {
            var links = await Marten.QueryableExtensions.ToListAsync(
                session.Query<GuardianLink>()
                    .Where(l => l.GuardianId == guardian && l.ChildId == principal.SubjectId),
                TestContext.Current.CancellationToken);
            Assert.Single(links);
            Assert.Equal(GuardianLinkStatus.Active, links[0].Status);
        }

        // The formation audit row (guardian.create, via: Guardian) rode the link
        // seam in the same posture as the GU formation lane.
        await using (var session = boot.Store.QuerySession())
        {
            var audits = await Marten.QueryableExtensions.ToListAsync(
                session.Query<AccessAudit>()
                    .Where(a => a.Action == "guardian.create"
                                && a.TargetKind == "guardian-link"),
                TestContext.Current.CancellationToken);
            Assert.Single(audits);
            Assert.Equal(guardian, audits[0].ActorId);
            Assert.Equal(AccessVia.Guardian, audits[0].Via);
        }
    }

    // ── 4 — The creation audit row (managed-account.create) records the guardian ─

    [Fact]
    public async Task CreateManagedChild_WritesOneManagedAccountCreateAuditRow()
    {
        var boot = await BootAsync();
        const string guardian = "u-guardian-4";

        var principal = await boot.Svc.CreateManagedChildAsync(guardian, "Ingrid Hansen");

        // The managed-account.create row (via: Admin — the creation lane's
        // authority) records the guardian as the creator (the Identity seam's
        // audit posture, ADR 0308 D1).
        await using (var session = boot.Store.QuerySession())
        {
            var audits = await Marten.QueryableExtensions.ToListAsync(
                session.Query<AccessAudit>()
                    .Where(a => a.Action == "managed-account.create"),
                TestContext.Current.CancellationToken);
            Assert.Single(audits);
            Assert.Equal(guardian, audits[0].ActorId);
            Assert.Equal(principal.SubjectId, audits[0].TargetId);
        }
    }

    // ── 5 — Blank arguments are refused (the ArgumentException posture) ───────

    [Theory]
    [InlineData("", "Ingrid Hansen")]
    [InlineData("   ", "Ingrid Hansen")]
    [InlineData("u-guardian-5", "")]
    [InlineData("u-guardian-5", "   ")]
    public async Task CreateManagedChild_BlankArguments_ThrowsArgumentException(string guardian, string displayName)
    {
        var boot = await BootAsync();
        await Assert.ThrowsAsync<ArgumentException>(
            () => boot.Svc.CreateManagedChildAsync(guardian, displayName));

        // Nothing landed (the refusal is pre-write — no account, no grant).
        Assert.Equal(0, await EFQ.CountAsync(
            boot.UserManager.Users, TestContext.Current.CancellationToken));
    }

    // ── shared boot helpers (the ManagedAccountRequestLaneTests two-store boot) ─

    private async Task<Boot> BootAsync()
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
        });
        await store.Storage.Database.ApplyAllConfiguredChangesToDatabaseAsync(null, null, ct);

        // The identity schema — the only EF Core in the tree (ADR 0004), the
        // ManagedAccountTests boot shape (the lane crosses both stores).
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

        var svc = new ManagedAccountService(store, identity, userInfo, new GuardianService(store));

        return new Boot
        {
            Store = store,
            UserManager = userManager,
            UserInfo = userInfo,
            RecordingMailer = recordingMailer,
            Svc = svc
        };
    }

    private sealed record Boot
    {
        public required IDocumentStore Store { get; init; }
        public required UserManager<User> UserManager { get; init; }
        public required IUserInfoService UserInfo { get; init; }
        public required RecordingMailer RecordingMailer { get; init; }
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
}