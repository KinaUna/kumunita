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
/// The managed-account request lane (ADR 0308 D2):
/// <see cref="IManagedAccountService.RequestAsync"/> /
/// <see cref="IManagedAccountService.ApproveAsync"/> /
/// <see cref="IManagedAccountService.DeclineAsync"/>.
/// <para>
/// The done-when contracts: <b>approve creates account + grant</b> (the managed
/// account via the Identity seam, the helper grant via the grant seam, the row
/// flipped to Approved), <b>decline creates nothing</b> (no account, no grant,
/// only the state write + one audit row). Plus the state machine: a resolved
/// row is an invalid transition; a re-request resets the row to Pending.
/// </para>
/// <para>
/// <b>Harness:</b> the <c>ManagedAccountTests</c> two-store boot (the <c>mt</c>
/// document schema + the EF-migrated <c>identity</c> schema + the real EF
/// UserManager) for the approve lane (which crosses both stores), and the
/// <c>ManagedAccountGrantSeamTests</c> Marten-only boot for the request/decline
/// and state-machine tests (no account is ever created there).
/// </para>
/// </summary>
public sealed class ManagedAccountRequestLaneTests(PostgresFixture fixture)
{
    // ── 1 — RequestAsync: a Pending row + one audit row; nothing else ─────

    [Fact]
    public async Task RequestAsync_LandsPendingRowAndOneAuditRow_NoAccountNoGrantNoMail()
    {
        var boot = await BootAsync();
        var svc = new ManagedAccountService(boot.Store, boot.Identity, boot.UserInfo, boot.Guardian);
        var consentAttested = DateTimeOffset.UtcNow.AddMinutes(-5);

        await svc.RequestAsync("u-requester-1", "Ingrid Hansen", consentAttested);

        // The request row (strong consistency — the very next read sees it).
        var row = await OneRowAsync(boot.Store);
        Assert.NotNull(row);
        Assert.Equal("u-requester-1", row!.RequesterId);
        Assert.Equal("Ingrid Hansen", row.DisplayName);
        Assert.Equal(consentAttested, row.ConsentAttested);
        Assert.Equal(ManagedAccountRequestStatus.Pending, row.Status);
        Assert.Null(row.ResolvedAt);
        Assert.Null(row.ResolvedBy);

        // One audit row, same commit (invariant C-3).
        await using (var session = boot.Store.QuerySession())
        {
            var audits = await Marten.QueryableExtensions.ToListAsync(
                session.Query<AccessAudit>()
                    .Where(a => a.Action == "managed-account.request"),
                TestContext.Current.CancellationToken);
            Assert.Single(audits);
            Assert.Equal("u-requester-1", audits[0].ActorId);
            Assert.Equal(AccessOutcome.Allow, audits[0].Outcome);
        }

        // The request stages nothing outward: no Identity user for the managed
        // person, no grant, no mail (the "never mailed" contract, ADR 0308 D1).
        Assert.Equal(0, await EFQ.CountAsync(
            boot.UserManager.Users, TestContext.Current.CancellationToken));
        Assert.Null(await boot.UserInfo.GetActiveGrantAsync("u-requester-1"));
        Assert.Empty(boot.RecordingMailer.Staged);
    }

    // ── 2 — ApproveAsync creates the account AND the grant ────────────────

