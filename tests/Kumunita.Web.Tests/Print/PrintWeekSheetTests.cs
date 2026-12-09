using Kumunita.Core.Announcements;
using Kumunita.Core.Authorization;
using Kumunita.Core.Events;
using Kumunita.Core.Identity;
using Kumunita.Core.Query;
using Kumunita.Core.UserInfo;
using Kumunita.Web.Controllers;
using Kumunita.Web.Localization;
using Kumunita.Web.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Xunit;

namespace Kumunita.Web.Tests;

/// <summary>
/// IMPROVE-SOCIETY I24 (E5 / D5) — the weekly printable sheet
/// (<c>GET /print/week?from=</c>): the coming 7 days of community-visible
/// events (<see cref="IEventService.ListInRangeAsync"/>) + the current
/// community-wide announcements (<see cref="IAnnouncementService.ListVisibleAsync"/>),
/// each row filtered by the one pure
/// <see cref="Kumunita.Core.Kiosk.CommunityVisibility"/> predicate (the same
/// one the notice routes make). The card's "Done when": **a private group
/// event is absent**; a community-visible event and a community-wide
/// announcement are present; the sheet renders in the community default
/// language (a user-added translation row in that language swaps the row's
/// title/body — the authored-in text is the floor). No storage — the page is
/// generated per request.
/// <para>
/// Harness: the NSubstitute direct-construction idiom the sibling controller
/// tests use (<see cref="NoticeRoutesTests"/>).
/// </para>
/// </summary>
public class PrintWeekSheetTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static NoticeController BuildController(
        IEventService events,
        IAnnouncementService announcements,
        string defaultLanguage = "en")
    {
        var userInfo = Substitute.For<IUserInfoService>();
        var localization = Substitute.For<Kumunita.Core.Localization.ILocalizationService>();
        localization.GetDefaultLanguageCodeAsync().Returns(defaultLanguage);
        localization.GetDefaultTimezoneAsync().Returns("UTC");
        localization.GetDefaultDateFormatAsync().Returns("yyyy-MM-dd");
        var timezone = new EffectiveTimezoneResolver(userInfo, localization, new HttpContextAccessor());
        var dateFormat = new EffectiveDateFormatResolver(userInfo, localization, new HttpContextAccessor());
        var controller = new NoticeController(events, announcements, userInfo, timezone, dateFormat, localization);
        var ctx = new DefaultHttpContext();
        controller.ControllerContext = new ControllerContext { HttpContext = ctx };
        return controller;
    }

    private static IAnnouncementService EmptyAnnouncements()
    {
        var announcements = Substitute.For<IAnnouncementService>();
        announcements.ListVisibleAsync(Arg.Any<string?>(), Arg.Any<IReadOnlySet<string>>())
            .Returns(Task.FromResult<IReadOnlyList<Announcement>>(Array.Empty<Announcement>()));
        return announcements;
    }

    private static IEventService EmptyEvents()
    {
        var events = Substitute.For<IEventService>();
        events.ListInRangeAsync(Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(),
                Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Event>>(Array.Empty<Event>()));
        return events;
    }

    /// <summary>The card's "Done when": the sheet lists the community-visible
    /// event and the community-wide announcement, and — the predicate's proof
    /// — a private group event is absent. The group event never reaches the
    /// community read seam at all (<c>ListInRangeAsync</c>'s GE·2
    /// <c>GroupId == empty</c> candidate filter), so the substitute models the
    /// seam's contract: the group-channel row is not part of the window
    /// result; the grant-restricted community event IS filtered by the
    /// controller's re-applied predicate.</summary>
    [Fact]
    public async Task Weekly_SheetsCommunityVisibleItems_DropsRestrictedOnes()
    {
        var events = Substitute.For<IEventService>();
        var communityEvent = new Event
        {
            Id = "ev-open", Title = "Cleanup day", Body = "Bring gloves.",
            AuthorId = "subj-1", Start = new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero),
            End = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero),
            Location = "Park gate", LanguageCode = "en",
            IsDraft = false, IsDeleted = false, Audience = null, // the frozen public branch
        };
        // A grant-restricted community event (no community / all-residents flag)
        // — the predicate denies it before it renders.
        var restrictedEvent = new Event
        {
            Id = "ev-restricted", Title = "Secret meetup", Body = "b",
            AuthorId = "subj-1", Start = new DateTimeOffset(2026, 12, 21, 10, 0, 0, TimeSpan.Zero),
            End = new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero),
            Location = null, LanguageCode = "en",
            IsDraft = false, IsDeleted = false,
            Audience = new Audience(AudienceMode.Any, [new AudienceGrant(GrantKind.User, "subj-1")]),
        };
        events.ListInRangeAsync(Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(),
                Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Event>>([communityEvent, restrictedEvent]));
        events.GetEventTranslationsAsync("ev-open")
            .Returns(Task.FromResult<IReadOnlyList<EventTranslation>>(Array.Empty<EventTranslation>()));

        var announcements = Substitute.For<IAnnouncementService>();
        var wide = new Announcement
        {
            Id = "ann-wide", Title = "Scheduled maintenance", Body = "Saturday 02:00–04:00 UTC.",
            Scope = AnnouncementScope.Public, CommunityId = null, AuthorId = "subj-1",
            LanguageCode = "en", Created = new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero),
        };
        var targeted = new Announcement
        {
            Id = "ann-targeted", Title = "Targeted", Body = "b",
            Scope = AnnouncementScope.Community, CommunityId = "community-a", AuthorId = "subj-1",
            LanguageCode = "en", Created = new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero),
        };
        announcements.ListVisibleAsync(Arg.Any<string?>(), Arg.Any<IReadOnlySet<string>>())
            .Returns(Task.FromResult<IReadOnlyList<Announcement>>([wide, targeted]));
        announcements.GetAnnouncementTranslationsAsync("ann-wide")
            .Returns(Task.FromResult<IReadOnlyList<AnnouncementTranslation>>(Array.Empty<AnnouncementTranslation>()));

        var controller = BuildController(events, announcements);
        var view = Assert.IsType<ViewResult>(await controller.Weekly(null, Ct));
        var model = Assert.IsType<PrintWeekViewModel>(view.Model);

        // The card's proof: exactly the community-visible event + the
        // community-wide announcement; the restricted pair is absent.
        Assert.Single(model.Events);
        Assert.Equal("Cleanup day", model.Events[0].Title);
        Assert.Single(model.Announcements);
        Assert.Equal("Scheduled maintenance", model.Announcements[0].Title);
    }

    /// <summary>The card's "Done when": the sheet renders in the community
    /// default language — a user-added translation row in that language swaps
    /// the row's title/body (the ADR 0029 / 0022 floor: the authored-in text
    /// is kept when no row exists or the row's title is blank).</summary>
    [Fact]
    public async Task Weekly_RendersRowsInTheCommunityDefaultLanguage()
    {
        var events = Substitute.For<IEventService>();
        var ev = new Event
        {
            Id = "ev-1", Title = "Cleanup day", Body = "Bring gloves.",
            AuthorId = "subj-1", Start = new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero),
            End = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero),
            Location = "Park gate", LanguageCode = "en",
            IsDraft = false, IsDeleted = false, Audience = null,
        };
        events.ListInRangeAsync(Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(),
                Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Event>>([ev]));
        events.GetEventTranslationsAsync("ev-1")
            .Returns(Task.FromResult<IReadOnlyList<EventTranslation>>([
                new EventTranslation { LanguageCode = "de", Title = "Aufräumtag", Body = "Handschuhe mitbringen.", EventId = "ev-1" },
                new EventTranslation { LanguageCode = "fr", Title = "Journée de nettoyage", Body = "Apportez des gants.", EventId = "ev-1" },
            ]));

        var controller = BuildController(events, EmptyAnnouncements(), defaultLanguage: "de");
        var view = Assert.IsType<ViewResult>(await controller.Weekly(null, Ct));
        var model = Assert.IsType<PrintWeekViewModel>(view.Model);

        // The row speaks the community default language (de), not the viewer's.
        Assert.Equal("de", model.SheetLang);
        Assert.Equal("Aufräumtag", model.Events[0].Title);
        Assert.Equal("Handschuhe mitbringen.", model.Events[0].Body);
        // The authored-in language code rides along untouched (the row's
        // lang/dir attribute source — the swap does not touch it).
        Assert.Equal("en", model.Events[0].BodyLang);
    }

    /// <summary>The ADR 0022 floor: when the community default language has
    /// no translation row, the authored-in text is the sheet's text (never a
    /// blank).</summary>
    [Fact]
    public async Task Weekly_AuthoredInTextIsTheFloorWhenNoRowExists()
    {
        var events = Substitute.For<IEventService>();
        var ev = new Event
        {
            Id = "ev-2", Title = "Cleanup day", Body = "Bring gloves.",
            AuthorId = "subj-1", Start = new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero),
            End = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero),
            Location = "Park gate", LanguageCode = "en",
            IsDraft = false, IsDeleted = false, Audience = null,
        };
        events.ListInRangeAsync(Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(),
                Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Event>>([ev]));
        events.GetEventTranslationsAsync("ev-2")
            .Returns(Task.FromResult<IReadOnlyList<EventTranslation>>(Array.Empty<EventTranslation>()));

        var controller = BuildController(events, EmptyAnnouncements(), defaultLanguage: "fr");
        var view = Assert.IsType<ViewResult>(await controller.Weekly(null, Ct));
        var model = Assert.IsType<PrintWeekViewModel>(view.Model);

        Assert.Equal("fr", model.SheetLang);
        Assert.Equal("Cleanup day", model.Events[0].Title); // the authored-in floor
        Assert.Equal("Bring gloves.", model.Events[0].Body);
    }

    /// <summary>The window: <c>?from=</c> defaults to today (the UTC date
    /// floor) and the sheet covers the coming 7 days — an unparseable value
    /// degrades to today, never a 400 (a printed sheet never errors).</summary>
    [Fact]
    public async Task Weekly_WindowDefaultsToToday_AndClampsToSevenDays()
    {
        var events = EmptyEvents();
        var controller = BuildController(events, EmptyAnnouncements());

        DateTimeOffset? seenStart = null, seenEnd = null;
        events.ListInRangeAsync(Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(),
                Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                seenStart = callInfo.ArgAt<DateTimeOffset>(0);
                seenEnd = callInfo.ArgAt<DateTimeOffset>(1);
                return Task.FromResult<IReadOnlyList<Event>>(Array.Empty<Event>());
            });

        var result = await controller.Weekly(null, Ct);
        Assert.IsType<ViewResult>(result);

        // The default window is [today 00:00 UTC, +7 days) — the date floor,
        // not the current instant.
        var todayUtc = DateTime.UtcNow.Date;
        Assert.NotNull(seenStart);
        Assert.Equal(new DateTimeOffset(todayUtc, TimeSpan.Zero), seenStart!.Value);
        Assert.NotNull(seenEnd);
        Assert.Equal(seenStart!.Value.AddDays(7), seenEnd!.Value);
    }

    /// <summary>An unparseable <c>?from=</c> degrades to today's floor — the
    /// sheet never 400s on a bad query value.</summary>
    [Fact]
    public async Task Weekly_UnparseableFrom_DegradesToToday()
    {
        var events = EmptyEvents();
        var controller = BuildController(events, EmptyAnnouncements());

        DateTimeOffset? seenStart = null;
        events.ListInRangeAsync(Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(),
                Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                seenStart = callInfo.ArgAt<DateTimeOffset>(0);
                return Task.FromResult<IReadOnlyList<Event>>(Array.Empty<Event>());
            });

        Assert.IsType<ViewResult>(await controller.Weekly("not-a-date", Ct));
        Assert.Equal(new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero), seenStart!.Value);
    }

    /// <summary>The window's start is honoured when <c>?from=</c> parses —
    /// the sheet covers the 7 days starting at that date's UTC floor.</summary>
    [Fact]
    public async Task Weekly_ParseableFrom_OpensTheWindowAtThatDate()
    {
        var events = EmptyEvents();
        var controller = BuildController(events, EmptyAnnouncements());

        DateTimeOffset? seenStart = null, seenEnd = null;
        events.ListInRangeAsync(Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(),
                Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                seenStart = callInfo.ArgAt<DateTimeOffset>(0);
                seenEnd = callInfo.ArgAt<DateTimeOffset>(1);
                return Task.FromResult<IReadOnlyList<Event>>(Array.Empty<Event>());
            });

        Assert.IsType<ViewResult>(await controller.Weekly("2026-12-20", Ct));
        Assert.Equal(new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.Zero), seenStart!.Value);
        Assert.Equal(new DateTimeOffset(2026, 12, 27, 0, 0, 0, TimeSpan.Zero), seenEnd!.Value);
    }
}