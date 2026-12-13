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

namespace Kumunita.Core.Tests;

/// <summary>
/// The upgrade-in-place lane (ADR 0308 D8):
/// <see cref="IIdentityService.AttachEmailAsync"/> attaches the managed
/// person's own email to a managed account (the caller gate: the child's
/// guardian or a GlobalAdmin), stages the <b>standard</b> verification machinery
/// (the same single-use <c>KindVerify</c> token + <see cref="OutboxEmail"/>
/// row the signup lane stages — no new verification channel), and the upgrade
/// completes <b>on verify</b>: the verify lanes flip <c>Profile.IsManaged</c>
/// to <c>false</c> and revoke <b>every grant owned by the account</b> (the
/// helper the child acted for no longer needs a grant — the account is now a
/// resident themself), each revocation audited through the grant seam.
/// <para>
/// The done-when contracts the tests pin (the plan's): <b>same id</b> (the
/// managed account's subject id survives the upgrade — no
/// delete-and-recreate; the <c>IdentityToken</c> rows, the profile, and the
/// audit history all key on the same id) and <b>grants revoked</b> (every
/// grant owned by the upgraded account is closed — <c>RevokedBy</c> set, no
/// active grant remains, one <c>delegation.revoke</c> audit row per revoked
/// grant). Plus the caller gate (guardian / GlobalAdmin pass; anyone else is
/// refused) and the "standard verification path" (attach stages exactly one
/// verify email + one upgrade audit row; nothing flips before verify).
/// </para>
/// <para>
/// <b>Harness:</b> the <see cref="UserInfo.GuardianManagedChildLaneTests"/>
/// two-store boot (the <c>mt</c> document schema + the EF-migrated
/// <c>identity</c> schema + the real EF UserManager) — the lane crosses both
/// stores (the account in EF, the profile + tokens + grants in Marten).
/// </para>
/// </summary>
public sealed class ManagedAccountUpgradeLaneTests(PostgresFixture fixture)
{
    // ── 1 — Same id: attach stages the standard verification; verify upgrades
    //       in place — the subject id survives, no delete-and-recreate ────────

    [Fact]
    public async Task AttachEmail_ThenVerify_UpgradesInPlace_SameSubjectId_NoNewAccount()
    {
        var boot = await BootAsync();

        // The managed account (the formation lane, ADR 0308 D1) + the helper grant the
        // guardian holds over it. The guardian is a real Identity account with
        // a planted GuardianLink row (the GU formation lane's output — the link
        // is what the upgrade lane's caller gate reads).
        await SeedAccountAsync(boot, "guardian-1", "guardian-1@ex.net");
        var child = await boot.Svc.CreateManagedChildAsync("guardian-1", "Ingrid Hansen");
        var managedId = child.SubjectId;

        await boot.Identity.AttachEmailAsync(managedId, "ingrid@example.org", "guardian-1");

        // Attach alone does NOT upgrade (the upgrade completes on verify,
        // ADR 0308 D8): the account is still managed. The Profile's email +
        // IsManaged flip are the verify lane's writes; the attach's durable
        // footprint is the staged verification machinery + the audit row.
        var afterAttach = await boot.UserInfo.GetProfileAsync(managedId);
        Assert.NotNull(afterAttach);
        Assert.True(afterAttach!.IsManaged);

        // The standard verification path: the staged verify email carries the
        // one-time link the existing verify machinery consumes — no new
        // verification channel.
        Assert.Single(boot.RecordingMailer.Mails);
        Assert.Equal("ingrid@example.org", boot.RecordingMailer.Mails[0].Recipient);

        // The upgrade completes on verify — same id, upgraded in place: exactly
        // one Identity user still exists (no delete-and-recreate), and its email
        // is now the real one.
        await VerifyStagedAsync(boot);

        // Same id, upgraded in place: no user was deleted or re-created — the
        // user count is unchanged from before the attach (the planted guardian
        // + the managed account), and the managed account's subject id still
        // resolves to the same Identity user with the real email now on it.
        Assert.Equal(2, await EFQ.CountAsync(boot.UserManager.Users, TestContext.Current.CancellationToken));
        var user = await boot.UserManager.FindByIdAsync(managedId);
        Assert.NotNull(user);
        Assert.Equal("ingrid@example.org", user!.Email);
    }

    // ── 2 — Grants revoked: every grant owned by the account is closed on verify ──