    [Fact]
    public async Task ApproveAsync_CreatesManagedAccountAndGrant_FlipsRowToApproved()
    {
        var boot = await BootAsync();
        var svc = new ManagedAccountService(boot.Store, boot.Identity, boot.UserInfo, boot.Guardian);

        await svc.RequestAsync("u-requester-1", "Ingrid Hansen", DateTimeOffset.UtcNow);
        var row = await OneRowAsync(boot.Store);
        Assert.NotNull(row);

        await svc.ApproveAsync(row!.Id, "u-admin-1");

        // 1. The managed account exists (the Identity seam, ADR 0308 D1):
        //    no password, Profile.IsManaged = true, never mailed.
        var user = await EFQ.SingleOrDefaultAsync(
            boot.UserManager.Users, TestContext.Current.CancellationToken);
        Assert.NotNull(user);
        Assert.True(string.IsNullOrEmpty(user!.PasswordHash), "a managed account holds no credential");
        var profile = await boot.UserInfo.GetProfileAsync(user.Id);
        Assert.NotNull(profile);
        Assert.True(profile!.IsManaged);
        Assert.Equal("Ingrid Hansen", profile.DisplayName);

        // 2. The grant exists (the grant seam, ADR 0308 D3): owner = the
        //    managed account, delegate = the requester, scope = the preset.
        var grant = await boot.UserInfo.GetActiveGrantAsync("u-requester-1");
        Assert.NotNull(grant);
        Assert.Equal(user!.Id, grant!.OwnerId);
        Assert.Equal("u-requester-1", grant.DelegateId);
        Assert.Equal(HelperScope.Preset, grant.Scope);

        // 3. The row is Approved (resolved stamps set); the audit rows ride the
        //    account + grant seams and the approve state write. The approve
        //    lane stamps the created account's id on the row (the link the
        //    managed-account erasure deletes by, ADR 0308 D2 / FD7 — the row
        //    is removed when the managed account is erased, not the requester).
        var approved = await OneRowAsync(boot.Store);
        Assert.NotNull(approved);
        Assert.Equal(ManagedAccountRequestStatus.Approved, approved!.Status);
        Assert.NotNull(approved.ResolvedAt);
        Assert.Equal("u-admin-1", approved.ResolvedBy);
        Assert.Equal(user!.Id, approved.ManagedAccountId);

        // No mail staged anywhere in the approve lane (the "never mailed"
        // contract — the managed account stages no OutboxEmail).
        await using (var session = boot.Store.QuerySession())
        {
            var staged = await Marten.QueryableExtensions.CountAsync(
                session.Query<OutboxEmail>(), TestContext.Current.CancellationToken);
            Assert.Equal(0, staged);
        }
    }

    // ── 3 — ApproveAsync's scope argument narrows the granted scope ───────

    [Fact]
    public async Task ApproveAsync_ScopeArgument_NarrowsTheGrantedScope()
    {
        var boot = await BootAsync();
        var svc = new ManagedAccountService(boot.Store, boot.Identity, boot.UserInfo, boot.Guardian);

        await svc.RequestAsync("u-requester-1", "Ingrid Hansen", DateTimeOffset.UtcNow);
        var row = await OneRowAsync(boot.Store);
        Assert.NotNull(row);

        // The approver's lever removes only (narrowable-only, ADR 0308 D3):
        // the granted scope is the preset minus the narrowed ids.
        await svc.ApproveAsync(row!.Id, "u-admin-1",
            scope: [HelperScope.HelperActionId.Reply, HelperScope.HelperActionId.React]);

        var grant = await boot.UserInfo.GetActiveGrantAsync("u-requester-1");
        Assert.NotNull(grant);
        Assert.DoesNotContain(HelperScope.HelperActionId.Reply, grant!.Scope);
        Assert.DoesNotContain(HelperScope.HelperActionId.React, grant.Scope);
        // Everything else the preset holds survives.
        foreach (var action in HelperScope.Preset)
        {
            if (action != HelperScope.HelperActionId.Reply && action != HelperScope.HelperActionId.React)
                Assert.Contains(action, grant.Scope);
        }
    }

    // ── 4 — DeclineAsync creates nothing ──────────────────────────────────

    [Fact]
    public async Task DeclineAsync_FlipsRowToDeclined_CreatesNoAccountNoGrant()
    {
        var boot = await BootAsync();
        var svc = new ManagedAccountService(boot.Store, boot.Identity, boot.UserInfo, boot.Guardian);

        await svc.RequestAsync("u-requester-1", "Ingrid Hansen", DateTimeOffset.UtcNow);
        var row = await OneRowAsync(boot.Store);
        Assert.NotNull(row);

        await svc.DeclineAsync(row!.Id, "u-admin-1");

        // The row is Declined with the resolve stamps.
        var declined = await OneRowAsync(boot.Store);
        Assert.NotNull(declined);
        Assert.Equal(ManagedAccountRequestStatus.Declined, declined!.Status);
        Assert.NotNull(declined.ResolvedAt);
        Assert.Equal("u-admin-1", declined.ResolvedBy);

        // The done-when: decline creates NOTHING — no account, no grant, no mail.
        Assert.Equal(0, await EFQ.CountAsync(
            boot.UserManager.Users, TestContext.Current.CancellationToken));
        Assert.Null(await boot.UserInfo.GetActiveGrantAsync("u-requester-1"));
        Assert.Empty(boot.RecordingMailer.Staged);
    }

    // ── 5 — A resolved row is an invalid transition ───────────────────────

