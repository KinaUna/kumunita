namespace Kumunita.Web.Models;

/// <summary>
/// The printable notice page's view model (IMPROVE-SOCIETY I22 — the
/// print group, E5 / D5): the one shared shape both notice routes
/// (<c>GET /events/{id}/notice</c>, <c>GET /announcements/{id}/notice</c>)
/// project onto. Deliberately flat: a printed page needs the title, the
/// when/where lines, the short body, and a way back — nothing else.
/// <para>
/// The <see cref="WhenText"/> / <see cref="WhereText"/> strings are resolved
/// **server-side** by <c>NoticeController</c> (the ADR 0019 / 0020 effective
/// zone + format): a printed page must never depend on the viewer's browser
/// or on JS, so the <c>kw-dt</c> client-side rendering path is intentionally
/// not used here (the choice is noted in the commit message).
/// </para>
/// </summary>
public sealed class NoticePageViewModel
{
    /// <summary>The item's title (authored-in, or the viewer's translation when the read seam applied one).</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>The item's Markdown body — rendered to HTML by the view through the one <c>MarkdownRenderer</c>.</summary>
    public string Body { get; init; } = string.Empty;

    /// <summary>The body's authored-in language code (ADR 0018) — drives the <c>lang</c>/<c>dir</c> attributes; blank renders none.</summary>
    public string BodyLang { get; init; } = string.Empty;

    /// <summary>The author's display name (null-safe: falls back to the raw subject id).</summary>
    public string AuthorDisplayName { get; init; } = string.Empty;

    /// <summary>The resolved date/time line (the effective zone + format, server-side).</summary>
    public string WhenText { get; init; } = string.Empty;

    /// <summary>The place line (events only; null on the announcement route).</summary>
    public string? WhereText { get; init; }

    /// <summary>The detail page's href (the "back" link — hidden on paper by the print stylesheet's button/link rules).</summary>
    public string BackHref { get; init; } = "/";

    /// <summary>The surface's label key (events.title / announcements.title) — the page's kind marker.</summary>
    public string SurfaceLabelKey { get; init; } = "events.title";

    /// <summary>
    /// The QR code for the item's **detail** route (<c>/events/{id}</c> /
    /// <c>/announcements/{id}</c>) — a <c>data:image/png</c> URI (IMPROVE-SOCIETY
    /// I23). A display convenience on an already-gated page: the notice route's
    /// CommunityVisibility predicate decided visibility before anything renders;
    /// a restricted item is a plain 404 and never reaches this property. Null
    /// (or an empty encode) degrades to no image — the detail-route href is
    /// already on the page, so a scan is a convenience, never the only path.
    /// </summary>
    public string? QrDataUri { get; init; }
}