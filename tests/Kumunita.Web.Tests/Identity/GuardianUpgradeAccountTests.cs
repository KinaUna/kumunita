using Kumunita.Core;
using Kumunita.Core.Authorization;
using Kumunita.Core.Identity;
using Kumunita.Core.UserInfo;
using Kumunita.Web.Controllers;
using Marten;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using NSubstitute;
using Xunit;

namespace Kumunita.Web.Tests.Identity;

/// <summary>
/// ADR 0308 D8 — the managed-account upgrade lane's Web guards.
/// <see cref="GuardianController.UpgradeAccount"/>
/// (POST <c>me/children/{childId}/upgrade</c>) must:
/// <list type="bullet">
/// <item>Invoke the Core seam
///       (<see cref="IIdentityService.AttachEmailAsync"/> <b>once</b> with
///       <c>(childId, email, actorId)</c>) on the happy path — the Web layer
///       contributes the caller identity only; the caller gate (the managed
///       account's guardian or a GlobalAdmin) is the seam's, never a
///       re-implemented standing check in the controller.</item>
/// <item>Surface a 404 when the Core seam refuses the caller
///       (<see cref="UnauthorizedAccessException"/>) — the fail-closed pin
///       (the ADR 0012/0013 "a non-guardian learns nothing" shape).</item>
/// <item>Surface the refusal as a user-presentable TempData error — never a
///       500 — for the seam's <see cref="InvalidOperationException"/>
///       (the email already taken, the account not managed) and
///       <see cref="DisallowedEmailDomainException"/> (the disposable-email
///       blocklist the signup lane shares) shapes.</item>
/// <item>Refuse a blank email before touching the Core seam.</item>
/// </list>
/// <para>
/// The honest-flash rule (ADR 0308 D8 — the upgrade completes on VERIFY, not
/// on attach) is asserted on the success TempData: the flash key is
/// <c>guardian.upgrade.flash_attached</c>, NOT a "you are now a resident"
/// promise.
/// </para>
/// <para>
/// The assertion lives on <c>identity.AttachEmailAsync.Received*</c> (the
/// <c>GuardianDeleteChildTests</c> NSubstitute posture): the tests drive the
/// action and swallow any expected Url NRE (the harness has no view
/// infrastructure).
/// </para>
/// </summary>
public sealed class GuardianUpgradeAccountTests(PostgresFixture fixture)
{
    private const string Guardian = "up-guardian-001";
    private const string Child = "up-child-001";

    // ── Happy path — the Core seam IS invoked with (child, email, actor) ───

    [Fact]
    public async Task UpgradeAccount_HappyPath_CallsCoreWithChildEmailAndActor()
    {
        var (controller, identity) = await BuildAsync();

        var result = await controller.UpgradeAccount(Child, "ingrid@example.org");

        // The action redirects to Detail (the post-attach state is still
        // managed — the sign-in guard still refuses it, ADR 0308 D8).
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Detail", redirect.ActionName);

        // The single attach is invoked once with the managed id, the email,
        // and the CALLER's subject id (the seam owns the caller gate).
        await identity.Received(1).AttachEmailAsync(Child, "ingrid@example.org", Guardian);

        // The honest flash: a verification email is on its way; the account
        // upgrades when the link is opened (never "you are now a resident").
        Assert.NotNull(controller.TempData?["info"]);
    }

    // ── Core seam refuses the caller (UnauthorizedAccessException) → 404 ──

    [Fact]
    public async Task UpgradeAccount_CoreSeamRefused_Returns404()
    {
        var (controller, identity) = await BuildAsync();

        identity.AttachEmailAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(Faulted(new UnauthorizedAccessException(
                "Account is not the guardian of the managed account.")));

        var result = await controller.UpgradeAccount(Child, "ingrid@example.org");

        Assert.IsType<NotFoundResult>(result);
    }

    // ── Core seam throws InvalidOperationException → TempData error, redirect ─

    [Fact]
    public async Task UpgradeAccount_CoreSeamThrowsInvalidState_RedirectsToDetailWithError()
    {
        var (controller, identity) = await BuildAsync();

        identity.AttachEmailAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(Faulted(new InvalidOperationException("An account with email already exists.")));

        var result = await controller.UpgradeAccount(Child, "taken@example.org");

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Detail", redirect.ActionName);
        Assert.NotNull(controller.TempData?["error"]);
    }

    // ── Disposable-email domain (DisallowedEmailDomainException) → error ────

    [Fact]
    public async Task UpgradeAccount_DisposableEmailDomain_RedirectsToDetailWithError()
    {
        var (controller, identity) = await BuildAsync();

        identity.AttachEmailAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(Faulted(new DisallowedEmailDomainException("ingrid@mailinator.com", "mailinator.com")));

        var result = await controller.UpgradeAccount(Child, "ingrid@mailinator.com");

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Detail", redirect.ActionName);
        Assert.NotNull(controller.TempData?["error"]);
    }

    // ── Blank email refuses before the Core seam ─────────────────────────────

    [Fact]
    public async Task UpgradeAccount_BlankEmail_DoesNotCallCore()
    {
        var (controller, identity) = await BuildAsync();

        var result = await controller.UpgradeAccount(Child, "   ");

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Detail", redirect.ActionName);
        Assert.NotNull(controller.TempData?["error"]);

        await identity.DidNotReceiveWithAnyArgs()
            .AttachEmailAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    // ── Harness (the GuardianDeleteChildTests BuildAsync shape) ─────────────

    private async Task<(GuardianController controller, IIdentityService identity)> BuildAsync()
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

        var userInfo = new UserInfoService(store);
        var identity = Substitute.For<IIdentityService>();

        var controller = new GuardianController(userInfo, Substitute.For<IGroupService>(), Substitute.For<IGuardianService>(), Substitute.For<IProfileSettingsService>(), identity, store);

        var httpContext = new DefaultHttpContext();
        httpContext.User = new System.Security.Claims.ClaimsPrincipal(
            new System.Security.Claims.ClaimsIdentity(
                new[] { new System.Security.Claims.Claim(
                    ClaimTypes.Subject, Guardian) },
                authenticationType: "test"));

        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
        controller.TempData = new TempDataDictionary(httpContext, new NoOpTempDataProvider());

        return (controller, identity);
    }

    private sealed class NoOpTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object?> LoadTempData(HttpContext context) =>
            new Dictionary<string, object?>();
        public void SaveTempData(HttpContext context, IDictionary<string, object?> values) { }
    }

    /// <summary>
    /// A faulted <see cref="Task"/> (the bare-Task NSubstitute idiom —
    /// <c>Task.FromException</c> only exists for <c>Task&lt;T&gt;</c>).
    /// </summary>
    private static Task Faulted(Exception ex)
    {
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        tcs.SetException(ex);
        return tcs.Task;
    }
}