    [Fact]
    public async Task ApproveAsync_OnAlreadyResolvedRequest_Throws_AndSecondResolveIsRefused()
    {
        var boot = await BootAsync();
        var svc = new ManagedAccountService(boot.Store, boot.Identity, boot.UserInfo, boot.Guardian);

        await svc.RequestAsync("u-requester-1", "Ingrid Hansen", DateTimeOffset.UtcNow);
        var row = await OneRowAsync(boot.Store);
        Assert.NotNull(row);

        await svc.ApproveAsync(row!.Id, "u-admin-1");

        // A second approve is refused (already Approved)...
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => svc.ApproveAsync(row.Id, "u-admin-2"));
        // ...and so is a decline of the approved row.
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => svc.DeclineAsync(row.Id, "u-admin-2"));
        // The row stayed Approved — the refused transitions changed nothing.
        var still = await OneRowAsync(boot.Store);
        Assert.NotNull(still);
        Assert.Equal(ManagedAccountRequestStatus.Approved, still!.Status);
        Assert.Equal("u-admin-1", still.ResolvedBy);
    }

    [Fact]
    public async Task DeclineAsync_OnAlreadyResolvedRequest_Throws_AndMissingRowThrows()
    {
        var boot = await BootAsync();
        var svc = new ManagedAccountService(boot.Store, boot.Identity, boot.UserInfo, boot.Guardian);

        await svc.RequestAsync("u-requester-1", "Ingrid Hansen", DateTimeOffset.UtcNow);
        var row = await OneRowAsync(boot.Store);
        Assert.NotNull(row);

        await svc.DeclineAsync(row!.Id, "u-admin-1");
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => svc.DeclineAsync(row.Id, "u-admin-2"));

        // A missing row is refused, too (the missing-id shape the grant seams
        // pin).
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => svc.DeclineAsync("does-not-exist", "u-admin-1"));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => svc.ApproveAsync("does-not-exist", "u-admin-1"));
    }

    // ── 6 — A re-request resets the row to Pending ────────────────────────

    [Fact]
    public async Task RequestAsync_AfterResolution_ResetsTheRowToPending()
    {
        var boot = await BootAsync();
        var svc = new ManagedAccountService(boot.Store, boot.Identity, boot.UserInfo, boot.Guardian);

        await svc.RequestAsync("u-requester-1", "Ingrid Hansen", DateTimeOffset.UtcNow);
        var row = await OneRowAsync(boot.Store);
        Assert.NotNull(row);

        await svc.DeclineAsync(row!.Id, "u-admin-1");

        // The re-request reuses the row (the unique business key stays one row
        // per requesting resident) and resets both resolve stamps.
        await svc.RequestAsync("u-requester-1", "Ingrid H.", DateTimeOffset.UtcNow);

        var rows = await AllRowsAsync(boot.Store);
        Assert.Single(rows);   // reused — no second row minted
        Assert.Equal(ManagedAccountRequestStatus.Pending, rows[0].Status);
        Assert.Null(rows[0].ResolvedAt);
        Assert.Null(rows[0].ResolvedBy);
        Assert.Equal("Ingrid H.", rows[0].DisplayName);
    }

    // ── shared boot helpers ───────────────────────────────────────────────

    private static async Task<ManagedAccountRequest?> OneRowAsync(IDocumentStore store)
    {
        await using var session = store.QuerySession();
        var rows = await Marten.QueryableExtensions.ToListAsync(
            session.Query<ManagedAccountRequest>(), TestContext.Current.CancellationToken);
        return rows.Count == 1 ? rows[0] : null;
    }

    private static async Task<List<ManagedAccountRequest>> AllRowsAsync(IDocumentStore store)
    {
        await using var session = store.QuerySession();
        var rows = await Marten.QueryableExtensions.ToListAsync(
            session.Query<ManagedAccountRequest>(), TestContext.Current.CancellationToken);
        return [.. rows];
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
        // The identity schema — the only EF Core in the tree (ADR 0004), the
        // ManagedAccountTests boot shape (the approve lane crosses both stores).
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

        // The guardian seam (the child-shape managed-account lane takes it — the
        // request-lane tests never call CreateManagedChildAsync, but the
        // composition requires a live seam, the same shape as the DI wiring).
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

        return new Boot
        {
            Store = store,
            Identity = identity,
            UserManager = userManager,
            UserInfo = userInfo,
            Guardian = guardian,
            RecordingMailer = recordingMailer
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