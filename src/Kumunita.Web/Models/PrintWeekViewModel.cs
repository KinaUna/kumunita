namespace Kumunita.Web.Models;

/// <summary>
/// The weekly printable sheet's view model (IMPROVE-SOCIETY I24 — the
/// print group, E5 / D5): the coming 7 days of community-visible events +
/// the current community-wide announcements, in one flat shape for
/// <c>GET /print/week?from=</c>. Deliberately flat — a printed sheet needs
/// the heading, the window line, and the rows; nothing else.
/// <para>
/// The <see cref="Row"/> items carry **pre-resolved display strings**: the
/// titles/bodies are swapped to a user-added translation row in the
/// community default language when one exists (the ADR 0029 / 0022 floor —
/// the authored-in text is kept when no row exists), and the instants are
/// formatted **server-side** (the ADR 0019 / 0020 effective zone + format —
/// a printed page must never depend on the viewer's browser or on JS, so
/// the <c>kw-dt</c> client path is intentionally not used here; the choice
/// is noted in the commit message).
/// </para>
/// </summary>
public sealed class PrintWeekViewModel
{
    /// <summary>The page heading (resolved in the community default language).</summary>
    public string Heading { get; init; } = string.Empty;

    /// <summary>The resolved window line — the 7-day span in the community's date format.</summary>
    public string WindowText { get; init; } = string.Empty;

    /// <summary>The community default language code the sheet is rendered in (the <c>lang</c> floor for the row bodies).</summary>
    public string SheetLang { get; init; } = string.Empty;

    /// <summary>The resolved events section heading ("Events" in the sheet language; the view carries no conditional logic).</summary>
    public string EventsHeading { get; init; } = "Events";

    /// <summary>The resolved announcements section heading ("Announcements" in the sheet language).</summary>
    public string AnnouncementsHeading { get; init; } = "Announcements";

    /// <summary>The resolved empty-sheet line ("Nothing scheduled this week." in the sheet language).</summary>
    public string EmptyText { get; init; } = "Nothing scheduled this week.";

    /// <summary>The coming-7-days events (ordered by start — the read seam's order).</summary>
    public IReadOnlyList<Row> Events { get; init; } = [];

    /// <summary>The current community-wide announcements (the read seam's order — newest first).</summary>
    public IReadOnlyList<Row> Announcements { get; init; } = [];

    /// <summary>
    /// One row on the sheet: a community-visible event or a community-wide
    /// announcement. Both lanes project onto the same flat shape — the sheet
    /// is read-only, and the two kinds differ only in the optional
    /// <see cref="WhenText"/> / <see cref="WhereText"/> lines.
    /// </summary>
    public sealed class Row
    {
        /// <summary>The row's title (translated into the sheet language when a row exists; else the authored-in text).</summary>
        public string Title { get; init; } = string.Empty;

        /// <summary>The row's body, Markdown (translated the same way).</summary>
        public string Body { get; init; } = string.Empty;

        /// <summary>The body's authored-in language code (ADR 0018) — drives the row's <c>lang</c>/<c>dir</c> attributes; blank renders none.</summary>
        public string BodyLang { get; init; } = string.Empty;

        /// <summary>The detail page's href (the on-paper back link; hidden on paper by the print stylesheet).</summary>
        public string Href { get; init; } = "/";

        /// <summary>The resolved date/time line (events only — the effective zone + format, server-side; null on the announcement lane).</summary>
        public string? WhenText { get; init; }

        /// <summary>The place line (events only; null on the announcement lane).</summary>
        public string? WhereText { get; init; }
    }
}