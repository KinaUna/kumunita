using Kumunita.Core;
using Kumunita.Core.Authorization;
using Kumunita.Core.Identity;
using Kumunita.Core.Media;
using Kumunita.Core.Portability;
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
/// The data-rights request seam (ADR 0308 FD7 part 1):
/// <see cref="IManagedAccountService.RequestDataActionAsync"/> /
/// <see cref="IManagedAccountService.CompleteDataActionAsync"/>.
/// <para>
/// The done-when contracts: a <b>helper or guardian asks</b> (a
/// <see cref="ManagedDataRequest"/> row lands Pending + one audit row) and a
/// <b>GlobalAdmin acts</b> (Export returns the managed account's archive;
/// Delete removes the account) — D3 stays intact: the helper never exports
/// or deletes, and a non-helper / non-guardian cannot even ask. Both steps
/// are audited; a resolved request cannot be completed again.
/// </para>
/// <para>
/// <b>Harness:</b> the <see cref="ManagedAccountRequestLaneTests"/> two-store
/// boot (the <c>mt</c> document schema + the EF-migrated <c>identity</c>
/// schema + the real EF UserManager), plus the real
/// <see cref="UserPortabilityService"/> export seam (the media store is a
/// substitute — the managed account holds no media, so the media leg is
/// never reached).
/// </para>
/// </summary>
public sealed class ManagedDataRequestLaneTests(PostgresFixture fixture)
{
    // ── 1 — Helper requests Export; admin completes; stream + decided + audit ──

    [Fact]
    public async Task RequestDataAction_Export_HelperRequests_AdminCompletes_ReturnsStreamAndDecidesRow()
    {
        var boot = await BootAsync();
        var adminId = await SeedGlobalAdminAsync(boot);
        var managedId = await SeedManagedAccountWithHelperAsync(boot, helperId: "u-helper-1");

        var requestId = await boot.Svc.RequestDataActionAsync("u-helper-1", managedId, ManagedDataRequestKind.Export);

        // The request row lands Pending, un-decided, with one audit row (C-3).
        var pending = await OneRowAsync(boot.Store);
        Assert.NotNull(pending);
        Assert.Equal(requestId, pending!.Id);
        Assert.Equal(ManagedDataRequestKind.Export, pending.Kind);
        Assert.Equal(managedId, pending.ManagedAccountId);
        Assert.Equal("u-helper-1", pending.RequestedById);
        Assert.Equal(ManagedDataRequestStatus.Pending, pending.Status);
        Assert.Null(pending.DecidedAt);
        Assert.Null(pending.DecidedBy);
        var requestAudits = await AuditsAsync(boot.Store, "managed-account.data-action.request");
        Assert.Single(requestAudits);
        Assert.Equal("u-helper-1", requestAudits[0].ActorId);
        Assert.Equal(AccessOutcome.Allow, requestAudits[0].Outcome);

        // The GlobalAdmin completes it: the resident export seam runs and
        // the archive comes back as a non-empty stream (the managed
        // account's own archive — its portability.export row rides the
        // export seam, not this one).
        var completion = await boot.Svc.CompleteDataActionAsync(requestId, adminId);
        Assert.Equal(ManagedDataRequestKind.Export, completion.Kind);
        Assert.NotNull(completion.Archive);
        var bytes = await ReadAllAsync(completion.Archive!);
        Assert.True(bytes.Length > 0, "the export archive must be non-empty");

        // The row is decided, and both steps are audited.
        var decided = await OneRowAsync(boot.Store);
        Assert.NotNull(decided);
        Assert.Equal(ManagedDataRequestStatus.Completed, decided!.Status);
        Assert.Equal(adminId, decided.DecidedBy);
        Assert.NotNull(decided.DecidedAt);
        var completeAudits = await AuditsAsync(boot.Store, "managed-account.data-action.complete");
        Assert.Single(completeAudits);
        Assert.Equal(adminId, completeAudits[0].ActorId);
        var exportAudits = await AuditsAsync(boot.Store, "portability.export");
        Assert.Single(exportAudits);
        Assert.Equal(managedId, exportAudits[0].ActorId);
    }

    // ── 2 — A non-helper (and non-guardian) request is refused ──────────────

    [Fact]
    public async Task RequestDataAction_NonHelperNonGuardian_Refused_NoRowLands()
    {
        var boot = await BootAsync();
        var managedId = await SeedManagedAccountWithHelperAsync(boot, helperId: "u-helper-1");

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => boot.Svc.RequestDataActionAsync("u-stranger-1", managedId, ManagedDataRequestKind.Export));

