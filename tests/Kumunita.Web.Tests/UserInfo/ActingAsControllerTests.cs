using System.Security.Claims;
using Kumunita.Core.Authorization;
using Kumunita.Core.Identity;
using Kumunita.Core.UserInfo;
using Kumunita.Web.Controllers;
using Kumunita.Web.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Kumunita.Web.Tests;

/// <summary>
/// Unit tests for <see cref="ActingAsController"/> — the Web "acting as" switch
/// (ADR 0308 D9): the two POST lanes that set / clear the data-protected
/// <c>kumunita.acting-as</c> cookie marker (the thin-token invariant, ADR 0001 §B —
/// never an Identity claim). A thin HTTP layer (ADR 0006-D: routes + authz + shape):
/// the grant validation lives in the <see cref="IUserInfoService"/> seam +
/// <see cref="ActingAsMiddleware"/>, the audit row in
/// <see cref="IUserInfoService.RecordActingAsSwitchAsync"/>.
/// <para>
/// Harness: the project's standing <b>direct-construction</b> idiom (NSubstitute
/// seams + <see cref="DefaultHttpContext"/> — the shape
/// <see cref="AnnouncementControllerTests"/> uses), <b>not</b> a full host boot.
/// The seam under test is the controller's <see cref="IUserInfoService"/> +
/// <see cref="IActingAsContext"/> resolution + the cookie append/clear shape. A
/// stubbed scoped provider means no Postgres. The production controller is
/// <b>correct and untouched</b>; this only pins its two-lane shape: switch-on
/// (validate → set cookie → fill context → audit) and switch-clear (clear cookie →
/// clear context → audit).
/// </para>
/// </summary>
public class ActingAsControllerTests
{
    private const string Subject = "s1";
    private const string OwnerId = "owner-1";

    // ── Switch-on (POST /acting-as/{ownerId}) ───────────────────────────────

    [Fact]
    public async Task SwitchOn_LiveGrant_SetsCookieAndAudits()
    {
        // A live grant owned by OwnerId → the switch-on sets the protected cookie,
        // fills the per-request context, and appends one delegation.switch-on audit
        // row.
        var userInfo = Substitute.For<IUserInfoService>();
        userInfo.GetActiveGrantForOwnerAsync(Subject, OwnerId)
            .Returns(Task.FromResult(MakeGrant()));

        var (controller, context, actingAs) = Build(userInfo, authenticated: true);

        var result = await controller.SwitchOn(OwnerId);

        Assert.IsType<OkResult>(result);                                   // 200
        Assert.True(context.Response.Headers.ContainsKey("Set-Cookie"));      // the marker cookie is set
        Assert.Equal(OwnerId, actingAs.ActingAsOwnerId);                      // the context is filled
        await userInfo.Received(1).RecordActingAsSwitchAsync(Subject, OwnerId, "delegation.switch-on");
    }

