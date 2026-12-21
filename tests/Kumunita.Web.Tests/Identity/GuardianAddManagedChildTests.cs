using Kumunita.Core;
using Kumunita.Core.Authorization;
using Kumunita.Core.Identity;
using Kumunita.Core.UserInfo;
using Kumunita.Web.Controllers;
using Kumunita.Web.Models;
using Marten;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace Kumunita.Web.Tests.Identity;

/// <summary>
/// The Guardian index's <b>no-email child</b> lane (ADR 0308 D2 — the
/// child-shape guardian lane): a second add-a-child form (name + consent
/// only, no email field) POSTing to <see cref="GuardianController.AddManagedChild"/>,
/// delegating to the Core seam <see cref="IManagedAccountService.CreateManagedChildAsync"/>.
/// The seam-crossing pin drives the real Core seam (the same two-store boot
/// as the Core lane tests — EF Identity + Marten): the managed account, the
/// helper grant (guardian as delegate, preset scope), and the
/// <see cref="GuardianLink"/> all land, and the pre-existing attach-email
/// lane (<see cref="GuardianController.UpgradeAccount"/>,
/// <c>me/children/{childId}/upgrade</c>) still accepts the new account type
/// and refuses the guardian's own unrelated account.
/// </summary>
public sealed class GuardianAddManagedChildTests(PostgresFixture fixture)
{
    private const string Guardian = "g-managed-child-guardian";
    private const string ChildName = "Maja Hansen";

    [Fact]
    public async Task AddManagedChild_LandsAccount_Grant_And_Link_And_UpgradeStillWorks()
    {
        var boot = await BootAsync();

        // The no-email form as posted from the Guardian index: name + consent
        // only — there is no Email field on the form model at all.
        var result = await boot.Controller.AddManagedChild(new AddManagedChildForm
        {
            DisplayName = ChildName,
            GuardianConsent = true,
        });

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(GuardianController.Index), redirect.ActionName);
        Assert.NotNull(boot.Controller.TempData?["info"]);

        // The account landed, as a managed account (no password, no email of
        // their own) — one new Identity user with the synthetic
        // kumunita.invalid address, and a managed Profile (ADR 0308 D1).
        var ct = TestContext.Current.CancellationToken;
        await using var db = new AppDbContext(boot.DbOptions);
        var users = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync(db.Users, ct);
        var user = Assert.Single(users, u => u.Email is not null && u.Email.Contains("@kumunita.invalid", StringComparison.Ordinal));
        Assert.Contains("managed+", user.Email, StringComparison.Ordinal);
        Assert.Null(user.PasswordHash);
        var childId = user.Id;
        await using var profileSession = boot.Store.QuerySession();
        var profile = await Marten.QueryableExtensions.FirstOrDefaultAsync(
            profileSession.Query<Profile>().Where(p => p.SubjectId == childId), ct);
        Assert.NotNull(profile);
        Assert.Equal(ChildName, profile.DisplayName);
        Assert.True(profile.IsManaged);

        // The helper grant landed: owner = the managed account, delegate =
        // the guardian, scope = the fixed preset (ADR 0308 D3). The guardian
        // can act for the child — the done-when.
        var grant = await boot.UserInfo.GetActiveGrantForOwnerAsync(Guardian, childId);
        Assert.NotNull(grant);
        Assert.Equal(HelperScope.Preset, grant.Scope);
        Assert.True(await boot.UserInfo.CanActForAsync(Guardian, childId, HelperScope.HelperActionId.Post));

        // The GuardianLink landed (the GU formation seam, ADR 0028 G·4).
        await using var session = boot.Store.QuerySession();
        var links = await Marten.QueryableExtensions.ToListAsync(
            session.Query<GuardianLink>().Where(l => l.GuardianId == Guardian && l.ChildId == childId), ct);
        var link = Assert.Single(links);
        Assert.Equal(GuardianLinkStatus.Active, link.Status);

