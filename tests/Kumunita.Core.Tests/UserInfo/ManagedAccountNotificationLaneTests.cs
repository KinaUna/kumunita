using Kumunita.Core.Authorization;
using Kumunita.Core.Identity;
using Kumunita.Core.Notifications;
using Kumunita.Core.UserInfo;
using EFQ = Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions;
using Marten;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace Kumunita.Core.Tests.UserInfo;

/// <summary>
/// The managed-account notification lane (ADR 0308 D2/D3): the three kinds
/// the cluster emits — <c>managed.request</c> (the admin-lane fan-out to the
/// GlobalAdmins), <c>managed.decided</c> (the requester-facing decision nudge)
/// and <c>helper.renewal</c> (the scheduled 30-days-before-<c>To</c> sweep).
/// <para>
/// <b>Harness:</b> the <see cref="ManagedAccountRequestLaneTests"/> two-store
/// boot (the <c>mt</c> document schema + the EF-migrated <c>identity</c> schema
/// + the real EF UserManager) so the admin enumeration read is real; the
/// <see cref="NotificationService"/> is the real M6 writer over the same store
/// (the <see cref="GuardianApprovalLaneTests"/> wiring shape), so the emission
/// lands as a durable <see cref="Notification"/> row the assertions read back.
/// </para>
/// </summary>
public sealed class ManagedAccountNotificationLaneTests(PostgresFixture fixture)
{
    // ── 1 — managed.request: one row per GlobalAdmin ──────────────────────

    [Fact]
    public async Task RequestAsync_FansOutManagedRequestToOneRowPerGlobalAdmin()
    {
        var boot = await BootAsync();
        await SeedGlobalAdminAsync(boot, "admin-1");
        await SeedGlobalAdminAsync(boot, "admin-2");

        var svc = new ManagedAccountService(
            boot.Store, boot.Identity, boot.UserInfo, boot.Guardian, boot.Notifications, NullLogger.Instance);

        await svc.RequestAsync("u-requester-1", "Ingrid Hansen", DateTimeOffset.UtcNow);

        var rows = await NotificationsForAsync(boot.Store, NotificationKinds.ManagedRequest);
        Assert.Equal(2, rows.Count);
        Assert.Equal(
            new[] { "admin-1", "admin-2" },
            rows.Select(r => r.RecipientId).OrderBy(x => x, StringComparer.Ordinal).ToArray());

        // The per-admin idempotency key (the ADR 0077 fan-out shape — the
        // recipient is part of the key; a repeat request does not re-flood).
        Assert.All(rows, r => Assert.StartsWith("notification:managed.request:", r.IdempotencyKey, StringComparison.Ordinal));
        Assert.All(rows, r => Assert.EndsWith($":{r.RecipientId}", r.IdempotencyKey, StringComparison.Ordinal));

        // The link points at the admin queue (the surface that exists).
        Assert.All(rows, r => Assert.Equal("/admin/managed-accounts", r.LinkPath));
    }

    [Fact]
    public async Task RequestAsync_WithoutEmitter_EmitsNothing_StillLandsThePendingRow()
    {
        var boot = await BootAsync();   // no emitter, no admins seeded

        var svc = new ManagedAccountService(boot.Store, boot.Identity, boot.UserInfo, boot.Guardian);

        await svc.RequestAsync("u-requester-1", "Ingrid Hansen", DateTimeOffset.UtcNow);

        // The lane is additive (the ADR 0077 D5 posture): with no emitter wired
        // the request still stands — the pending row is the durable fact.
        var row = await OneRowAsync(boot.Store);
        Assert.NotNull(row);
        Assert.Equal(ManagedAccountRequestStatus.Pending, row!.Status);
        Assert.Empty(await NotificationsForAsync(boot.Store, null));
    }

    // ── 2 — managed.decided: approve + decline notify the requester ───────

    [Fact]
    public async Task ApproveAsync_NotifiesRequester_Once_WithManagedDecidedKind()
    {
        var boot = await BootAsync();

        var svc = new ManagedAccountService(
            boot.Store, boot.Identity, boot.UserInfo, boot.Guardian, boot.Notifications, NullLogger.Instance);

        await svc.RequestAsync("u-requester-1", "Ingrid Hansen", DateTimeOffset.UtcNow);
        var row = await OneRowAsync(boot.Store);
        Assert.NotNull(row);

        await svc.ApproveAsync(row!.Id, "u-admin-1");

        var rows = await NotificationsForAsync(boot.Store, NotificationKinds.ManagedDecided);
        Assert.Single(rows);
        Assert.Equal("u-requester-1", rows[0].RecipientId);
        Assert.Equal($"notification:{NotificationKinds.ManagedDecided}:{row.Id}", rows[0].IdempotencyKey);
        Assert.Equal("/managed-accounts/request", rows[0].LinkPath);
    }

