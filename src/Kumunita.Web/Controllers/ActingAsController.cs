using Kumunita.Core.Authorization;
using Kumunita.Core.Identity;
using Kumunita.Core.UserInfo;
using Kumunita.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;

namespace Kumunita.Web.Controllers;

/// <summary>
/// The Web "acting as" switch (ADR 0308 D9): the two POST lanes that set / clear
/// the data-protected <c>kumunita.acting-as</c> cookie marker (the thin-token
/// invariant, ADR 0001 §B — never an Identity claim). A thin HTTP layer
/// (ADR 0006-D: routes + authz + shape): the grant validation lives in the
/// <see cref="IUserInfoService"/> seam + <see cref="ActingAsMiddleware"/>, the
/// audit row in <see cref="IUserInfoService.RecordActingAsSwitchAsync"/>.
/// <list type="bullet">
/// <item><c>POST /acting-as/{ownerId}</c> — switch <b>into</b> the managed
/// account <paramref name="ownerId"/>. Validates the helper holds a live grant
/// owned by that account (<see cref="IUserInfoService.GetActiveGrantForOwnerAsync"/>);
/// stale / absent → 404 (non-leaky — no grant means no standing to name). Sets the
/// protected cookie, fills the per-request <see cref="IActingAsContext"/>, and
/// appends one <c>delegation.switch-on</c> audit row.</item>
/// <item><c>POST /acting-as/clear</c> — switch <b>back</b> to themself. Clears the
/// cookie, clears the context, and appends one <c>delegation.switch-clear</c> audit
/// row. Idempotent — clearing with no marker still writes the audit row (the
/// helper explicitly returned to being themself).</item>
/// </list>
/// <para>
/// Both lanes are covered by the global <c>AutoValidateAntiforgeryTokenAttribute</c>
/// (POST actions require an antiforgery token) and gated by
/// <see cref="AuthorizeAttribute"/> (a convenience pre-gate — the grant validation
/// is the real gate; the marker is validated every request by the middleware, so a
/// revoked grant refuses on the very next call, invariant C-4).
/// </para>
/// </summary>
[Authorize]
[Route("acting-as")]
public sealed class ActingAsController(
    IUserInfoService userInfo,
    IActingAsContext actingAs) : Controller
{
    /// <summary>
    /// Switch <b>into</b> the managed account <paramref name="ownerId"/>: validates
    /// the caller holds a live grant owned by that account, then sets the
    /// data-protected marker cookie + the per-request context and audits the
    /// switch-on.
    /// <returns>200 on success; 404 when the caller holds no live grant owned by
    /// <paramref name="ownerId"/> (non-leaky — no grant means no standing to
    /// name). When <paramref name="returnUrl"/> is a local url, a Redirect back
    /// to it instead (the house nav-form idiom — the persistent banner then
    /// renders on the return trip).</returns>
    /// <exception cref="InvalidOperationException">when the caller has no subject
    /// id (an authenticated principal always does; this is a fail-closed guard).</exception>
    [HttpPost("{ownerId}")]
    public async Task<IActionResult> SwitchOn(string ownerId, string? returnUrl = null)
    {
        var helperId = KumunitaPrincipal.SubjectId(User);
        if (string.IsNullOrWhiteSpace(helperId))
        {
            // An authenticated principal always carries a subject id — this is a
            // fail-closed guard, not a reachable path.
            throw new InvalidOperationException("Authenticated principal has no subject id.");
        }

        // Validate the switch against a LIVE grant (invariant C-4 — the grant is
        // re-resolved from the live rows, so a revoked grant refuses here).
        var grant = await userInfo.GetActiveGrantForOwnerAsync(helperId, ownerId);
        if (grant is null)
        {
            // No live grant owned by this account → the caller has no standing to
            // name it. Non-leaky 404 (the "operator has no standing" gate shape —
            // no AccessAudit row, no information leak).
            return NotFound();
        }

        // The switch is live: set the protected marker cookie + the per-request
        // context, and audit the switch-on (audit-by-default — one row per switch).
        SetCookie(helperId, ownerId);
        actingAs.SetActingAs(ownerId);
        await userInfo.RecordActingAsSwitchAsync(helperId, ownerId, "delegation.switch-on");

        // The account-menu form supplies a returnUrl (the house /theme /language
        // idiom) so the switch-back + the persistent banner render on the
        // return trip; a returnUrl-less caller (the API-style 200 contract, the
        // I37 tested shape) still gets Ok().
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);
        return Ok();
    }

    /// <summary>
    /// Switch <b>back</b> to themself: clears the data-protected marker cookie +
    /// the per-request context and audits the switch-clear. Idempotent — clearing
    /// with no marker still writes the audit row (the helper explicitly returned to
    /// being themself). When <paramref name="returnUrl"/> is a local url, a
    /// Redirect back to it instead (the house nav-form idiom); a returnUrl-less
    /// caller keeps the Ok() 200 contract.
    /// </summary>
    [HttpPost("clear")]
    public async Task<IActionResult> SwitchClear(string? returnUrl = null)
    {
        var helperId = KumunitaPrincipal.SubjectId(User);
        if (string.IsNullOrWhiteSpace(helperId))
        {
            throw new InvalidOperationException("Authenticated principal has no subject id.");
        }

        // Clear the marker + the per-request context (the helper is themself again).
        ClearCookie();
        actingAs.SetActingAs(null);

        // Audit the switch-clear (audit-by-default — one row per switch). The
        // ownerId is null (the helper returned to being themself — there is no
        // managed account to name).
        await userInfo.RecordActingAsSwitchAsync(helperId, null, "delegation.switch-clear");

        // The banner's "switch back" form supplies a returnUrl (the house /theme
        // /language idiom) so the banner disappears on the return trip; a
        // returnUrl-less caller (the API-style 200 contract) still gets Ok().
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);
        return Ok();
    }

    /// <summary>
    /// Sets the data-protected <c>kumunita.acting-as</c> cookie carrying the
    /// managed account's subject id (the value is never carried plaintext — the
    /// thin-token invariant). The protection purpose is
    /// <see cref="ActingAsCookie.Purpose"/>.
    /// </summary>
    private void SetCookie(string helperId, string ownerId)
    {
        var protector = HttpContext.RequestServices
            .GetRequiredService<Microsoft.AspNetCore.DataProtection.IDataProtectionProvider>()
            .CreateProtector(ActingAsCookie.Purpose);
        var protectedValue = protector.Protect(ownerId);
        Response.Cookies.Append(ActingAsCookie.Name, protectedValue, ActingAsCookie.Options);
    }

    /// <summary>
    /// Clears the <c>kumunita.acting-as</c> cookie (the switch-back lane). The
    /// options match the append (HttpOnly / SameSite=Lax / IsEssential) so the
    /// cookie is removed under the same posture it was set.
    /// </summary>
    private void ClearCookie()
    {
        Response.Cookies.Delete(ActingAsCookie.Name);
    }
}