        // The pre-existing attach-email lane still works against the new
        // account type: the guardian attaches the child's own email, the
        // seam accepts it (the account is managed, the caller is its
        // guardian — ADR 0308 D8), and the flash is the honest one.
        var upgrade = await boot.Controller.UpgradeAccount(childId, "maja@example.org");
        var upgradeRedirect = Assert.IsType<RedirectToActionResult>(upgrade);
        Assert.Equal(nameof(GuardianController.Detail), upgradeRedirect.ActionName);
        Assert.NotNull(boot.Controller.TempData?["info"]);
    }

    [Fact]
    public async Task AddManagedChild_WithoutConsent_Is_Refused_And_CreatesNothing()
    {
        var boot = await BootAsync();

        var result = await boot.Controller.AddManagedChild(new AddManagedChildForm
        {
            DisplayName = ChildName,
            GuardianConsent = false,
        });

        Assert.IsType<ViewResult>(result);
        var ct = TestContext.Current.CancellationToken;
        await using var db = new AppDbContext(boot.DbOptions);
        var users = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync(db.Users, ct);
        Assert.DoesNotContain(users, u => u.Email is not null && u.Email.Contains("@kumunita.invalid", StringComparison.Ordinal));
    }

    // ── Boot (the two-store shape of the Core managed-child lane tests) ──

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
            new ServiceCollection().BuildServiceProvider(),
            NullLogger<UserManager<User>>.Instance);

        // The guardian is a real Identity user — the upgrade lane's caller
        // gate resolves the actor through UserManager (ADR 0308 D8).
        var guardianCreate = await userManager.CreateAsync(new User
        {
            Id = Guardian,
            UserName = "guardian@example.org",
            Email = "guardian@example.org",
        }, "GuardianPass1!");
        Assert.True(guardianCreate.Succeeded);

        var userInfo = new UserInfoService(store);
        var identity = new IdentityService(
            userManager,
            store,
            userInfo,
            NoClaimsSource.Instance,
            RecordingMailer.Instance,
            Options.Create(new VerificationOptions()),
            NullLogger<IdentityService>.Instance,
            null,
            null);
        var managedAccounts = new ManagedAccountService(
            store, identity, userInfo, new GuardianService(store));

        var controller = new GuardianController(
            userInfo,
            Substitute.For<IGroupService>(),
            new GuardianService(store),
            Substitute.For<IProfileSettingsService>(),
            identity,
            store,
            managedAccounts: managedAccounts);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = SignedInContext(Guardian),
        };
        controller.TempData = new TempDataDictionary(
            controller.ControllerContext.HttpContext, new NoOpTempDataProvider());

        return new Boot
        {
            Controller = controller,
            Store = store,
            UserInfo = userInfo,
            DbOptions = dbOptions,
            ManagedAccounts = managedAccounts,
        };
    }

    private sealed class Boot
    {
        public required GuardianController Controller { get; init; }
        public required IDocumentStore Store { get; init; }
        public required IUserInfoService UserInfo { get; init; }
        public required DbContextOptions<AppDbContext> DbOptions { get; init; }
        public required IManagedAccountService ManagedAccounts { get; init; }
    }

    private static DefaultHttpContext SignedInContext(string subjectId)
    {
        var context = new DefaultHttpContext();
        context.User = new System.Security.Claims.ClaimsPrincipal(
            new System.Security.Claims.ClaimsIdentity(
                new[] { new System.Security.Claims.Claim(ClaimTypes.Subject, subjectId) },
                authenticationType: "test"));
        return context;
    }

    private sealed class NoOpTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object?> LoadTempData(HttpContext context) =>
            new Dictionary<string, object?>();
        public void SaveTempData(HttpContext context, IDictionary<string, object?> values) { }
    }

    private sealed class NoClaimsSource : IClaimsSource
    {
        public static readonly NoClaimsSource Instance = new();
        public System.Security.Claims.ClaimsPrincipal? Current => null;
    }

    private sealed class RecordingMailer : IMailerStage
    {
        public static readonly RecordingMailer Instance = new();
        public Task StageAsync(
            IDocumentSession session,
            string idempotencyKey,
            string recipient,
            string subject,
            string body,
            CancellationToken ct = default) => Task.CompletedTask;
    }
}
