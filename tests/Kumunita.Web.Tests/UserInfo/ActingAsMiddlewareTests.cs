using System.Security.Claims;
using Kumunita.Core.Authorization;
using Kumunita.Core.Identity;
using Kumunita.Core.UserInfo;
using Kumunita.Web.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Kumunita.Web.Tests;

/// <summary>
/// Unit tests for <see cref="ActingAsMiddleware"/> — the per-request enforcement
/// of the acting-as marker (ADR 0308 D9 + the thin-token invariant, ADR 0001 §B).
/// The marker is a data-protected cookie carrying the managed account's subject id;
/// the middleware validates it <b>every request</b> against a live grant
/// (<see cref="IUserInfoService.GetActiveGrantForOwnerAsync"/>): stale (revoked /
/// expired / gone) → cleared, not honored.
/// <para>
/// Harness: the project's standing <b>direct-construction</b> idiom (NSubstitute
/// seams + <see cref="DefaultHttpContext"/> — the shape
/// <see cref="BlockedAccountMiddlewareTests"/> uses), <b>not</b> a full host boot.
/// The seam under test is the middleware's <see cref="HttpContext.RequestServices"/>
/// resolution of <see cref="IUserInfoService"/> + <see cref="IActingAsContext"/> +
/// <see cref="IDataProtectionProvider"/> — scoped services resolved per request (the
/// reason the middleware does not constructor-inject them, per the class-level
/// scoping note). A stubbed scoped provider means no Postgres. The production
/// middleware is <b>correct and untouched</b>; this only pins its marker-validation
/// shape for the three paths: no marker (pass-through), live marker (filled), stale
/// marker (cleared — the done-when: a revoked grant clears the marker).
/// </para>
/// </summary>
public class ActingAsMiddlewareTests
{
    private const string Subject = "s1";
    private const string OwnerId = "owner-1";

    // The shared data protection key ring for the harness — the same provider
    // protects the cookie value the middleware then unprotected (a separate
    // provider would have a different key ring and fail to round-trip).
    private static readonly EphemeralDataProtectionProvider Protector = new();

    // ── Pass-through (non-trigger) paths ─────────────────────────────────────

    [Fact]
    public async Task Unauthenticated_PassesThrough()
    {
        var (middleware, context, nextCalled) = Build(authenticated: false, grant: null, cookie: null);

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled[0]);                                        // the downstream handler ran
        Assert.Null(context.RequestServices.GetRequiredService<IActingAsContext>().ActingAsOwnerId);
    }

    [Fact]
    public async Task NoCookie_PassesThroughAsThemself()
    {
        // Authenticated, no acting-as cookie → the helper is themself (the
        // thin-token default, ADR 0308 D9). The context stays null.
        var (middleware, context, nextCalled) = Build(authenticated: true, grant: null, cookie: null);

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled[0]);
        Assert.Null(context.RequestServices.GetRequiredService<IActingAsContext>().ActingAsOwnerId);
    }

    // ── The live-marker path (filled) ───────────────────────────────────────

    [Fact]
    public async Task LiveGrant_FillsTheContext()
    {
        // Authenticated + a valid protected cookie + a LIVE grant → the context is
        // filled with the owner's subject id (the helper acts for that managed account).
        var (middleware, context, nextCalled) = Build(authenticated: true, grant: MakeGrant(), cookie: Protect(OwnerId));

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled[0]);
        Assert.Equal(OwnerId, context.RequestServices.GetRequiredService<IActingAsContext>().ActingAsOwnerId);
    }

    // ── The stale-marker path (cleared — the done-when) ─────────────────────

    [Fact]
    public async Task RevokedGrant_ClearsTheMarker()
    {
        // Authenticated + a valid protected cookie, but the grant is REVOKED (null
        // from GetActiveGrantForOwnerAsync) → the marker is cleared, not honored.
        // This is the done-when: "tests: revoked grant clears the marker."
        var (middleware, context, nextCalled) = Build(authenticated: true, grant: null, cookie: Protect(OwnerId));

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled[0]);                                          // the downstream handler still runs
        Assert.Null(context.RequestServices.GetRequiredService<IActingAsContext>().ActingAsOwnerId);
        // The stale cookie is cleared on the response (the marker is never trusted as standing).
        Assert.True(context.Response.Headers.ContainsKey("Set-Cookie"));
    }

    [Fact]
    public async Task TamperedCookie_TreatedAsAbsent()
    {
        // A cookie value that cannot be unprotected (tampered / wrong key ring) is
        // treated as absent — the helper is themself (fail-closed to "no switch",
        // never to a trusted standing).
        var (middleware, context, nextCalled) = Build(authenticated: true, grant: MakeGrant(), cookie: "not-a-valid-protected-value");

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled[0]);
        Assert.Null(context.RequestServices.GetRequiredService<IActingAsContext>().ActingAsOwnerId);
    }

    // ── Harness ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Build the middleware over a <see cref="DefaultHttpContext"/>. When
    /// <paramref name="authenticated"/> the principal carries the
    /// <see cref="Kumunita.Core.Identity.ClaimTypes.Subject"/> claim; otherwise it
    /// is an unauthenticated identity. <paramref name="grant"/> is what the stubbed
    /// <see cref="IUserInfoService.GetActiveGrantForOwnerAsync(string, string)"/>
    /// returns (null = the stale / revoked shape). <paramref name="cookie"/> is the
    /// raw cookie value (null = no cookie).
    /// </summary>
    private static (ActingAsMiddleware middleware, HttpContext context, bool[] nextCalled) Build(
        bool authenticated, DelegationGrant? grant, string? cookie)
    {
        var context = new DefaultHttpContext();
        context.User = authenticated
            ? new ClaimsPrincipal(new ClaimsIdentity(
                  new[] { new Claim(Kumunita.Core.Identity.ClaimTypes.Subject, Subject) }, "test"))
            : new ClaimsPrincipal(new ClaimsIdentity("anon"));   // IsAuthenticated == false

        if (cookie is not null)
        {
            context.Request.Headers["Cookie"] = $"{ActingAsCookie.Name}={cookie}";
        }

        var userInfo = Substitute.For<IUserInfoService>();
        userInfo.GetActiveGrantForOwnerAsync(Arg.Any<string>(), Arg.Any<string?>())
            .Returns(Task.FromResult(grant));

        // A real (ephemeral) data protection provider so Protect/Unprotect round-trips
        // within the test (the same key ring the production app uses per process).
        var protector = Protector;

        var services = new ServiceCollection()
            .AddSingleton<IUserInfoService>(userInfo)
            .AddSingleton<IActingAsContext, ActingAsContext>()
            .AddSingleton<IDataProtectionProvider>(protector)
            .BuildServiceProvider();
        context.RequestServices = services;

        // A reference-type holder (not a captured local) so the assertion reads the
        // value AFTER InvokeAsync ran, not the value captured at Build time.
        var nextCalled = new bool[1];
        var middleware = new ActingAsMiddleware(ctx =>
        {
            nextCalled[0] = true;    // the downstream "handler"
            ctx.Response.StatusCode = 200;
            return Task.CompletedTask;
        });

        return (middleware, context, nextCalled);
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

    /// <summary>
    /// Protects <paramref name="ownerId"/> under the acting-as purpose (the same
    /// shape the controller's SetCookie does — the cookie value is never carried
    /// plaintext).
    /// </summary>
    private static string Protect(string ownerId) =>
        Protector
            .CreateProtector(ActingAsCookie.Purpose)
            .Protect(ownerId);
}