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
public sealed record BylineModel(string DisplayName, string SubjectId, RenderFragment WhenHtml);