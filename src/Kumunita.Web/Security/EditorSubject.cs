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
/// scope → the managed account; acting and out of scope → the seam throws
/// <see cref="UnauthorizedAccessException"/> (the refusal row
/// <see cref="Kumunita.Core.UserInfo.IUserInfoService.CanActForAsync"/>
/// already wrote).
/// <para>
/// <b>ADR 0308 D1/D2 as proposed — owner confirmation at close:</b>
/// the render / Web pre-gate resolves the editor through the
/// <b>side-effect-free</b> <see cref="IActingAuthorship.ResolveAsync"/>
/// (editor = the pair's AuthorId) — it does <b>not</b> write a
/// <c>delegation.edit</c> Allow row. That row belongs exclusively to the
/// mutation's <see cref="IActingAuthorship.ResolveEditorAsync"/> (GD2:
/// exactly one Allow row per successful change). What this file adds is
/// the one place the batch controllers resolve it, so the render posture
/// ("Edit/Delete appear while acting") has a single source.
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
    /// The render / affordance shape — resolves the <b>editor</b> through
    /// the <see cref="IActingAuthorship.ResolveAsync"/> seam's scope
    /// enforcement, <b>without</b> the audit side effect (ADR 0308 D1
    /// as proposed — owner confirmation at close): not acting → the actor;
    /// acting and in scope → the managed account (editor = the pair's
    /// AuthorId) with <b>no</b> <c>delegation.edit</c> Allow row — that row
    /// is the mutation's <see cref="IActingAuthorship.ResolveEditorAsync"/>'s
    /// alone (GD2); acting and out of scope → throws
    /// <see cref="UnauthorizedAccessException"/> (the refusal row is
    /// <see cref="Kumunita.Core.UserInfo.IUserInfoService.CanActForAsync"/>'s
    /// — the only row).
    /// </summary>
    /// <param name="principal">The signed-in principal.</param>
    /// <param name="actionId">The closed helper action id covering the item
    /// (GD1 — the action that created the item covers changing it).</param>
    /// <param name="targetId">The item id. Retained in the signature so a
    /// render call site cannot drift from a mutation one; the side-effect-free
    /// render path does not use it for an audit row (ADR 0308 D1).</param>
    /// <param name="ct">Cancellation.</param>
    public async Task<string> ForAsync(
        ClaimsPrincipal principal,
        string actionId,
        string targetId,
        CancellationToken ct = default)
    {
        var actor = ActorOf(principal);
        // ADR 0308 D1 as proposed — owner confirmation at close: the
        // render path takes the editor from the scope-enforcing,
        // side-effect-free ResolveAsync (editor = the pair's AuthorId), not
        // from ResolveEditorAsync — the mutation keeps that method as the
        // single owner of the delegation.edit Allow row (GD2).
        var pair = await authorship.ResolveAsync(actor, actionId, ct).ConfigureAwait(false);
        return pair.AuthorId;
    }
}