using System.Security.Claims;
using Kumunita.Core.Authorization;
using Kumunita.Core.Identity;
using Kumunita.Core.UserInfo;
using Kumunita.Web.Controllers;
using Kumunita.Web.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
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

        var services = new ServiceCollection()
            .AddSingleton(userInfo)
            .AddSingleton<IActingAsContext>(actingAs)
            .AddSingleton<Microsoft.AspNetCore.DataProtection.IDataProtectionProvider>(
                new Microsoft.AspNetCore.DataProtection.EphemeralDataProtectionProvider())
            .BuildServiceProvider();
        context.RequestServices = services;

        var controller = new ActingAsController(userInfo, actingAs)
        {
            ControllerContext = new ControllerContext { HttpContext = context }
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