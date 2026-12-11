using Kumunita.Core.Authorization;

namespace Kumunita.Web.Security;

/// <summary>
/// The per-request "acting as" context (ADR 0308 D9): the managed account the
/// signed-in helper is currently acting for. The DI registration in
/// <c>Program.cs</c> binds it as a <b>scoped</b> service — one instance per
/// request — so <see cref="ActingAsMiddleware"/> can fill it (and
/// <see cref="ActingAsController"/> can set it on a switch) without the
/// captive-dependency pitfall the singleton <see cref="NoActingAsContext"/>
/// default would otherwise create. The grant is re-resolved from the live rows
/// on every request (invariant C-4), so this value is never trusted as
/// standing — a revoked grant refuses on the very next request.
/// </summary>
public sealed class ActingAsContext : IActingAsContext
{
    /// <inheritdoc />
    public string? ActingAsOwnerId { get; set; }

    /// <inheritdoc />
    public void SetActingAs(string? ownerId) => ActingAsOwnerId = ownerId;
}