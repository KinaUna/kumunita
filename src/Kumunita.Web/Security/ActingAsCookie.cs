using Microsoft.AspNetCore.Http;

namespace Kumunita.Web.Security;

/// <summary>
/// The <c>kumunita.acting-as</c> cookie — the server-side "acting as" marker
/// (ADR 0308 D9 + the thin-token invariant, ADR 0001 §B). This is **not** a
/// preference cookie (the <see cref="PaletteCookie"/> / <see cref="ThemeCookie"/>
/// shape): its value is the <b>managed account's subject id</b>, carried
/// <b>data-protected</b> (never an Identity claim — no relational data in the
/// token), and validated <b>every request</b> against a live grant
/// (invariant C-4: a revoked grant refuses on the very next call). This helper
/// is the cookie-name / option constant set; the protect / unprotect /
/// validate logic lives in <see cref="ActingAsMiddleware"/> +
/// <see cref="ActingAsController"/>.
/// </summary>
public static class ActingAsCookie
{
    public const string Name = "kumunita.acting-as";

    /// <summary>
    /// The data-protection purpose the owner's subject id is protected under
    /// (the value is never carried plaintext).
    /// </summary>
    public const string Purpose = "kumunita.acting-as-owner";

    /// <summary>
    /// The cookie options for the marker: <c>HttpOnly</c> (never readable from
    /// script — the marker is a server-side standing signal, not a client
    /// concern), <c>SameSite=Lax</c> (the same posture as the other kumunita
    /// cookies), and <c>IsEssential</c> (it is part of the acting-as standing,
    /// not a casual preference).
    /// </summary>
    public static CookieOptions Options => new()
    {
        HttpOnly = true,
        SameSite = SameSiteMode.Lax,
        IsEssential = true
    };
}