    [Fact]
    public async Task DeclineAsync_NotifiesRequester_Once_WithManagedDecidedKind()
    {
        var boot = await BootAsync();

        var svc = new ManagedAccountService(
            boot.Store, boot.Identity, boot.UserInfo, boot.Guardian, boot.Notifications, NullLogger.Instance);

        await svc.RequestAsync("u-requester-1", "Ingrid Hansen", DateTimeOffset.UtcNow);
        var row = await OneRowAsync(boot.Store);
        Assert.NotNull(row);

        await svc.DeclineAsync(row!.Id, "u-admin-1");

        var rows = await NotificationsForAsync(boot.Store, NotificationKinds.ManagedDecided);
        Assert.Single(rows);
        Assert.Equal("u-requester-1", rows[0].RecipientId);
        Assert.Equal($"notification:{NotificationKinds.ManagedDecided}:{row.Id}", rows[0].IdempotencyKey);
    }

    // ── 3 — helper.renewal: the scheduled sweep's window ──────────────────

    [Fact]
    public async Task HelperRenewalService_EmitsHelperRenewal_ToHelperAndAdmins_ForInWindowGrants()
    {
        var boot = await BootAsync();
        await SeedGlobalAdminAsync(boot, "admin-1");

        // One grant whose To is 10 days out (in the window) + one 60 days out
        // (out of the window) + one revoked (never notifies).
        await SeedGrantWithToAsync(boot, "owner-in", "helper-in", daysOut: 10);
        await SeedGrantWithToAsync(boot, "owner-out", "helper-out", daysOut: 60);
        await SeedGrantWithToAsync(boot, "owner-revoked", "helper-revoked", daysOut: 5);
        await RevokeLatestGrantAsync(boot, "helper-revoked");

        var now = DateTimeOffset.UtcNow;
        await HelperRenewalService.RunAsync(
            boot.Store, boot.Identity, boot.Notifications, NullLogger.Instance, now);

        var rows = await NotificationsForAsync(boot.Store, NotificationKinds.HelperRenewal);

        // One row per (in-window grant × recipient): the helper + the admin.
        Assert.Equal(2, rows.Count);
        Assert.Contains(rows, r => r.RecipientId == "helper-in");
        Assert.Contains(rows, r => r.RecipientId == "admin-1");

        // The out-of-window grant and the revoked grant never notify.
        Assert.DoesNotContain(rows, r => r.RecipientId == "helper-out");
        Assert.DoesNotContain(rows, r => r.IdempotencyKey.Contains("owner-revoked", StringComparison.Ordinal));

        Assert.All(rows, r => Assert.Equal("/admin/managed-accounts", r.LinkPath));
    }

