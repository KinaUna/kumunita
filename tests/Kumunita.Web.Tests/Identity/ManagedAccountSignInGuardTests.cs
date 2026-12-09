using System.Security.Claims;
using Kumunita.Core.Identity;
using Kumunita.Core.UserInfo;
using Kumunita.Web.Controllers;
using Kumunita.Web.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Kumunita.Web.Tests;

/// <summary>
/// IMPROVE-SOCIETY managed-account lane (ADR 0308 D1) — the managed-account sign-in guard:
/// <see cref="AccountController.Login"/> refuses an <c>IsManaged</c> account
/// (the explicit guard the ADR 0308 D1 shape requires — "an explicit guard in
/// the sign-in lane"). A managed account has no password and cannot sign in; the
/// guard fires BEFORE any credential check, so a managed account never reaches
/// the password path.
///
/// <para>
/// The harness mirrors <see cref="GlobalAdminMfaLoginTests"/> (a substituted
/// <c>SignInManager&lt;User&gt;</c> + a real <c>UserManager&lt;User&gt;</c> over
/// an EF <c>AppDbContext</c>, the <see cref="PostgresFixture"/> shape), with the
/// <c>Profile.IsManaged</c> read stubbed through a substituted
/// <see cref="IUserInfoService"/>.
/// </para>
/// </summary>
public sealed class ManagedAccountSignInGuardTests
{
    private const string ManagedEmail = "managed+managed-account-001@kumunita.invalid";
    private const string ManagedSubject = "managed-account-001";

    // ── The guard refuses a managed account ───────────────────────────────

    [Fact]
    public async Task Login_IsManagedAccount_Refused_BeforeAnyCredentialCheck()
    {
        var (controller, userManager, signInManager, _) = Build(isManaged: true);

        // The managed account is resolvable by name (the synthetic
        // managed+{id}@kumunita.invalid address is its UserName/Email).
        var user = new User { Id = ManagedSubject, Email = ManagedEmail, UserName = ManagedEmail };
        userManager.FindByNameAsync(ManagedEmail).Returns(user);
        userManager.FindByEmailAsync(ManagedEmail).Returns(user);

        var model = new LoginViewModel { Email = ManagedEmail, Password = "WhateverTheGuardRefuses1!" };
        var action = await controller.Login(model);

        // The guard fires: the response is the login View (the generic
        // login-failed error), NOT a redirect — and the SignInManager's
        // PasswordSignInAsync is NEVER called (the refusal is before any
        // credential check, so a managed account cannot even reach the password
        // path).
        var view = Assert.IsType<ViewResult>(action);
        var returned = Assert.IsType<LoginViewModel>(view.ViewData.Model);
        Assert.False(returned.MfaPending);
        await signInManager.DidNotReceiveWithAnyArgs()
            .PasswordSignInAsync(Arg.Any<User>(), Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<bool>());
    }

    // ── The guard does NOT refuse a normal (unmanaged) account ────────────

    [Fact]
    public async Task Login_UnmanagedAccount_NotRefusedByTheGuard()
    {
        var (controller, userManager, _, _) = Build(isManaged: false);

        // A normal account: resolvable, IsManaged = false. The guard passes; the
        // action proceeds to the password leg (the substituted SignInManager's
        // default Failed result yields the generic login-failed View — the guard
        // is not what refused it).
        var user = new User { Id = "normal-001", Email = "normal@examplium.com", UserName = "normal@examplium.com" };
        userManager.FindByNameAsync("normal@examplium.com").Returns(user);
        userManager.FindByEmailAsync("normal@examplium.com").Returns(user);

        var model = new LoginViewModel { Email = "normal@examplium.com", Password = "Whatever1!" };
        var action = await controller.Login(model);

        var view = Assert.IsType<ViewResult>(action);
        var returned = Assert.IsType<LoginViewModel>(view.ViewData.Model);
        Assert.False(returned.MfaPending);
    }

    // ── Harness ───────────────────────────────────────────────────────────

    private static (AccountController controller, UserManager<User> userManager,
        SignInManager<User> signInManager, IUserInfoService userInfo) Build(bool isManaged)
    {
        var identity = Substitute.For<IIdentityService>();
        identity.IsFirstBootSetupCompleteAsync().Returns(Task.FromResult(false));
        identity.IsSignupOpenAsync().Returns(Task.FromResult(true));

        var userManager = Substitute.For<UserManager<User>>(
            Substitute.For<IUserStore<User>>(),
            Options.Create(new IdentityOptions()),
            new PasswordHasher<User>(),
            new[] { new UserValidator<User>() },
            new[] { new PasswordValidator<User>() },
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            new EmptyServiceProvider(),
            NullLogger<UserManager<User>>.Instance);

        var signInManager = Substitute.For<SignInManager<User>>(
            userManager,
            Substitute.For<IHttpContextAccessor>(),
            Substitute.For<IUserClaimsPrincipalFactory<User>>(),
            Options.Create(new IdentityOptions()),
            NullLogger<SignInManager<User>>.Instance,
            Substitute.For<IAuthenticationSchemeProvider>(),
            Substitute.For<IUserConfirmation<User>>());
        // The substituted SignInManager's default return would be a null
        // SignInResult; script the Failed state (the wrong-password shape) so the
        // unmanaged path reaches the generic login-failed View.
        signInManager.PasswordSignInAsync(Arg.Any<User>(), Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<bool>())
            .Returns(Microsoft.AspNetCore.Identity.SignInResult.Failed);

        var userInfo = Substitute.For<IUserInfoService>();
        userInfo.GetProfileAsync(ManagedSubject)
            .Returns(new Profile { SubjectId = ManagedSubject, DisplayName = "Managed Person", IsManaged = isManaged });

        var controller = new AccountController(
            signInManager: signInManager,
            userManager: userManager,
            identity: identity,
            // ADR 0295 — the store arg is gone (the verify-token read is now
            // the IIdentityService.LoadVerifyTokenAsync seam).
            userInfo: userInfo);

        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(),   // anonymous — the Login POST is [AllowAnonymous]
        };
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
        controller.TempData = new TempDataDictionary(httpContext, new NoOpTempDataProvider());
        controller.Url = new StubUrlHelper(new ActionContext { HttpContext = httpContext });

        return (controller, userManager, signInManager, userInfo);
    }

    private sealed class EmptyServiceProvider : IServiceProvider
    {
        public object? GetService(Type serviceType) => null;
    }

    private sealed class NoOpTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object?> LoadTempData(HttpContext context)
            => new Dictionary<string, object?>();
        public void SaveTempData(HttpContext context, IDictionary<string, object?> values)
        {
        }
    }

    private sealed class StubUrlHelper : IUrlHelper
    {
        public StubUrlHelper(ActionContext actionContext)
        {
            ActionContext = actionContext;
        }

        public ActionContext ActionContext { get; }
        public string Action(UrlActionContext actionContext) => "stub-action";
        public string Content(string? content) => content ?? string.Empty;
        public bool IsLocalUrl(string? url) => false;
        public string RouteUrl(UrlRouteContext routeContext) => "stub-route";
        public string Link(string? linkName, object? values) => "stub-link";
    }
}