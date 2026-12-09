using System.Security.Claims;
using Kumunita.Core;
using Kumunita.Core.Authorization;
using Kumunita.Core.Identity;
using Kumunita.Core.UserInfo;
using Marten;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Kumunita.Core.Tests;

/// <summary>
/// IMPROVE-SOCIETY managed-account lane (ADR 0308 D1) — the managed-account Core seam:
/// <see cref="IIdentityService.RegisterManagedAccountAsync"/> creates a **managed
/// account** (an Identity user with no password, <c>Profile.IsManaged</c> = true)
/// that <b>cannot sign in</b> (an explicit guard in the sign-in lane) and is
/// <b>never mailed</b> (no verification email, no outbox row, no GlobalAdmin
/// notify).
///
/// <para>
/// Three contracts the tests pin (the plan's "Done when"): <b>created</b> (the
/// account + <c>Profile.IsManaged</c> exist, no password), <b>sign-in
/// refused</b> (the account cannot authenticate — <c>PasswordHash</c> empty, so
/// <c>CheckPasswordAsync</c> fails for any candidate; the Web
/// <c>AccountController.Login</c> guard refuses the managed profile), and
/// <b>no mail staged</b> (no <see cref="OutboxEmail"/> row for the managed
/// lane).
/// </para>
///
/// <para>
/// <b>Harness:</b> the <see cref="ChildAccountPasswordTests"/> two-store boot
/// (the <c>mt</c> document schema + the EF-migrated <c>identity</c> schema +
/// the real EF UserStore/UserManager), wired with a real
/// <see cref="IdentityService"/> and a <b>recording</b> mailer (so "no mail
/// staged" is asserted, not assumed).
/// </para>
/// </summary>
public sealed class ManagedAccountTests(PostgresFixture fixture)
{
    // ── 1 — Created: the managed account exists, no password, IsManaged=true ──

    [Fact]
    public async Task RegisterManagedAccount_CreatesAnUnverifiedPasswordlessProfile_FlaggedIsManaged()
    {
        var boot = await BootAsync();
        const string CreatedById = "creator-1";

        var principal = await boot.Identity.RegisterManagedAccountAsync("Ingrid Hansen", CreatedById);

        // The principal is a real subject with no roles and unverified (the managed
        // person never signs in — ADR 0308 D1).
        Assert.False(string.IsNullOrWhiteSpace(principal.SubjectId));
        Assert.False(principal.IsVerifiedResident);
        Assert.Empty(principal.Roles);

        // The Identity user exists, with the synthetic managed+{id}@kumunita.invalid
        // address (the RequireUniqueEmail satisfaction) and NO password.
        var user = await boot.UserManager.FindByIdAsync(principal.SubjectId);
        Assert.NotNull(user);
        Assert.Equal($"managed+{principal.SubjectId}@kumunita.invalid", user!.Email);
        Assert.True(string.IsNullOrEmpty(user.PasswordHash), "a managed account must hold no credential");
        Assert.False(await boot.UserManager.CheckPasswordAsync(user, "AnyCandidate1!"));

        // The Profile is flagged IsManaged (the ADR 0308 D1 mark) and unverified.
        var profile = await boot.UserInfo.GetProfileAsync(principal.SubjectId);
        Assert.NotNull(profile);
        Assert.True(profile!.IsManaged);
        Assert.False(profile.Verified);
        Assert.Equal("Ingrid Hansen", profile.DisplayName);
    }

    // ── 2 — Sign-in refused: the managed account cannot authenticate ──────

    [Fact]
    public async Task RegisterManagedAccount_SignInIsRefused()
    {
        var boot = await BootAsync();

        var principal = await boot.Identity.RegisterManagedAccountAsync("Managed Person", "creator-1");
        var user = await boot.UserManager.FindByIdAsync(principal.SubjectId);
        Assert.NotNull(user);

        // The credential the managed person never holds: CheckPasswordAsync fails for
        // any candidate (the PasswordHash is empty — a password-less account). This is
        // the Core half of "cannot sign in"; the Web AccountController.Login guard
        // (the explicit IsManaged refusal) is the other half.
        Assert.True(string.IsNullOrEmpty(user!.PasswordHash));
        Assert.False(await boot.UserManager.CheckPasswordAsync(user, "Whatever1!"));
        Assert.False(await boot.UserManager.CheckPasswordAsync(user, ""));
    }

    // ── 3 — No mail staged: the managed lane stages nothing ───────────────

    [Fact]
    public async Task RegisterManagedAccount_StagesNoMail()
    {
        var boot = await BootAsync();

        var principal = await boot.Identity.RegisterManagedAccountAsync("Managed Person", "creator-1");

        // The mailer was never invoked for the managed lane (the "never mailed"
        // contract, ADR 0308 D1).
        Assert.Empty(boot.RecordingMailer.Staged);

        // No OutboxEmail row exists in the mt schema for this account (the durable
        // outbox carries nothing — the managed lane stages no email by construction).
        await using var session = boot.Store.QuerySession();
        var staged = await Marten.QueryableExtensions.CountAsync(session.Query<OutboxEmail>(), TestContext.Current.CancellationToken);
        Assert.Equal(0, staged);
    }

    // ── Harness ───────────────────────────────────────────────────────────

    private sealed record Boot
    {
        public required IdentityService Identity { get; init; }
        public required IDocumentStore Store { get; init; }
        public required UserManager<User> UserManager { get; init; }
        public required IUserInfoService UserInfo { get; init; }
        public required RecordingMailer RecordingMailer { get; init; }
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

        // The identity schema — the only EF Core in the tree (ADR 0004), migrated
        // exactly as SchemaBootstrap.ApplyAsync does at boot.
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
            null,                 // ITranslationProvider — the fallback literals are fine
            null);                // INotificationEmitter — not under test here

        return new Boot
        {
            Identity = identity,
            Store = store,
            UserManager = userManager,
            UserInfo = userInfo,
            RecordingMailer = recordingMailer
        };
    }

    // ── Test doubles (the minimal seams the IdentityService takes) ────────

    private sealed class NoClaimsSource : IClaimsSource
    {
        public static readonly NoClaimsSource Instance = new();
        public ClaimsPrincipal? Current => null;   // not request-driven in a Core test
    }

    /// <summary>Records every <see cref="IMailerStage.StageAsync"/> call so the
    /// "no mail staged" contract is asserted, not assumed.</summary>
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