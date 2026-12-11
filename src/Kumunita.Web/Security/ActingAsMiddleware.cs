using Kumunita.Core.Authorization;
using Kumunita.Core.Identity;
using Kumunita.Core.UserInfo;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;

namespace Kumunita.Web.Security;

/// <summary>
/// The Web "acting as" switch gate (ADR 0308 D9 + the thin-token invariant,
/// ADR 0001 §B): the per-request enforcement of the acting-as marker for
/// authenticated principals holding a <c>kumunita.acting-as</c> cookie.
/// <para>
/// <b>The marker is server-side — a data-protected cookie, never an Identity
/// claim.</b> The cookie's value is the <b>owner's subject id</b>, protected
/// through the app's data protection key ring (<see cref="IDataProtectionProvider"/>).
/// It is validated <b>every request</b> against a live grant
/// (<see cref="IUserInfoService.GetActiveGrantForOwnerAsync"/>): stale (revoked /
/// expired / gone) → the marker is cleared, not honored. No switch ⇒ the helper is
/// themself (the default context is none).
/// </para>
/// <para>
/// <b>Registered</b> in <c>Program.cs</c> after <c>UseAuthentication</c> (so the
/// principal is populated) and before <c>UseAuthorization</c>, alongside the other
/// per-request gates. It fills the scoped <see cref="IActingAsContext"/> resolved
/// from <c>RequestServices</c> — the captive-dependency-safe shape (the middleware
/// constructor takes only the <see cref="RequestDelegate"/>).
/// </para>
/// </summary>
public sealed class ActingAsMiddleware
{
    private readonly RequestDelegate _next;

    /// <summary>
    /// Conforms to the documented middleware-class shape: a public constructor
    /// with a parameter of type <see cref="RequestDelegate"/>. Scoped services
    /// (<see cref="IActingAsContext"/>, <see cref="IUserInfoService"/>) are
    /// resolved per request from <see cref="HttpContext.RequestServices"/>, never
    /// constructor-injected (the captive-dependency rule — see
    /// <see cref="RevocationStampMiddleware"/>).
    /// </summary>
    public ActingAsMiddleware(RequestDelegate next)
    {
        _next = next ?? throw new ArgumentNullException(nameof(next));
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // The marker is meaningful only for an authenticated principal — an anon
        // request has no acting-as standing, so it passes through untouched.
        var subject = context.User.FindFirst(Kumunita.Core.Identity.ClaimTypes.Subject)?.Value;
        if (string.IsNullOrWhiteSpace(subject))
        {
            await _next(context);
            return;
        }

        // The acting-as context is a scoped service for this request; the
        // controller (the switch-on / switch-clear POST lane) reads it through the
        // same resolution.
        var actingAs = context.RequestServices.GetRequiredService<IActingAsContext>();

        // Read the marker: the cookie carries the (protected) owner's subject id.
        // An absent / blank / unprotectable cookie means "no switch" — the helper
        // is themself (the thin-token default, ADR 0308 D9).
        string? ownerId = null;
        var raw = context.Request.Cookies.TryGetValue(ActingAsCookie.Name, out var value) ? value : null;
        if (!string.IsNullOrWhiteSpace(raw))
        {
            ownerId = TryUnprotect(context, raw);
        }

        if (string.IsNullOrWhiteSpace(ownerId))
        {
            // No marker (or an unprotectable one) — the helper acts as themself.
            // Ensure the context is cleared so a stale value from a prior request
            // cannot leak (scoped = per-request, so this is belt-and-braces).
            actingAs.SetActingAs(null);
            await _next(context);
            return;
        }

        // The marker is present — validate it against a LIVE grant every request
        // (invariant C-4: the grant is re-resolved from the live rows, so a
        // revoked grant refuses on the very next call). Stale (revoked / expired /
        // gone) → cleared, not honored.
        var grant = await TryGetGrantAsync(context, subject, ownerId);
        if (grant is null)
        {
            // Stale marker — clear it (the cookie is never trusted as standing).
            // The audit row for the clear is NOT written here (the controller's
            // switch-clear lane owns the audit; the middleware only enforces the
            // thin-token invariant — it invents no new authorization surface).
            ClearCookie(context);
            actingAs.SetActingAs(null);
            await _next(context);
            return;
        }

        // Live marker — fill the per-request context so the downstream
        // authorization resolves through the grant (thin-token, fat-authorization).
        actingAs.SetActingAs(ownerId);
        await _next(context);
    }

    /// <summary>
    /// Validates the cookie marker against the live grant rows. Returns the grant
    /// when the helper holds a live, unexpired, unrevoked grant owned by
    /// <paramref name="ownerId"/>; null when no such grant exists (stale → cleared).
    /// </summary>
    private static async Task<DelegationGrant?> TryGetGrantAsync(
        HttpContext context, string helperId, string ownerId)
    {
        var userInfo = context.RequestServices.GetRequiredService<IUserInfoService>();
        return await userInfo.GetActiveGrantForOwnerAsync(helperId, ownerId);
    }

    /// <summary>
    /// Unprotects the cookie value back to the owner's subject id. A blank or
    /// unprotectable value yields null (the marker is treated as absent — fail-closed
    /// to "no switch", never to a trusted standing).
    /// </summary>
    private static string? TryUnprotect(HttpContext context, string protectedValue)
    {
        var protector = context.RequestServices
            .GetRequiredService<IDataProtectionProvider>()
            .CreateProtector(ActingAsCookie.Purpose);
        try
        {
            var unprotected = protector.Unprotect(protectedValue);
            return string.IsNullOrWhiteSpace(unprotected) ? null : unprotected;
        }
        catch (Exception)
        {
            // The value was tampered with, the key ring rotated, or the value is not
            // valid Base64Url — treat as absent (the thin-token invariant: never
            // trust an unprotectable marker). Any cryptographic / format failure
            // here means the marker is not a valid protected value, so it is cleared.
            return null;
        }
    }

    /// <summary>
    /// Clears the acting-as marker cookie on the response (the stale-marker path —
    /// the cookie is never trusted as standing).
    /// </summary>
    private static void ClearCookie(HttpContext context)
    {
        context.Response.Cookies.Delete(ActingAsCookie.Name, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            IsEssential = true
        });
    }
}