    [Fact]
    public async Task SwitchOn_NoGrant_Returns404()
    {
        // No live grant owned by OwnerId → the caller has no standing to name it;
        // the controller returns a non-leaky 404 (no cookie, no context, no audit).
        var userInfo = Substitute.For<IUserInfoService>();
        userInfo.GetActiveGrantForOwnerAsync(Subject, OwnerId)
            .Returns(Task.FromResult<DelegationGrant?>(null));

        var (controller, context, actingAs) = Build(userInfo, authenticated: true);

        var result = await controller.SwitchOn(OwnerId);

        Assert.IsType<NotFoundResult>(result);                                // 404
        Assert.False(context.Response.Headers.ContainsKey("Set-Cookie"));        // no cookie set
        Assert.Null(actingAs.ActingAsOwnerId);                                    // context stays null
        await userInfo.DidNotReceive().RecordActingAsSwitchAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string>());
    }

    // ── Switch-clear (POST /acting-as/clear) ────────────────────────────────

    [Fact]
    public async Task SwitchClear_ClearsCookieAndAudits()
    {
        // The switch-back lane: clears the cookie + the context and appends one
        // delegation.switch-clear audit row (ownerId null — the helper is themself).
        var userInfo = Substitute.For<IUserInfoService>();

        var (controller, context, actingAs) = Build(userInfo, authenticated: true);
        actingAs.SetActingAs(OwnerId);   // a prior switch-on left a marker

        var result = await controller.SwitchClear();

        Assert.IsType<OkResult>(result);                                   // 200
        Assert.True(context.Response.Headers.ContainsKey("Set-Cookie"));      // the cookie is cleared (Set-Cookie with expiry)
        Assert.Null(actingAs.ActingAsOwnerId);                                    // the context is cleared
        await userInfo.Received(1).RecordActingAsSwitchAsync(Subject, null, "delegation.switch-clear");
    }

    // ── returnUrl (the house nav-form idiom — the account-menu / banner) ──

    [Fact]
    public async Task SwitchOn_WithReturnUrl_RedirectsBack()
    {
        // The account-menu form supplies a returnUrl (the house /theme /language
        // idiom) — the switch-on sets the cookie, fills the context, audits,
        // then redirects back to the page (the persistent banner renders on
        // the return trip — the done-when). The returnUrl is a local url
        // (Url.IsLocalUrl guard — open-redirect safe).
        var userInfo = Substitute.For<IUserInfoService>();
        userInfo.GetActiveGrantForOwnerAsync(Subject, OwnerId)
            .Returns(Task.FromResult(MakeGrant()));

        var (controller, context, actingAs) = Build(userInfo, authenticated: true);

        var result = await controller.SwitchOn(OwnerId, returnUrl: "/home");

        Assert.IsType<RedirectResult>(result);                             // a redirect, not a 200
        Assert.Equal("/home", ((RedirectResult)result).Url);
        Assert.Equal(OwnerId, actingAs.ActingAsOwnerId);                  // the context is still filled
        await userInfo.Received(1).RecordActingAsSwitchAsync(Subject, OwnerId, "delegation.switch-on");
    }

    [Fact]
    public async Task SwitchOn_WithNonLocalReturnUrl_FallsBackToOk()
    {
        // An open-redirect returnUrl (Url.IsLocalUrl false) is rejected — the
        // switch still succeeds (cookie set, context filled, audit row) but the
        // response is Ok(), not a redirect (the house /theme idiom's safety
        // floor: never redirect to a remote host).
        var userInfo = Substitute.For<IUserInfoService>();
        userInfo.GetActiveGrantForOwnerAsync(Subject, OwnerId)
            .Returns(Task.FromResult(MakeGrant()));

        var (controller, context, actingAs) = Build(userInfo, authenticated: true);

        var result = await controller.SwitchOn(OwnerId, returnUrl: "https://evil.example/phish");

        Assert.IsType<OkResult>(result);                                   // 200 (the redirect is refused)
        Assert.Equal(OwnerId, actingAs.ActingAsOwnerId);                  // the switch still landed
        await userInfo.Received(1).RecordActingAsSwitchAsync(Subject, OwnerId, "delegation.switch-on");
    }

    [Fact]
    public async Task SwitchClear_WithReturnUrl_RedirectsBack()
    {
        // The banner's "switch back" form supplies a returnUrl (the house /theme
        // /language idiom) — the switch-clear clears the cookie + the context,
        // audits, then redirects back to the page (the banner disappears on
        // the return trip).
        var userInfo = Substitute.For<IUserInfoService>();

        var (controller, context, actingAs) = Build(userInfo, authenticated: true);
        actingAs.SetActingAs(OwnerId);   // a prior switch-on left a marker

        var result = await controller.SwitchClear(returnUrl: "/home");

        Assert.IsType<RedirectResult>(result);                             // a redirect, not a 200
        Assert.Equal("/home", ((RedirectResult)result).Url);
        Assert.Null(actingAs.ActingAsOwnerId);                             // the context is cleared
        await userInfo.Received(1).RecordActingAsSwitchAsync(Subject, null, "delegation.switch-clear");
    }

    // ── Harness ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Build the controller over a <see cref="DefaultHttpContext"/>. When
    /// <paramref name="authenticated"/> the principal carries the
    /// <see cref="Kumunita.Core.Identity.ClaimTypes.Subject"/> claim; otherwise it
    /// is an unauthenticated identity.
    /// </summary>
    private static (ActingAsController controller, HttpContext context, ActingAsContext actingAs) Build(
        IUserInfoService userInfo, bool authenticated)
    {
        var context = new DefaultHttpContext();
        context.User = authenticated
            ? new ClaimsPrincipal(new ClaimsIdentity(
                  new[] { new Claim(Kumunita.Core.Identity.ClaimTypes.Subject, Subject) }, "test"))
            : new ClaimsPrincipal(new ClaimsIdentity("anon"));   // IsAuthenticated == false

        var actingAs = new ActingAsContext();

        // The returnUrl guard (Url.IsLocalUrl — the house /theme idiom's
        // open-redirect safety floor) resolves through IUrlHelper. A real
        // IUrlHelper needs a full routing pipeline; this stub implements the
        // one method the controller touches, mirroring UrlHelper.IsLocalUrl's
        // core rule (a local url starts with "/" and carries no scheme; a
        // remote url — a scheme, or a protocol-relative "//host" — is not
        // local, the open-redirect shape the returnUrl guard refuses).
        var services = new ServiceCollection()
            .AddSingleton(userInfo)
            .AddSingleton<IActingAsContext>(actingAs)
            .AddSingleton<Microsoft.AspNetCore.DataProtection.IDataProtectionProvider>(
                new Microsoft.AspNetCore.DataProtection.EphemeralDataProtectionProvider())
            .BuildServiceProvider();
        context.RequestServices = services;

        var controller = new ActingAsController(userInfo, actingAs)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            // The returnUrl guard (Url.IsLocalUrl — the house /theme idiom's
            // open-redirect safety floor) resolves through this (the
            // NavLayoutControllerTests.LocalUrlHelper house idiom — set
            // directly, no routing pipeline).
            Url = new LocalUrlHelper()
        };

        return (controller, context, actingAs);
    }

    /// <summary>
    /// A live, unexpired, unrevoked grant owned by <see cref="OwnerId"/> granted to
    /// <see cref="Subject"/> (the shape <see cref="IUserInfoService.GetActiveGrantForOwnerAsync"/>
    /// returns on a hit).
    /// </summary>
    private static DelegationGrant MakeGrant() => new()
    {
        Id = "grant-1",
        OwnerId = OwnerId,
        DelegateId = Subject,
        Scope = [],
        From = DateTimeOffset.UtcNow.AddDays(-1),
        To = null,
        RevokedBy = null
    };
}

