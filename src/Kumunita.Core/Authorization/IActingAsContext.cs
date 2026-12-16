namespace Kumunita.Core.Authorization;

/// <summary>
/// The request-scoped "acting as" context (ADR 0308 D9): the managed account a
/// helper is currently acting for, <b>never</b> an identity claim (the
/// thin-token invariant, ADR 0001 §B). Default <c>null</c> — no switch: the
/// helper is themself and holds **no** delegated standing (**no acting-as
/// marker ⇒ no grant**; the pre-lane always-on grant read is removed, not kept
/// as a fallback).
/// <para>
/// The <b>value</b> is the managed account's subject id (the grant's
/// <c>OwnerId</c>). The Web unit that follows this resolution owns the
/// data-protected cookie + the middleware that fills it; this seam is the
/// resolution side's read of it (invariant C-4: the grant is re-resolved from
/// the live rows on every decision, so a revoked grant refuses on the very
/// next call — the cookie is never trusted as standing).
/// </para>
/// </summary>
public interface IActingAsContext
{
    /// <summary>The managed account the helper acts for; null when no switch is set.</summary>
    string? ActingAsOwnerId { get; }

    /// <summary>
    /// Sets the acting-as marker for the current request (the Web lane's write —
    /// the switch-on / switch-clear POST lanes call this). The grant is re-resolved
    /// from the live rows on every request (invariant C-4), so this value is never
    /// trusted as standing — a revoked grant refuses on the very next call.
    /// </summary>
    void SetActingAs(string? ownerId);
}

/// <summary>
/// The no-switch default (ADR 0308 D9): no acting-as marker. The DI
/// registration binds this as the default <see cref="IActingAsContext"/>; the
/// Web unit replaces it per request with the cookie-backed instance (I37).
/// </summary>
public sealed class NoActingAsContext : IActingAsContext
{
    public string? ActingAsOwnerId => null;

    public void SetActingAs(string? ownerId)
    {
        // The no-switch default has no marker to set — the helper is always
        // themself. This is a no-op (the Web unit replaces this registration
        // per request with the cookie-backed instance).
    }
}