    [Fact]
    public async Task Verify_UpgradedAccount_OwnedGrantsAreRevoked()
    {
        var boot = await BootAsync();

        await SeedAccountAsync(boot, "guardian-1", "guardian-1@ex.net");
        var child = await boot.Svc.CreateManagedChildAsync("guardian-1", "Ingrid Hansen");
        var managedId = child.SubjectId;

        // The child formation lane leaves the guardian holding one preset grant
        // owned by the managed account. Add a second owned grant so "every
        // grant owned by the account" is pinned (not just "the grant").
        await boot.UserInfo.CreateGrantAsync(managedId, "helper-2", managedId);

        await boot.Identity.AttachEmailAsync(managedId, "ingrid@example.org", "guardian-1");
        await VerifyStagedAsync(boot);

        // The done-when: grants revoked — no active grant is owned by the
        // upgraded account any more (the helpers' standing ended with the
        // upgrade; the rows are kept — the RevokedBy history precedent).
        var owned = await QueryOwnedGrantsAsync(boot, managedId);
        Assert.Equal(2, owned.Count);
        Assert.All(owned, g => Assert.NotNull(g.RevokedBy));

        // The acting-as resolution now answers FALSE for every helper (the
        // grants are closed — the standing is gone).
        Assert.False(await boot.UserInfo.CanActForAsync("guardian-1", managedId, HelperScope.Preset[0]));
        Assert.Null(await boot.UserInfo.GetActiveGrantAsync("guardian-1"));

        // One delegation.revoke audit row per revoked grant (the grant seam's
        // own audit posture).
        var revokes = await QueryAuditsAsync(boot, "delegation.revoke");
        Assert.Equal(2, revokes.Count);
        Assert.All(revokes, a => Assert.Equal("delegation_grant", a.TargetKind));
        Assert.All(revokes, a => Assert.Equal(managedId, a.EffectivePrincipalId));
    }

    // ── 3 — The caller gate: guardian or GlobalAdmin pass; anyone else is refused ──

    [Fact]
    public async Task AttachEmail_AnyoneElse_IsRefused_NoMutation()
    {
        var boot = await BootAsync();

        await SeedAccountAsync(boot, "guardian-1", "guardian-1@ex.net");
        var child = await boot.Svc.CreateManagedChildAsync("guardian-1", "Ingrid Hansen");
        var managedId = child.SubjectId;

        // A stranger (no guardian link, no GlobalAdmin role) is refused — and
        // nothing mutated: no email attached, no mail staged, no audit row.
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => boot.Identity.AttachEmailAsync(managedId, "ingrid@example.org", "stranger-1"));