/// <summary>
/// A minimal <see cref="IUrlHelper"/> for the harness (the
/// <see cref="NavLayoutControllerTests.LocalUrlHelper"/> house idiom) —
/// implements the <c>IUrlHelper</c> surface the test project's ASP.NET Core
/// version requires, with the one method <see cref="ActingAsController"/>
/// actually touches (<c>Url.IsLocalUrl</c> — the returnUrl guard, the house
/// /theme /language idiom's open-redirect safety floor) mirroring the house
/// rule: a local url starts with "/" and is not protocol-relative (the second
/// char is neither "/" nor "\"); a remote url (a scheme, or a
/// "//host" form) is not local (the open-redirect shape the returnUrl guard
/// refuses). Set directly on <c>controller.Url</c> (no routing pipeline).
/// </summary>
internal sealed class LocalUrlHelper : IUrlHelper
{
    public ActionContext ActionContext { get; } = new();
    public string Action(UrlActionContext actionContext) => "/";
    public string Content(string? content) => content ?? string.Empty;
    public bool IsLocalUrl(string? url) =>
        !string.IsNullOrEmpty(url) && url[0] == '/' && url.Length > 1 && url[1] != '/' && url[1] != '\\';
    public string RouteUrl(UrlRouteContext routeContext) => "/";
    public string Link(string? linkName, object? values) => "/";
}