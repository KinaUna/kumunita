using System.Security.Claims;
using Kumunita.Core.Announcements;
using Kumunita.Core.Authorization;
using Kumunita.Core.Events;
using Kumunita.Core.Identity;
using Kumunita.Core.Query;
using Kumunita.Core.UserInfo;
using Kumunita.Web.Controllers;
using Kumunita.Web.Localization;
using Kumunita.Web.Models;
using Marten;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Xunit;

namespace Kumunita.Web.Tests;

/// <summary>
/// IMPROVE-SOCIETY I22 (E5 / D5) — the printable notice routes
/// (<c>GET /events/{id}/notice</c>, <c>GET /announcements/{id}/notice</c>).
/// The card's "Done when": **a restricted item → 404** — the
/// <see cref="Kumunita.Core.Kiosk.CommunityVisibility"/> predicate IS the
/// access decision (the same one the kiosk-link filter makes); the notice
/// route never leaks whether a hidden item exists (the M35-5 no-leak idiom:
/// absent, denied, grant-restricted, draft, and community-targeted all map to
/// a plain 404).
/// <para>
/// Harness: the NSubstitute direct-construction idiom the sibling controller
/// tests use (<see cref="AnnouncementControllerTests"/>).
/// </para>
/// </summary>
public class NoticeRoutesTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // ── Events ────────────────────────────────────────────────────────────────

    private static NoticeController BuildEventController(
        IEventService events,
        IUserInfoService? userInfo = null,
        string? subjectId = null)
    {
        userInfo ??= Substitute.For<IUserInfoService>();
        var profileSettings = Substitute.For<IProfileSettingsService>();
        var groupService = Substitute.For<IGroupService>();
        var localization = Substitute.For<Kumunita.Core.Localization.ILocalizationService>();
        localization.GetDefaultLanguageCodeAsync().Returns("en");
        localization.GetDefaultTimezoneAsync().Returns("UTC");
        var timezone = new EffectiveTimezoneResolver(userInfo, localization, new HttpContextAccessor());
        var dateFormat = new EffectiveDateFormatResolver(userInfo, localization, new HttpContextAccessor());
        var controller = new NoticeController(events, Substitute.For<IAnnouncementService>(), userInfo, timezone, dateFormat);
        var ctx = new DefaultHttpContext();
        controller.ControllerContext = new ControllerContext { HttpContext = ctx };
        if (subjectId is not null)
            ctx.User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(Kumunita.Core.Identity.ClaimTypes.Subject, subjectId)], authenticationType: "test"));
        return controller;
    }

    /// <summary>The card's 404 proof (events): a grant-restricted audience
    /// (no community / all-residents flag) → a plain 404 on the notice route.</summary>
    [Fact]
    public async Task EventNotice_GrantRestrictedAudience_Returns404()
    {
        var events = Substitute.For<IEventService>();
        events.GetAsync("ev-1", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new Event
            {
                Id = "ev-1", Title = "Secret", Body = "b", AuthorId = "subj-1",
                IsDraft = false, IsDeleted = false,
                Audience = new Audience(AudienceMode.Any, [new AudienceGrant(GrantKind.User, "subj-1")]),
            });

        var controller = BuildEventController(events);
        var result = await controller.Event("ev-1");

        Assert.IsType<NotFoundResult>(result);
    }

    /// <summary>A draft → 404 (the draft clause; the author-only surface never
    /// reaches print).</summary>
    [Fact]
    public async Task EventNotice_Draft_Returns404()
    {
        var events = Substitute.For<IEventService>();
        events.GetAsync("ev-2", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new Event
            {
                Id = "ev-2", Title = "Draft", Body = "b", AuthorId = "subj-1",
                IsDraft = true, IsDeleted = false, Audience = null,
            });

        var controller = BuildEventController(events);
        var result = await controller.Event("ev-2");

        Assert.IsType<NotFoundResult>(result);
    }

    /// <summary>A soft-deleted event → 404.</summary>
    [Fact]
    public async Task EventNotice_Deleted_Returns404()
    {
        var events = Substitute.For<IEventService>();
        events.GetAsync("ev-3", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new Event
            {
                Id = "ev-3", Title = "Gone", Body = "b", AuthorId = "subj-1",
                IsDraft = false, IsDeleted = true, Audience = null,
            });

        var controller = BuildEventController(events);
        var result = await controller.Event("ev-3");

        Assert.IsType<NotFoundResult>(result);
    }

    /// <summary>The service's denial (an <see
    /// cref="System.UnauthorizedAccessException"/>) → a plain 404, never a
    /// 403 tell (the non-leaky split the per-event .ics lane pins).</summary>
    [Fact]
    public async Task EventNotice_ServiceDenies_Returns404NotForbid()
    {
        var events = Substitute.For<IEventService>();
        events.GetAsync("ev-4", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<Task<Event>>(_ => throw new UnauthorizedAccessException("denied"));

        var controller = BuildEventController(events);
        var result = await controller.Event("ev-4");

        Assert.IsType<NotFoundResult>(result);
    }

    /// <summary>The happy path: a community-visible event (null audience —
    /// the frozen public branch) → a rendered notice view.</summary>
    [Fact]
    public async Task EventNotice_CommunityVisible_Returns200View()
    {
        var events = Substitute.For<IEventService>();
        events.GetAsync("ev-5", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new Event
            {
                Id = "ev-5", Title = "Cleanup day", Body = "Bring gloves.",
                AuthorId = "subj-1", Start = new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero),
                End = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero),
                Location = "Park gate", LanguageCode = "en",
                IsDraft = false, IsDeleted = false, Audience = null,
            });

        var controller = BuildEventController(events);
        var result = await controller.Event("ev-5");

        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal("Notice", view.ViewName ?? "Notice"); // the shared Views/Notice/Index view
        var model = Assert.IsType<NoticePageViewModel>(view.Model);
        Assert.Equal("Cleanup day", model.Title);
        Assert.Equal("Park gate", model.WhereText);
    }

    // ── Announcements ─────────────────────────────────────────────────────────

    private static NoticeController BuildAnnouncementController(
        IAnnouncementService announcements,
        string? subjectId = null)
    {
        var userInfo = Substitute.For<IUserInfoService>();
        var profileSettings = Substitute.For<IProfileSettingsService>();
        var localization = Substitute.For<Kumunita.Core.Localization.ILocalizationService>();
        localization.GetDefaultLanguageCodeAsync().Returns("en");
        localization.GetDefaultTimezoneAsync().Returns("UTC");
        var store = Substitute.For<IDocumentStore>();
        var timezone = new EffectiveTimezoneResolver(userInfo, localization, new HttpContextAccessor());
        var dateFormat = new EffectiveDateFormatResolver(userInfo, localization, new HttpContextAccessor());
        // The notice routes live on the NoticeController seam; this helper is
        // the shape the sibling AnnouncementControllerTests use for the
        // announcement read substitute.
        var controller = BuildNoticeForAnnouncement(announcements, userInfo, timezone, dateFormat);
        var ctx = new DefaultHttpContext();
        controller.ControllerContext = new ControllerContext { HttpContext = ctx };
        if (subjectId is not null)
            ctx.User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(Kumunita.Core.Identity.ClaimTypes.Subject, subjectId)], authenticationType: "test"));
        return controller;
    }

    private static NoticeController BuildNoticeForAnnouncement(
        IAnnouncementService announcements,
        IUserInfoService userInfo,
        EffectiveTimezoneResolver timezone,
        EffectiveDateFormatResolver dateFormat)
        => new NoticeController(Substitute.For<IEventService>(), announcements, userInfo, timezone, dateFormat);

    /// <summary>The card's 404 proof (announcements): a community-targeted
    /// row (CommunityId != null) → a plain 404 on the notice route.</summary>
    [Fact]
    public async Task AnnouncementNotice_CommunityTargeted_Returns404()
    {
        var announcements = Substitute.For<IAnnouncementService>();
        announcements.GetAsync("ann-1", Arg.Any<string?>(), Arg.Any<IReadOnlySet<string>>())
            .Returns(new Announcement
            {
                Id = "ann-1", Title = "Targeted", Body = "b", Scope = AnnouncementScope.Community,
                CommunityId = "community-a", AuthorId = "subj-1",
                Created = new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero),
            });

        var controller = BuildAnnouncementController(announcements);
        var result = await controller.Announcement("ann-1");

        Assert.IsType<NotFoundResult>(result);
    }

    /// <summary>A draft announcement → 404.</summary>
    [Fact]
    public async Task AnnouncementNotice_Draft_Returns404()
    {
        var announcements = Substitute.For<IAnnouncementService>();
        announcements.GetAsync("ann-2", Arg.Any<string?>(), Arg.Any<IReadOnlySet<string>>())
            .Returns(new Announcement
            {
                Id = "ann-2", Title = "Draft", Body = "b", Scope = AnnouncementScope.Public,
                CommunityId = null, AuthorId = "subj-1", IsDraft = true,
                Created = new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero),
            });

        var controller = BuildAnnouncementController(announcements);
        var result = await controller.Announcement("ann-2");

        Assert.IsType<NotFoundResult>(result);
    }

    /// <summary>The happy path: a community-wide announcement (CommunityId
    /// null, not draft) → a rendered notice view.</summary>
    [Fact]
    public async Task AnnouncementNotice_CommunityWide_Returns200View()
    {
        var announcements = Substitute.For<IAnnouncementService>();
        announcements.GetAsync("ann-3", Arg.Any<string?>(), Arg.Any<IReadOnlySet<string>>())
            .Returns(new Announcement
            {
                Id = "ann-3", Title = "Scheduled maintenance", Body = "Saturday 02:00–04:00 UTC.",
                Scope = AnnouncementScope.Public, CommunityId = null, AuthorId = "subj-1",
                LanguageCode = "en", Created = new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero),
            });

        var controller = BuildAnnouncementController(announcements);
        var result = await controller.Announcement("ann-3");

        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<NoticePageViewModel>(view.Model);
        Assert.Equal("Scheduled maintenance", model.Title);
        Assert.Null(model.WhereText); // the announcement route carries no place line
    }
}