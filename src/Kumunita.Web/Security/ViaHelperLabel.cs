namespace Kumunita.Web.Security;

/// <summary>
/// IMPROVE-SOCIETY I47 (ADR 0308 D4) — the "· via {helper}" render-contract
/// helper: decides **whether** the managed-account helper acted for the
/// author (the <c>ActedById</c> ≠ author check). The label's shape when the
/// helper's profile row cannot be resolved is decided by the
/// <c>_ViaHelper</c> partial: no profile means no label (G09a / GD4) — the
/// raw subject id is never rendered.
/// <para>
/// Presentation only — not an identity or authorization input (the same
/// "a read, not a decision" pin as <see cref="AvatarHue"/>). The helper's
/// display name itself is resolved by the <c>_Byline</c> partial's
/// <c>IUserInfoService.GetProfileAsync</c> read (ADR 0308 D4 / plan FD4:
/// the display-name resolution belongs to the partial, not the calling
/// view).
/// </para>
/// </summary>
public static class ViaHelperLabel
{
    /// <summary>True when the acting-as owner's subject id
    /// (<paramref name="actedById"/>) records a helper who acted for the
    /// author — non-blank and distinct from the author's own id. The common
    /// path (<c>null</c>/blank, the author is themself, the thin-token
    /// default, ADR 0308 D9) is false: the label renders nothing and the
    /// served markup is byte-identical to the pre-I47 shape.</summary>
    public static bool IsViaHelper(string? actedById, string authorSubjectId)
        => !string.IsNullOrWhiteSpace(actedById)
            && !string.Equals(actedById, authorSubjectId, StringComparison.Ordinal);
}