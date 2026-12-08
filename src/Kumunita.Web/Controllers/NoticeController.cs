using Kumunita.Core.Announcements;
using Kumunita.Core.Events;
using Kumunita.Web.Localization;
using Kumunita.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace Kumunita.Web.Controllers;

/// <summary>
/// The printable notice pages (IMPROVE-SOCIETY I22, the print group —
/// E5 / D5 of the plan): one paper page per community-visible item, for a
/// neighbor with no device to read from (the plan card's "one page per
/// item" is a paper-size promise the @media print block delivers).
/// <list type="bullet">
/// <item><c>GET /events/{id}/notice</c> — a community-visible event as one
/// paper page.</item>
/// <item><c>GET /announcements/{id}/notice</c> — a community-wide
/// announcement as one paper page.</item>
/// </list>
/// <para>
/// **The predicate IS the access decision.** Both lanes load the item through
/// its own frozen read seam (the same <c>GetAsync</c> call its detail route
/// makes) and then apply the one pure
/// <see cref="CommunityVisibility"/> predicate the kiosk-link filter applies
/// (the ADR 0302 D4 definition — the same one the kiosk wall uses):
/// <list type="bullet">
/// <item>event: not deleted, not draft, <see cref="Audience"/> passes
/// <see cref="CommunityVisibility.AudienceIsCommunity"/>;</item>
/// <item>announcement: community-wide (<c>CommunityId == null</c>) and not
/// draft.</list>
/// Everything else is a plain <c>NotFound</c> — never a 403 tell (the
/// M35-5 no-leak idiom: the notice route never leaks *whether* the item
/// exists, only whether it is community-visible). A missing item
/// (<see cref="KeyNotFoundException"/>) and a denied read
/// (<see cref="System.UnauthorizedAccessException"/>) both map to
/// <see cref="Controller.NotFound()"/> — the same non-leaky split the
/// per-event <c>.ics</c> lane makes.
/// </para>
/// <para>
/// **No controller split** (the prompt's route rule): the two actions live
/// here, the notice view is the one shared
/// <c>Views/Notice/Index.cshtml</c>, and the "Print notice" links on the two
/// detail pages are plain <c>&lt;a&gt;</c> elements — the print stylesheet
/// (I21, <c>@media print</c> in <c>site.css</c>) hides the chrome and the
/// links themselves on paper.
/// </para>
/// </summary>
public sealed class NoticeController : Controller
{
    private readonly IEventService events;
    private readonly IAnnouncementService announcements;
    private readonly Kumunita.Core.UserInfo.IUserInfoService userInfo;
    private readonly EffectiveTimezoneResolver timezone;
    private readonly EffectiveDateFormatResolver dateFormat;
    public NoticeController(
        IEventService events,
        IAnnouncementService announcements,
        Kumunita.Core.UserInfo.IUserInfoService userInfo,
        EffectiveTimezoneResolver timezone,
        EffectiveDateFormatResolver dateFormat)
    {
        this.events = events;
        this.announcements = announcements;
        this.userInfo = userInfo;
        this.timezone = timezone;
        this.dateFormat = dateFormat;
    }

    // ── GET /events/{id}/notice ───────────────────────────────────────────────

    /// <summary>
    /// The event's printable notice: one paper page (title, date/time in the
    /// community time zone, place, short body) — 404 unless the event is
    /// community-visible (the predicate is the whole access decision).
    /// </summary>
    [HttpGet("/events/{id}/notice")]
    public async Task<IActionResult> Event(string id)
    {
        var actorId = Kumunita.Web.Security.KumunitaPrincipal.SubjectId(User) ?? string.Empty;

        Event ev;
        try
        {
            ev = await events.GetAsync(id, actorId, HttpContext.RequestAborted);
        }
        catch (Exception ex) when (ex is KeyNotFoundException or UnauthorizedAccessException)
        {
            return Hidden(); // absent or denied — the non-leaky split (the .ics lane's shape)
        }

        // The CommunityVisibility predicate IS the access decision — the same
        // one the kiosk-link filter makes (the I20 extraction, verbatim).
        if (ev.IsDeleted || ev.IsDraft
            || !Kumunita.Core.Kiosk.CommunityVisibility.AudienceIsCommunity(ev.Audience))
        {
            return Hidden();
        }

        return await NoticeAsync(ev);
    }

    // ── GET /announcements/{id}/notice ────────────────────────────────────────

    /// <summary>
    /// The announcement's printable notice: one paper page — 404 unless the
    /// announcement is community-wide and not a draft.
    /// </summary>
    [HttpGet("/announcements/{id}/notice")]
    public async Task<IActionResult> Announcement(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return Hidden();

        var actorId = Kumunita.Web.Security.KumunitaPrincipal.SubjectId(User);
        var roles = Kumunita.Web.Security.KumunitaPrincipal.RoleSet(User);

        Announcement? a;
        try
        {
            a = await announcements.GetAsync(id, actorId, roles);
        }
        catch (Exception ex) when (ex is KeyNotFoundException or UnauthorizedAccessException)
        {
            return Hidden(); // absent or denied — the same non-leaky split
        }

        if (a is null || !Kumunita.Core.Kiosk.CommunityVisibility.AnnouncementIsCommunityWide(a.CommunityId) || a.IsDraft)
            return Hidden();

        return await NoticeAsync(a);
    }

