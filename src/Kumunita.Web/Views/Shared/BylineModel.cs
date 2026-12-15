namespace Kumunita.Web.Views.Shared;

using Microsoft.AspNetCore.Components;

/// <summary>
/// The <c>_Byline</c> partial's model (IMPROVE-SOCIETY I44): the author
/// stack the four batch-1 surfaces already rendered inline — the ADR
/// 0185/0186 feed-card header (<c>kw-avatar</c> with the per-resident hue,
/// the name, the <c>when</c> line with its optional "edited" suffix).
/// <para>
/// The caller threads the already-resolved pieces (the display name, the
/// avatar's subject id, the <c>kw-dt</c>-rendered time markup) so the
/// partial stays a pure render — the <c>_PostCardFoot</c> /
/// <c>_Sort</c> idiom: the partial renders the author stack, the calling
/// view owns the layout slot around it.
/// </para>
/// </summary>
/// <param name="DisplayName">The author's display name (the view-model's
/// <c>AuthorDisplayName</c> — a "read, not a decision" display pin).</param>
/// <param name="SubjectId">The author's subject id (the avatar link's
/// target — the audited serving lane <c>GET /profile/avatar/{subjectId}</c>,
/// the same pin as <c>AuthorDisplayName</c>).</param>
/// <param name="WhenHtml">The when-line markup the partial renders inside
/// <c>&lt;span class="when"&gt;</c> — the caller owns the shape (a bare
/// <c>kw-dt</c> on the feeds; <c>kw-dt</c> + the optional "edited" suffix
/// on the detail surfaces). A <see cref="Func{TResult}"/> of the render
/// fragment so the calling view threads its own markup without the partial
/// re-deriving it.</param>
/// <param name="ActedById">The acting-as owner's subject id (ADR 0308 D4 —
/// the ADR 0004 §B.1 additive <c>ActedById</c> field on the authored doc),
/// carried **additively** as a trailing positional (the TD·6 idiom: the
/// shared record is untouched for the existing call sites). The "· via
/// {helper}" label (I47) renders when this is non-blank **and** distinct
/// from <see cref="SubjectId"/> — the managed-account helper acted for the
/// author. <c>null</c>/blank is the common path (the author is themself,
/// the thin-token default, ADR 0308 D9).</param>
/// <param name="HelperDisplayName">The acting-as owner's display name — the
/// label's "{helper}" half, resolved by the calling view (the same
/// <c>GetProfileAsync</c> read idiom as <see cref="DisplayName"/>, the
/// caller owns the lookup; the partial never resolves a name of its own).
/// <c>null</c>/blank when <see cref="ActedById"/> is null/blank; the label
/// renders the raw id as the fallback when the profile row is missing (the
/// <see cref="DisplayName"/> fallback idiom).</param>
public sealed record BylineModel(string DisplayName, string SubjectId, RenderFragment WhenHtml, string? ActedById = null, string? HelperDisplayName = null);