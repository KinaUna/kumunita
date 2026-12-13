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
/// The <c>/admin/managed-accounts</c> queue's Core reads (IMPROVE-SOCIETY
/// I39 — ADR 0308 D2/D3): <see cref="IManagedAccountService
/// .GetPendingRequestsAsync"/> (the pending set, oldest first — resolved rows
/// are history, not queue) and <see cref="IManagedAccountService
/// .ListHelperGrantsAsync"/> (the live, unexpired, unrevoked grants, expiry
/// ascending, the owner's display name resolved).
/// <para>
/// <b>Harness:</b> the <see cref="ManagedAccountRequestLaneTests"/> two-store
/// boot (the <c>mt</c> document schema + the EF-migrated <c>identity</c>
/// schema + the real EF UserManager) — the queue's reads cross the profile read
/// (a <c>Profile</c> document the approve lane's managed account carries).
/// </para>
/// </summary>
public sealed class ManagedAccountAdminQueueTests(PostgresFixture fixture)
{
    // ── 1 — GetPendingRequestsAsync: the pending set, oldest first ───────

    [Fact]
    public async Task GetPendingRequestsAsync_Returns_Only_Pending_Rows_Oldest_First()
    {
        var boot = await BootAsync();
        var svc = new ManagedAccountService(boot.Store, boot.Identity, boot.UserInfo, boot.Guardian);

        // Two pending rows (two requesting residents — the unique business key
        // is RequesterId) + one resolved row (approved).
        await svc.RequestAsync("u-requester-early", "Early Person", DateTimeOffset.UtcNow.AddMinutes(-10));
        await svc.RequestAsync("u-requester-late", "Late Person", DateTimeOffset.UtcNow);
        await svc.RequestAsync("u-requester-resolved", "Resolved Person", DateTimeOffset.UtcNow.AddMinutes(-5));
        var resolvedRow = await OneRowAsync(boot.Store, "u-requester-resolved");
        Assert.NotNull(resolvedRow);
        await svc.ApproveAsync(resolvedRow!.Id, "u-admin-1");

        var pending = await svc.GetPendingRequestsAsync("u-admin-1");

        // The resolved row is history, not queue — only the two pending rows.
        Assert.Equal(2, pending.Count);
        Assert.Equal("u-requester-early", pending[0].RequesterId);
        Assert.Equal("u-requester-late", pending[1].RequesterId);
        Assert.All(pending, r => Assert.Equal(ManagedAccountRequestStatus.Pending, r.Status));
    }

    [Fact]
    public async Task GetPendingRequestsAsync_Blank_AdminId_Throws()
    {
        var boot = await BootAsync();
        var svc = new ManagedAccountService(boot.Store, boot.Identity, boot.UserInfo, boot.Guardian);

        await Assert.ThrowsAsync<ArgumentException>(() => svc.GetPendingRequestsAsync("  "));
    }

    // ── 2 — ListHelperGrantsAsync: the live grants, expiry ascending ─────

    [Fact]
    public async Task ListHelperGrantsAsync_Lists_Live_Grants_Expiry_Ascending_With_Owner_Display_Name()
    {
        var boot = await BootAsync();
        var svc = new ManagedAccountService(boot.Store, boot.Identity, boot.UserInfo, boot.Guardian);

        // Two managed accounts with live grants at different renewal dates + one
        // revoked grant (history — not the queue).
        await SeedManagedAccountWithGrantAsync(boot, "owner-soon", "Soon Person", days: 30);
        await SeedManagedAccountWithGrantAsync(boot, "owner-later", "Later Person", days: 300);
        await SeedManagedAccountWithGrantAsync(boot, "owner-revoked", "Revoked Person", days: 60);
        await RevokeGrantAsync(boot, "u-requester-owner-revoked");

        var summaries = await svc.ListHelperGrantsAsync("u-admin-1");

        // The revoked grant is gone; the two live ones are expiry ascending.
        // The owner ids are the managed accounts' minted subject ids (not the
        // caller-supplied labels) — the ordering + display names are the pins.
        Assert.Equal(2, summaries.Count);
        Assert.Equal("Soon Person", summaries[0].OwnerDisplayName);
        Assert.Equal("Later Person", summaries[1].OwnerDisplayName);
        Assert.True(summaries[0].To <= summaries[1].To);
        Assert.All(summaries, s => Assert.Equal(HelperScope.Preset.Count, s.ScopeCount));
        Assert.All(summaries, s => Assert.False(string.IsNullOrWhiteSpace(s.OwnerId)));
    }