    [Fact]
    public async Task HelperRenewalService_WithoutEmitter_IsANoOp_NeverThrows()
    {
        var boot = await BootAsync();
        await SeedGrantWithToAsync(boot, "owner-in", "helper-in", daysOut: 10);

        // The null-emitter posture (a test harness that wires no emitter):
        // the sweep is a no-op, never throws (the ADR 0077 D5 posture).
        await HelperRenewalService.RunAsync(
            boot.Store, boot.Identity, notifications: null, NullLogger.Instance, DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task HelperRenewalService_SecondRun_DedupesAgainstTheStoredKey()
    {
        var boot = await BootAsync();
        await SeedGlobalAdminAsync(boot, "admin-1");
        await SeedGrantWithToAsync(boot, "owner-in", "helper-in", daysOut: 10);

        var now = DateTimeOffset.UtcNow;
        await HelperRenewalService.RunAsync(boot.Store, boot.Identity, boot.Notifications, NullLogger.Instance, now);
        await HelperRenewalService.RunAsync(boot.Store, boot.Identity, boot.Notifications, NullLogger.Instance, now);

        // The per-recipient idempotency key dedupes the second run (the
        // emit-side dedup shape — a re-run within the same window is a no-op).
        var rows = await NotificationsForAsync(boot.Store, NotificationKinds.HelperRenewal);
        Assert.Equal(2, rows.Count);
    }

    // ── shared boot helpers (the ManagedAccountRequestLaneTests boot) ─────

    private static async Task<ManagedAccountRequest?> OneRowAsync(IDocumentStore store)
    {
        await using var session = store.QuerySession();
        var rows = await Marten.QueryableExtensions.ToListAsync(
            session.Query<ManagedAccountRequest>(), TestContext.Current.CancellationToken);
        return rows.Count == 1 ? rows[0] : null;
    }

    private static async Task<List<Notification>> NotificationsForAsync(IDocumentStore store, string? kind)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var session = store.QuerySession();
        var q = session.Query<Notification>().Where(n => kind == null || n.Kind == kind);
        var rows = await Marten.QueryableExtensions.ToListAsync(q, ct);
        return [.. rows];
    }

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

        // The `mt` side: a verified profile (the emit input).
        await using var session = boot.Store.OpenSession(new Marten.Services.SessionOptions());
        session.Store(new Profile
        {
            SubjectId = adminId,
            DisplayName = adminId,
            Verified = true,
            Email = email
        });
        await session.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Seeds one <see cref="DelegationGrant"/> whose <c>To</c> is
    /// <paramref name="daysOut"/> days from now (the renewal-window input).
    /// </summary>
    private static async Task SeedGrantWithToAsync(Boot boot, string ownerId, string delegateId, int daysOut)
    {
        await using var session = boot.Store.OpenSession(new Marten.Services.SessionOptions());
        session.Store(new DelegationGrant
        {
            Id = Guid.NewGuid().ToString("N"),
            OwnerId = ownerId,
            DelegateId = delegateId,
            Scope = [.. HelperScope.Preset],
            From = DateTimeOffset.UtcNow,
            To = DateTimeOffset.UtcNow.AddDays(daysOut)
        });
        await session.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static async Task RevokeLatestGrantAsync(Boot boot, string delegateId)
    {
        await using var session = boot.Store.OpenSession(new Marten.Services.SessionOptions());
        var grant = await Marten.QueryableExtensions.FirstOrDefaultAsync(
            session.Query<DelegationGrant>()
                .Where(g => g.DelegateId == delegateId && g.RevokedBy == null),
            TestContext.Current.CancellationToken);
        if (grant is null) return;
        grant.RevokedBy = "u-admin-1";
        session.Store(grant);
        await session.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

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
            NotificationDocTypes.Configure(opts);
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

        // The real M6 writer over the same store (the GuardianApprovalLaneTests
        // wiring shape): translation falls back to the key itself, the mailer is
        // a no-op — the inbox row is the assertion target.
        var translator = Substitute.For<Kumunita.Core.Localization.ITranslationProvider>();
        translator.GetAsync(Arg.Any<string>(), Arg.Any<string?>())
            .Returns(ci => Task.FromResult((string)ci[0]));
        var mailer = Substitute.For<IMailerStage>();
        mailer.StageAsync(
                Arg.Any<IDocumentSession>(), Arg.Any<string>(), Arg.Any<string>(),
                Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var notifications = new NotificationService(store, userInfo, translator, mailer, null, null);

        var identity = new IdentityService(
            userManager,
            store,
            userInfo,
            NoClaimsSource.Instance,
            NoMail.Instance,
            Options.Create(new VerificationOptions()),
            NullLogger<IdentityService>.Instance,
            null,                 // ITranslationProvider
            notifications);

        return new Boot
        {
            Store = store,
            Identity = identity,
            UserManager = userManager,
            UserInfo = userInfo,
            Guardian = new GuardianService(store),
            Notifications = notifications,
            DbOptions = dbOptions
        };
    }

    private sealed record Boot
    {
        public required IDocumentStore Store { get; init; }
        public required IdentityService Identity { get; init; }
        public required UserManager<User> UserManager { get; init; }
        public required IUserInfoService UserInfo { get; init; }
        public required IGuardianService Guardian { get; init; }
        public required INotificationEmitter Notifications { get; init; }
        public required DbContextOptions<AppDbContext> DbOptions { get; init; }
    }

    private sealed class NoClaimsSource : IClaimsSource
    {
        public static readonly NoClaimsSource Instance = new();
        public System.Security.Claims.ClaimsPrincipal? Current => null;
    }

    private sealed class NoMail : IMailerStage
    {
        public static readonly NoMail Instance = new();
        public Task StageAsync(
            IDocumentSession session, string idempotencyKey, string recipient, string subject, string body,
            CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class EmptyServiceProvider : IServiceProvider
    {
        public static readonly EmptyServiceProvider Instance = new();
        public object? GetService(Type serviceType) => null;
    }
}