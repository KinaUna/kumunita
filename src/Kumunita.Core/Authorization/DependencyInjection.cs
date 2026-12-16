using Kumunita.Core.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Kumunita.Core;

/// <summary>
/// C10 (IMPROVE-CODE) — the <c>Authorization</c> bounded context's DI
/// registration, extracted from the Core composition root along the <b>module
/// self-registration</b> seam (FACES: <i>Adaptive</i>). Composed by
/// <see cref="ServiceCollectionExtensions.AddKumunitaCore"/>. The frozen
/// ADR 0006-D read-decision path — "may this actor see that resource?" is
/// resolved per request (thin token, fat authorization), never an identity
/// claim. The <c>AuditPurgeOptions</c> is the OPS §8 §6.4 per-instance purge
/// tiering (config, not improvised).
/// </summary>
public static class AuthorizationModule
{
    /// <summary>
    /// Registers the <c>Authorization</c> bounded context's domain service.
    /// Named <c>AddKumunitaAuthorization</c> (not <c>AddAuthorization</c>) to
    /// avoid colliding with ASP.NET's <c>PolicyServiceCollectionExtensions
    /// .AddAuthorization</c> — both live in <c>Kumunita.Core</c>'s import scope
    /// at the host call site (Program.cs), so the framework method must remain
    /// unambiguous there.
    /// </summary>
    public static IServiceCollection AddKumunitaAuthorization(this IServiceCollection services)
    {
        services.AddTransient<IAuthorizationService, AuthorizationService>();

        // ADR 0308 D9 — the acting-as context's default is **no switch** (the
        // helper is themself and holds **no** delegated standing: no acting-as
        // marker ⇒ no grant). The Web unit that follows owns the cookie-backed
        // per-request instance (the middleware replaces this registration);
        // the default keeps every non-acting request on the no-marker posture.
        services.AddSingleton<IActingAsContext, NoActingAsContext>();

        // IMPROVE-SOCIETY fix round (ADR 0308 D3/D4/D9) — the one
        // shared acting-as authorship seam: resolves the acting-as author pair
        // and enforces the live grant's scope via CanActForAsync. Scoped: it
        // reads the request-scoped IActingAsContext marker per resolution
        // (invariant C-4: the grant is re-resolved from the live rows on every
        // call). No lane consumes it yet — the write lanes are migrated through
        // it lane by lane.
        services.AddScoped<IActingAuthorship, ActingAuthorship>();

        // Step-7 (M1 plan §6.4): the AuditPurge tiering is per-instance
        // config, not improvised (§5: "the purge decision ... is set in the
        // job's config").
        services.AddOptions<Authorization.AuditPurgeOptions>();

        return services;
    }
}