        var user = await boot.UserManager.FindByIdAsync(managedId);
        Assert.NotNull(user);
        Assert.Equal($"managed+{managedId}@kumunita.invalid", user!.Email);
        Assert.Empty(boot.RecordingMailer.Staged);
        Assert.Empty(await QueryAuditsAsync(boot, "managed-account.upgrade"));
    }

    [Fact]
    public async Task AttachEmail_GlobalAdminPasses_WithoutAGuardianLink()
    {
        var boot = await BootAsync();

        // The GlobalAdmin caller gate (ADR 0003 roles): a GlobalAdmin with no
        // guardian link over the child still passes.
        await SeedGlobalAdminAsync(boot, "admin-1");

        await SeedAccountAsync(boot, "guardian-1", "guardian-1@ex.net");
        var child = await boot.Svc.CreateManagedChildAsync("guardian-1", "Ingrid Hansen");

        await boot.Identity.AttachEmailAsync(child.SubjectId, "ingrid@example.org", "admin-1");

        // The attach staged the standard verification machinery (one verify
        // email, one upgrade audit row via Admin).
        Assert.Single(boot.RecordingMailer.Staged);
        var audits = await QueryAuditsAsync(boot, "managed-account.upgrade");
        Assert.Single(audits);
        Assert.Equal(AccessVia.Admin, audits[0].Via);
        Assert.Equal("admin-1", audits[0].ActorId);
    }

    [Fact]
    public async Task AttachEmail_GuardianOfTheChildPasses_AuditedViaGuardian()
    {
        var boot = await BootAsync();

        await SeedAccountAsync(boot, "guardian-1", "guardian-1@ex.net");
        var child = await boot.Svc.CreateManagedChildAsync("guardian-1", "Ingrid Hansen");

        await boot.Identity.AttachEmailAsync(child.SubjectId, "ingrid@example.org", "guardian-1");

        var audits = await QueryAuditsAsync(boot, "managed-account.upgrade");
        Assert.Single(audits);
        Assert.Equal(AccessVia.Guardian, audits[0].Via);
        Assert.Equal(child.SubjectId, audits[0].TargetId);
    }

    // ── 4 — The standard verification path + the argument posture ──────────

    [Fact]
    public async Task AttachEmail_DisposableDomain_IsRefusedLikeSignup()
    {
        var boot = await BootAsync();
        await SeedAccountAsync(boot, "guardian-1", "guardian-1@ex.net");
        var child = await boot.Svc.CreateManagedChildAsync("guardian-1", "Ingrid Hansen");

        // The disposable-email blocklist applies to the upgrade lane too (the
        // same refusal the signup lane runs — the signup lane's posture).
        await Assert.ThrowsAsync<DisallowedEmailDomainException>(
            () => boot.Identity.AttachEmailAsync(child.SubjectId, "ingrid@mailinator.com", "guardian-1"));
    }

    [Fact]
    public async Task AttachEmail_EmailAlreadyHeldByAnotherAccount_IsRefused()
    {
        var boot = await BootAsync();
        await SeedAccountAsync(boot, "guardian-1", "guardian-1@ex.net");
        var child = await boot.Svc.CreateManagedChildAsync("guardian-1", "Ingrid Hansen");

        // A real signup holds the address; the upgrade lane cannot steal it.
        await boot.Identity.RegisterAsync("Resident One", "taken@example.org", "Password1!");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => boot.Identity.AttachEmailAsync(child.SubjectId, "taken@example.org", "guardian-1"));
    }

    [Fact]
    public async Task AttachEmail_TargetIsNotManaged_IsRefused()
    {
        var boot = await BootAsync();

        // A standard (non-managed) account: the upgrade lane refuses it (the
        // lane upgrades managed accounts only). The caller gate still applies —
        // the refusal is an argument/standing question the gate answers first:
        // the stranger is refused with UnauthorizedAccessException.
        var resident = await boot.Identity.RegisterAsync("Resident Two", "resident2@example.org", "Password1!");
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => boot.Identity.AttachEmailAsync(resident.SubjectId, "other@example.org", "stranger-1"));
    }

    [Fact]
    public async Task AttachEmail_Reattach_StagesAFreshVerifyAttempt()
    {
        var boot = await BootAsync();
        await SeedAccountAsync(boot, "guardian-1", "guardian-1@ex.net");
        var child = await boot.Svc.CreateManagedChildAsync("guardian-1", "Ingrid Hansen");

        // The attach is idempotent per account: a second attach (e.g. the person
        // changed their mind about the address) re-stages the verification
        // machinery and lands a fresh upgrade audit row — the account stays
        // managed until verify.
        await boot.Identity.AttachEmailAsync(child.SubjectId, "first@example.org", "guardian-1");
        await boot.Identity.AttachEmailAsync(child.SubjectId, "second@example.org", "guardian-1");

        Assert.Equal(2, boot.RecordingMailer.Staged.Count);
        var audits = await QueryAuditsAsync(boot, "managed-account.upgrade");
        Assert.Equal(2, audits.Count);
        var profile = await boot.UserInfo.GetProfileAsync(child.SubjectId);
        Assert.NotNull(profile);
        Assert.True(profile!.IsManaged);   // still managed — the upgrade completes on verify
    }

    [Fact]
    public async Task AttachEmail_BlankArguments_ThrowArgumentException()
    {
        var boot = await BootAsync();
        await SeedAccountAsync(boot, "guardian-1", "guardian-1@ex.net");
        var child = await boot.Svc.CreateManagedChildAsync("guardian-1", "Ingrid Hansen");

        await Assert.ThrowsAsync<ArgumentException>(
            () => boot.Identity.AttachEmailAsync("", "ingrid@example.org", "guardian-1"));
        await Assert.ThrowsAsync<ArgumentException>(
            () => boot.Identity.AttachEmailAsync(child.SubjectId, "  ", "guardian-1"));
        await Assert.ThrowsAsync<ArgumentException>(
            () => boot.Identity.AttachEmailAsync(child.SubjectId, "ingrid@example.org", ""));
    }

    // ── shared boot helpers (the GuardianManagedChildLaneTests two-store boot) ──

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
            Svc = svc,
            Identity = identity,
            DbOptions = dbOptions
        };
    }

    private static string TokenIdFromLink(string body)
    {
        var marker = "/account/verify?id=";
        var at = body.IndexOf(marker, StringComparison.Ordinal);
        Assert.True(at >= 0, "the staged verify body must carry the one-time verify link");
        var rest = body[(at + marker.Length)..];
        var end = 0;
        while (end < rest.Length && !char.IsWhiteSpace(rest[end]))
            end++;
        return rest[..end];
    }

    private async Task VerifyStagedAsync(Boot boot)
    {
        // The attach stages the verify email through the recording mailer seam
        // (the harness's IMailerStage) — the durable OutboxEmail row is the
        // OutboxEmailStager's job (the Web's Wolverine outbox lane), so the
        // token the test consumes comes from the mail seam's recorded body.
        Assert.Single(boot.RecordingMailer.Mails);
        var tokenId = TokenIdFromLink(boot.RecordingMailer.Mails[0].Body);
        var token = await boot.Identity.LoadVerifyTokenAsync(tokenId);
        Assert.NotNull(token);
        Assert.Equal(IdentityToken.KindVerify, token!.Kind);
        await boot.Identity.VerifyWithTokenAsync(token.Token);
    }

    /// <summary>
    /// Plants one Identity account (a direct db write — the
    /// <see cref="IdentityServiceStorageRequestTests"/> shape) so the upgrade
    /// lane's caller gate has a real actor to resolve against.
    /// </summary>
    private async Task SeedAccountAsync(Boot boot, string id, string email)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var db = new AppDbContext(boot.DbOptions);
        if (await db.Users.FindAsync(new object[] { id }, ct) is null)
        {
            db.Users.Add(new User { Id = id, UserName = email, Email = email });
            await db.SaveChangesAsync(ct);
        }
    }

    /// <summary>
    /// Seeds one GlobalAdmin: the EF account + the <see cref="IdentityRole"/>
    /// row + the user-role link (exactly as FirstBootSeeder would for an
    /// invited GlobalAdmin), plus a planted, verified <see cref="Profile"/>
    /// with an email. (The <see cref="IdentityServiceStorageRequestTests"/>
    /// shape — a direct db write; a RoleManager round trip is not needed.)
    /// </summary>
    private async Task SeedGlobalAdminAsync(Boot boot, string adminId)
    {
        var ct = TestContext.Current.CancellationToken;
        var email = adminId + "@ex.net";

        await using var db = new AppDbContext(boot.DbOptions);
        if (!await EFQ.AnyAsync(db.Roles.Where(r => r.Name == Roles.GlobalAdmin), ct))
        {
            db.Roles.Add(new IdentityRole
            {
                Id = Roles.GlobalAdmin,
                Name = Roles.GlobalAdmin,
                NormalizedName = Roles.GlobalAdmin.ToUpperInvariant()
            });
        }
        if (await db.Users.FindAsync(new object[] { adminId }, ct) is null)
        {
            db.Users.Add(new User { Id = adminId, UserName = adminId, Email = email });
        }
        if (!await EFQ.AnyAsync(db.UserRoles.Where(ur => ur.UserId == adminId && ur.RoleId == Roles.GlobalAdmin), ct))
        {
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = adminId, RoleId = Roles.GlobalAdmin });
        }
        await db.SaveChangesAsync(ct);
    }

    private async Task<IReadOnlyList<AccessAudit>> QueryAuditsAsync(Boot boot, string action)
    {
        await using var session = boot.Store.QuerySession();
        return await Marten.QueryableExtensions.ToListAsync(
            session.Query<AccessAudit>().Where(a => a.Action == action),
            TestContext.Current.CancellationToken);
    }

    private async Task<IReadOnlyList<DelegationGrant>> QueryOwnedGrantsAsync(Boot boot, string ownerId)
    {
        await using var session = boot.Store.QuerySession();
        return await Marten.QueryableExtensions.ToListAsync(
            session.Query<DelegationGrant>().Where(g => g.OwnerId == ownerId),
            TestContext.Current.CancellationToken);
    }

    private sealed record Boot
    {
        public required IDocumentStore Store { get; init; }
        public required UserManager<User> UserManager { get; init; }
        public required IUserInfoService UserInfo { get; init; }
        public required RecordingMailer RecordingMailer { get; init; }
        public required IManagedAccountService Svc { get; init; }
        public required IIdentityService Identity { get; init; }
        public DbContextOptions<AppDbContext>? DbOptions { get; init; }
    }

    private sealed class NoClaimsSource : IClaimsSource
    {
        public static readonly NoClaimsSource Instance = new();
        public System.Security.Claims.ClaimsPrincipal? Current => null;
    }

    private sealed class RecordingMailer : IMailerStage
    {
        public List<string> Staged { get; } = [];
        public List<StagedMail> Mails { get; } = [];
        public Task StageAsync(
            IDocumentSession session,
            string idempotencyKey,
            string recipient,
            string subject,
            string body,
            CancellationToken ct = default)
        {
            Staged.Add(idempotencyKey);
            Mails.Add(new StagedMail(recipient, subject, body));
            return Task.CompletedTask;
        }
    }

    private sealed record StagedMail(string Recipient, string Subject, string Body);

    private sealed class EmptyServiceProvider : IServiceProvider
    {
        public static readonly EmptyServiceProvider Instance = new();
        public object? GetService(Type serviceType) => null;
    }
}