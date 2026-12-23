using System.Security.Claims;
using Kumunita.Core.Authorization;

namespace Kumunita.Web.Security;

/// <summary>
/// G07f (IMPROVE-SOCIETY round 3) — the <b>one</b> Web helper that answers
/// "who is the editor for this actor?" while the acting-as marker (ADR 0308
/// D9) is set: while the marker names someone other than the signed-in
/// principal, the standing input is the <b>managed account</b>; otherwise the
/// actor. Batch-1 (posts, group posts, replies) controllers feed their
/// Edit/Delete render flags from here — <b>never a per-controller copy</b>.
/// <para>
/// The decision itself is <b>not</b> re-derived here: the helper delegates to
/// the established <see cref="IActingAuthorship"/> seam (G07a, GD1/GD2) —
/// not acting → the actor (no grant read, no audit row); acting and in
/// scope → the managed account (+ the seam's Allow audit row); acting and
/// out of scope → the seam throws <see cref="UnauthorizedAccessException"/>
/// (the refusal row <see cref="Kumunita.Core.UserInfo.IUserInfoService.CanActForAsync"/>
/// already wrote). What this file adds is the one place the batch-1
/// controllers resolve it, so the render posture ("Edit/Delete appear while
/// acting") has a single source.
/// </para>
/// </summary>
public sealed class EditorSubject(
    IActingAuthorship authorship,
    IActingAsContext? actingAs = null)
{
    // The synchronous For() shape reads the same request-scoped marker the
    // authorship seam resolves through — one instance, one posture.
    private readonly IActingAsContext _actingAs = actingAs ?? new NoActingAsContext();
    /// <summary>
    /// The principal for the current request: the signed-in subject
    /// (<c>Kumunita.Sub</c>, the thin token). Throws
    /// <see cref="ArgumentException"/> for an anonymous principal — the
    /// batch-1 lanes' anonymous shape is the controller's 404/401, and an
    /// editor for "nobody" is a programming error, not a decision.
    /// </summary>
    private static string ActorOf(ClaimsPrincipal principal)
    {
        var actor = KumunitaPrincipal.SubjectId(principal);
        if (string.IsNullOrWhiteSpace(actor))
            throw new ArgumentException("The acting-as editor resolution requires a signed-in principal.", nameof(principal));
        return actor;
    }

    /// <summary>
    /// The synchronous shape — the thin-token default with <b>no</b> grant
    /// enforcement: while the acting-as marker names someone other than the
    /// signed-in principal, the editor is the managed account; otherwise the
    /// actor. Used where the caller only needs the marker posture (no
    /// scope/grant read); the grant-bearing path is
    /// <see cref="ForAsync(ClaimsPrincipal, string, string, CancellationToken)"/>.
    /// </summary>
    // (the marker comes from the constructor-injected IActingAsContext)
    public string For(ClaimsPrincipal principal)
    {
        var actor = ActorOf(principal);
        var marker = _actingAs.ActingAsOwnerId;
        return string.IsNullOrWhiteSpace(marker)
            || string.Equals(marker, actor, StringComparison.Ordinal)
                ? actor
                : marker!;
    }

    /// <summary>
    /// The grant-bearing shape — resolves the <b>editor</b> through the
    /// <see cref="IActingAuthorship.ResolveEditorAsync"/> seam (GD2):
    /// not acting → the actor; acting and in scope → the managed account (the
    /// seam writes the Allow audit row); acting and out of scope → throws
    /// <see cref="UnauthorizedAccessException"/> (the refusal row is
    /// <see cref="Kumunita.Core.UserInfo.IUserInfoService.CanActForAsync"/>'s).
    /// </summary>
    /// <param name="principal">The signed-in principal.</param>
    /// <param name="actionId">The closed helper action id covering the item
    /// (GD1 — the action that created the item covers changing it).</param>
    /// <param name="targetId">The item id (the audit row's target).</param>
    /// <param name="ct">Cancellation.</param>
    public Task<string> ForAsync(
        ClaimsPrincipal principal,
        string actionId,
        string targetId,
        CancellationToken ct = default)
    {
        var actor = ActorOf(principal);
        return authorship.ResolveEditorAsync(actor, actionId, targetId, ct);
    }
}