    /// <summary>The one non-leaky "no such public page" result — a plain 404
    /// for absent, denied, grant-restricted, draft, and community-targeted
    /// items alike (the M35-5 no-leak idiom: the notice route never reveals
    /// *whether* a hidden item exists, only whether it is community-visible).
    /// One call site per failure shape, one definition — so the controller
    /// reads as "hidden is hidden", not as a pile of status returns.</summary>
    private IActionResult Hidden() => NotFound();

    // ── The one shared notice view ─────────────────────────────────────────────

    private async Task<IActionResult> NoticeAsync(Event ev) => await NoticeCoreAsync(
        Title: ev.Title,
        Body: ev.Body,
        BodyLang: ev.LanguageCode,
        AuthorId: ev.AuthorId,
        Start: ev.Start,
        End: ev.End,
        Location: ev.Location,
        BackHref: $"/events/{ev.Id}",
        QrTargetUrl: $"/events/{ev.Id}",
        SurfaceLabelKey: "events.title");

    private async Task<IActionResult> NoticeAsync(Announcement a) => await NoticeCoreAsync(
        Title: a.Title,
        Body: a.Body,
        BodyLang: a.LanguageCode,
        AuthorId: a.AuthorId,
        Start: a.Created,
        End: null,
        Location: null,
        BackHref: $"/announcements/{a.Id}",
        QrTargetUrl: $"/announcements/{a.Id}",
        SurfaceLabelKey: "announcements.title");

    private async Task<IActionResult> NoticeCoreAsync(
        string Title, string Body, string BodyLang, string AuthorId,
        DateTimeOffset Start, DateTimeOffset? End, string? Location,
        string BackHref, string QrTargetUrl, string SurfaceLabelKey)
    {
        // The author's display name — a *read* lookup (never an access
        // decision; the predicate above is the whole decision). Falls back to
        // the raw subject id (the null-safe shape the detail views use).
        string authorName = AuthorId;
        var profile = await userInfo.GetProfileAsync(AuthorId);
        if (profile?.DisplayName is not null && profile.DisplayName.Length > 0)
            authorName = profile.DisplayName;

        // The time zone + format: the resident's override → the community /
        // platform default → the UTC floor (ADR 0019 / 0020). The notice is
        // print-first, so the instants are resolved **server-side** to strings
        // (the kw-dt TagHelper renders client-timezone-independent text too,
        // but a printed page must never depend on the viewer's browser or on
        // JS — the server-resolved string is what reaches the paper).
        var zone = await timezone.GetAsync();
        var format = await dateFormat.GetAsync();
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        string Wall(DateTimeOffset utc) =>
            (utc.UtcDateTime + zone.GetUtcOffset(utc.UtcDateTime)).ToString(format, inv);

        var model = new NoticePageViewModel
        {
            Title = Title,
            Body = Body,
            BodyLang = BodyLang,
            AuthorDisplayName = authorName,
            WhenText = End is null ? Wall(Start) : Wall(Start) + " – " + Wall(End.Value),
            WhereText = Location,
            BackHref = BackHref,
            QrDataUri = BuildQrDataUri(QrTargetUrl),
            SurfaceLabelKey = SurfaceLabelKey,
        };

        return View(model);
    }

    /// <summary>
    /// Encode the item's detail-route URL as a QR <c>data:image/png</c> URI
    /// (IMPROVE-SOCIETY I23 — the notice page's scan-to-live-page code).
    /// **Encoder choice, resolving the card's open question:** the repo's
    /// MIT QRCoder dependency (already referenced since the MFA pairing QR —
    /// ADR 0174), NOT a hand-rolled BCL encoder. The card leaned BCL-only
    /// (the <c>IcsWriter</c> precedent), but a QR byte-mode encoder is a
    /// materially larger correctness surface than an iCal emitter, and the
    /// dependency already exists — a second encoder would duplicate a solved
    /// problem, not avoid one. The QRCoder 1.8.1 trap is respected: the 2-arg
    /// <c>CreateQrCode(string, ECCLevel)</c> overload auto-selects the smallest
    /// fitting version (the 6-arg form's last parameter FORCES a version —
    /// ADR 0174 D1 errata). ECC level M is the standard default and the right
    /// balance for a phone camera on paper. A failed encode degrades to no
    /// image — the detail-route href is already on the page, so a scan is a
    /// convenience, never the only path.
    /// <para>
    /// **URL shape: absolute** (<c>{scheme}://{host}{path}</c> from the current
    /// request). A relative URL encoded into the QR would depend on the scanner
    /// app's own "current host" — which for a paper sheet posted on a
    /// noticeboard is unknowable; the live page must be reachable from any
    /// phone, so the code carries the origin. The QR is a display convenience
    /// on an already-gated page: this route's predicate already decided
    /// visibility, and a restricted item is a plain 404 before any QR renders —
    /// the QR adds no access surface.
    /// </para>
    /// </summary>
    private string? BuildQrDataUri(string pathAndQuery)
    {
        try
        {
            var request = HttpContext.Request;
            var absolute = $"{request.Scheme}://{request.Host}{pathAndQuery}";
            var qr = new QRCoder.QRCodeGenerator().CreateQrCode(
                absolute,
                QRCoder.QRCodeGenerator.ECCLevel.M);
            var png = new QRCoder.PngByteQRCode(qr).GetGraphic(5);
            return "data:image/png;base64," + Convert.ToBase64String(png);
        }
        catch (Exception)
        {
            return null; // degrade to the on-page detail link (always present)
        }
    }
}