        // No row, no request audit row — the refusal is the grant-seam
        // denial record (delegation.resolve), not a data-action row.
        await using var session = boot.Store.QuerySession();
        var rows = await Marten.QueryableExtensions.ToListAsync(
            session.Query<ManagedDataRequest>(), TestContext.Current.CancellationToken);
        Assert.Empty(rows);
        Assert.Empty(await AuditsAsync(boot.Store, "managed-account.data-action.request"));
    }

    // ── 3 — A helper cannot complete: the GlobalAdmin gate ──────────────────

    [Fact]
    public async Task CompleteDataAction_Helper_RefusedByGlobalAdminGate_RowStaysPending()
    {
        var boot = await BootAsync();
        var managedId = await SeedManagedAccountWithHelperAsync(boot, helperId: "u-helper-1");
        var requestId = await boot.Svc.RequestDataActionAsync("u-helper-1", managedId, ManagedDataRequestKind.Export);

        // The requester is a helper, not a GlobalAdmin — refused even
        // though they asked.
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => boot.Svc.CompleteDataActionAsync(requestId, "u-helper-1"));

        var pending = await OneRowAsync(boot.Store);
        Assert.NotNull(pending);
        Assert.Equal(ManagedDataRequestStatus.Pending, pending!.Status);
        Assert.Null(pending.DecidedBy);
        Assert.Empty(await AuditsAsync(boot.Store, "managed-account.data-action.complete"));

        // A missing row is an invalid transition, not a gate pass.
        var adminId = await SeedGlobalAdminAsync(boot);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => boot.Svc.CompleteDataActionAsync("does-not-exist", adminId));
    }

    // ── 4 — Delete completion runs the deletion ─────────────────────────────

    [Fact]
    public async Task CompleteDataAction_Delete_RemovesTheManagedAccount()
    {
        var boot = await BootAsync();
        var adminId = await SeedGlobalAdminAsync(boot);
        var managedId = await SeedManagedAccountWithHelperAsync(boot, helperId: "u-helper-1");

        Assert.NotNull(await boot.UserManager.FindByIdAsync(managedId));

        var requestId = await boot.Svc.RequestDataActionAsync("u-helper-1", managedId, ManagedDataRequestKind.Delete);
        var completion = await boot.Svc.CompleteDataActionAsync(requestId, adminId);

        Assert.Equal(ManagedDataRequestKind.Delete, completion.Kind);
        Assert.Null(completion.Archive);
        Assert.Null(await boot.UserManager.FindByIdAsync(managedId));

        var decided = await OneRowAsync(boot.Store);
        Assert.NotNull(decided);
        Assert.Equal(ManagedDataRequestStatus.Completed, decided!.Status);
        Assert.Equal(adminId, decided.DecidedBy);
        Assert.Single(await AuditsAsync(boot.Store, "managed-account.data-action.complete"));
    }

    // ── 5 — A resolved request cannot be completed again ────────────────────

    [Fact]
    public async Task CompleteDataAction_ResolvedRequest_ThrowsInvalidOperation()
    {
        var boot = await BootAsync();
        var adminId = await SeedGlobalAdminAsync(boot);
        var managedId = await SeedManagedAccountWithHelperAsync(boot, helperId: "u-helper-1");
        var requestId = await boot.Svc.RequestDataActionAsync("u-helper-1", managedId, ManagedDataRequestKind.Export);

        await boot.Svc.CompleteDataActionAsync(requestId, adminId);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => boot.Svc.CompleteDataActionAsync(requestId, adminId));
    }

    // ── 6 — A guardian with an active link (no grant) may request ───────────

    [Fact]
    public async Task RequestDataAction_GuardianWithActiveLinkButNoGrant_LandsRow()
    {
        var boot = await BootAsync();
        // The managed account's helper is u-helper-1; u-guardian-1 holds
        // NO grant — only an active GuardianLink (the ADR 0028 standing).
        var managedId = await SeedManagedAccountWithHelperAsync(boot, helperId: "u-helper-1");
        await boot.Guardian.CreateGuardianLinkAsync(managedId, "u-guardian-1");
        Assert.Null(await boot.UserInfo.GetActiveGrantAsync("u-guardian-1"));

        var requestId = await boot.Svc.RequestDataActionAsync("u-guardian-1", managedId, ManagedDataRequestKind.Export);

        var row = await OneRowAsync(boot.Store);
        Assert.NotNull(row);
        Assert.Equal(requestId, row!.Id);
        Assert.Equal("u-guardian-1", row.RequestedById);
        Assert.Equal(ManagedDataRequestStatus.Pending, row.Status);
        Assert.Single(await AuditsAsync(boot.Store, "managed-account.data-action.request"));
    }

    // ── shared boot + seeding helpers ───────────────────────────────────────

    /// <summary>
    /// Creates a managed account through the adult-request lane (the helper
    /// is the requester; the approve lane's admin standing lives with the
    /// caller, so a plain id suffices here) and returns its subject id.
    /// </summary>
    private async Task<string> SeedManagedAccountWithHelperAsync(Boot boot, string helperId)
    {
        await boot.Svc.RequestAsync(helperId, "Ingrid Hansen", DateTimeOffset.UtcNow);
        var request = await OneManagedRequestAsync(boot.Store);
        Assert.NotNull(request);
        await boot.Svc.ApproveAsync(request!.Id, "u-admin-1");

        // The managed account is the one whose Profile is flagged IsManaged
        // (a seeded GlobalAdmin may share the store — pick by the flag, not
        // by "the only user").
        string? managedId = null;
        foreach (var candidate in await EFQ.ToListAsync(
            boot.UserManager.Users, TestContext.Current.CancellationToken))
        {
            var profile = await boot.UserInfo.GetProfileAsync(candidate.Id);
            if (profile?.IsManaged == true)
                managedId = candidate.Id;
        }
        Assert.NotNull(managedId);
        return managedId;
    }

    /// <summary>Seeds a real GlobalAdmin (EF role + user) the gate reads.</summary>
    private async Task<string> SeedGlobalAdminAsync(Boot boot)
    {
        var ct = TestContext.Current.CancellationToken;
        var user = new User
        {
            Id = Guid.NewGuid().ToString("N"),
            Email = $"admin-{Guid.NewGuid():N}@example.test",
            UserName = $"admin-{Guid.NewGuid():N}@example.test"
        };
        var created = await boot.UserManager.CreateAsync(user, "Sup3rSecret!");
        Assert.True(created.Succeeded, string.Join("; ", created.Errors.Select(e => e.Description)));

        await using var db = new AppDbContext(boot.DbOptions);
        if (!await EFQ.AnyAsync(db.Roles.Where(r => r.Name == Roles.GlobalAdmin), ct))
        {
            db.Roles.Add(new IdentityRole
            {
                Name = Roles.GlobalAdmin,
                NormalizedName = Roles.GlobalAdmin.ToUpperInvariant()
            });
            await db.SaveChangesAsync(ct);
        }
        var inRole = await boot.UserManager.AddToRoleAsync(user, Roles.GlobalAdmin);
        Assert.True(inRole.Succeeded, string.Join("; ", inRole.Errors.Select(e => e.Description)));
        return user.Id;
    }

    private static async Task<ManagedDataRequest?> OneRowAsync(IDocumentStore store)
    {
        await using var session = store.QuerySession();
        var rows = await Marten.QueryableExtensions.ToListAsync(
            session.Query<ManagedDataRequest>(), TestContext.Current.CancellationToken);
        return rows.Count == 1 ? rows[0] : null;
    }

    private static async Task<ManagedAccountRequest?> OneManagedRequestAsync(IDocumentStore store)
    {
        await using var session = store.QuerySession();
        var rows = await Marten.QueryableExtensions.ToListAsync(
            session.Query<ManagedAccountRequest>(), TestContext.Current.CancellationToken);
        return rows.Count == 1 ? rows[0] : null;
    }

    private static async Task<IReadOnlyList<AccessAudit>> AuditsAsync(IDocumentStore store, string action)
    {
        await using var session = store.QuerySession();
        return await Marten.QueryableExtensions.ToListAsync(
            session.Query<AccessAudit>().Where(a => a.Action == action),
            TestContext.Current.CancellationToken);
    }

    private static async Task<byte[]> ReadAllAsync(Stream stream)
    {
        using var copy = new MemoryStream();
        await stream.CopyToAsync(copy);
        return copy.ToArray();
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
            // The Delete completion runs DeleteCoreAsync, whose
            // ResidentAccountRowsEraser queries the NotificationDocTypes
            // surfaces (NotificationPreference / NotificationQuietSchedule)
            // — register them or the query throws InvalidDocumentException.
            NotificationDocTypes.Configure(opts);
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

        var portability = new UserPortabilityService(
            store,
            userInfo,
            Substitute.For<IMediaStore>(),
            userManager);

        var svc = new ManagedAccountService(store, identity, userInfo, guardian, null, null, portability);

        return new Boot
        {
            Store = store,
            Identity = identity,
            UserManager = userManager,
            DbOptions = dbOptions,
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
        public required DbContextOptions<AppDbContext> DbOptions { get; init; }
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