    [Fact]
    public async Task ListHelperGrantsAsync_Blank_AdminId_Throws()
    {
        var boot = await BootAsync();
        var svc = new ManagedAccountService(boot.Store, boot.Identity, boot.UserInfo, boot.Guardian);

        await Assert.ThrowsAsync<ArgumentException>(() => svc.ListHelperGrantsAsync("  "));
    }

    // ── shared boot helpers (the ManagedAccountRequestLaneTests boot) ─────

    private static async Task<ManagedAccountRequest?> OneRowAsync(IDocumentStore store, string requesterId)
    {
        await using var session = store.QuerySession();
        var rows = await Marten.QueryableExtensions.ToListAsync(
            session.Query<ManagedAccountRequest>().Where(r => r.RequesterId == requesterId),
            TestContext.Current.CancellationToken);
        return rows.Count == 1 ? rows[0] : null;
    }

    /// <summary>
    /// Seeds one managed account (through the request → approve lane) and its
    /// helper grant, then pushes the grant's <c>To</c> out by
    /// <paramref name="days"/> so the renewal-date ordering is deterministic.
    /// </summary>
    private static async Task SeedManagedAccountWithGrantAsync(
        Boot boot, string ownerSubjectId, string displayName, int days)
    {
        // The managed account + the request row (the request lane).
        await boot.Svc.RequestAsync("u-requester-" + ownerSubjectId, displayName, DateTimeOffset.UtcNow);
        var row = await OneRowAsync(boot.Store, "u-requester-" + ownerSubjectId);
        Assert.NotNull(row);
        await boot.Svc.ApproveAsync(row!.Id, "u-admin-1");

        // The created managed account carries a minted subject id (not the
        // caller-supplied ownerSubjectId); resolve it through the grant seam
        // (owner = the managed account) and push To.
        var grant = await boot.UserInfo.GetActiveGrantAsync("u-requester-" + ownerSubjectId);
        Assert.NotNull(grant);
        await PushGrantToAsync(boot, grant.Id, DateTimeOffset.UtcNow.AddDays(days));
    }

    private static async Task PushGrantToAsync(Boot boot, string grantId, DateTimeOffset to)
    {
        await using var session = boot.Store.LightweightSession();
        var grant = await session.LoadAsync<DelegationGrant>(grantId, TestContext.Current.CancellationToken);
        Assert.NotNull(grant);
        grant!.To = to;
        session.Store(grant);
        await session.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static async Task RevokeGrantAsync(Boot boot, string delegateId)
    {
        var grant = await boot.UserInfo.GetActiveGrantAsync(delegateId);
        if (grant is null) return;
        await boot.UserInfo.RevokeGrantAsync(grant.Id, "u-admin-1");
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
        var guardian = new GuardianService(store);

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

        var svc = new ManagedAccountService(store, identity, userInfo, guardian);
        return new Boot
        {
            Store = store,
            Identity = identity,
            UserManager = userManager,
            UserInfo = userInfo,
            Guardian = guardian,
            RecordingMailer = recordingMailer,
            Svc = svc
        };
    }

    private sealed record Boot
    {
        public required IDocumentStore Store { get; init; }
        public required IdentityService Identity { get; init; }
        public required UserManager<User> UserManager { get; init; }
        public required IUserInfoService UserInfo { get; init; }
        public required IGuardianService Guardian { get; init; }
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