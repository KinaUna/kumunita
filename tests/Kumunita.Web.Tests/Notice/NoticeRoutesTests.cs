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
        var controller = new NoticeController(events, Substitute.For<IAnnouncementService>(), userInfo, timezone, dateFormat, localization);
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
        var controller = BuildNoticeForAnnouncement(announcements, userInfo, timezone, dateFormat, localization);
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
        EffectiveDateFormatResolver dateFormat,
        Kumunita.Core.Localization.ILocalizationService? localization = null)
        => new NoticeController(Substitute.For<IEventService>(), announcements, userInfo, timezone, dateFormat,
            localization ?? Substitute.For<Kumunita.Core.Localization.ILocalizationService>());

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

    // ── I23 — the QR scans to the item's detail route ────────────────────────

    /// <summary>Decode a <c>data:image/png;base64</c> QR payload back to its
    /// text, using the ZXing.Net decoder the test project pulls in as a test-only
    /// reference (the production seam stays on the repo's existing MIT QRCoder
    /// dependency — see the encoder-choice note in the commit). A minimal
    /// in-test round trip: the QR the controller emits must carry exactly the
    /// item's **detail** route URL (<c>/events/{id}</c> /
    /// <c>/announcements/{id}</c>), absolute (scheme + host from the request),
    /// so a phone camera on the paper sheet lands on the live page.</summary>
    private static string DecodeQrDataUri(string dataUri)
    {
        Assert.StartsWith("data:image/png;base64,", dataUri);
        var png = Convert.FromBase64String(dataUri["data:image/png;base64,".Length..]);
        // Decode the PNG the controller emitted (QRCoder's PngByteQRCode) back
        // to its payload: minimal pure-managed PNG reader (IHDR + IDAT inflate +
        // un-filter) so the round trip has no image-library dependency beyond
        // the ZXing decode itself.
        var (width, height, rgb) = DecodePngToRgb(png);
        var result = new ZXing.BarcodeReaderGeneric().Decode(
            rgb, width, height, ZXing.RGBLuminanceSource.BitmapFormat.Unknown);
        Assert.NotNull(result?.Text);
        return result!.Text!;
    }

    /// <summary>A minimal PNG reader for the round-trip test: 8-bit RGB/RGBA or
    /// 1-bit grayscale (what <c>PngByteQRCode.GetGraphic</c> emits — the
    /// 1-bit form's IDAT samples are already unpacked by the un-filter step,
    /// since the stride is bytes), no interlace.</summary>
    private static (int Width, int Height, byte[] Rgb) DecodePngToRgb(byte[] png)
    {
        // Signature check.
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png.Take(4).ToArray());

        int pos = 8;
        int width = 0, height = 0, bitDepth = 0, colorType = 0;
        var idat = new List<byte[]>();
        while (pos + 8 <= png.Length)
        {
            var length = (png[pos] << 24) | (png[pos + 1] << 16) | (png[pos + 2] << 8) | png[pos + 3];
            var type = System.Text.Encoding.ASCII.GetString(png, pos + 4, 4);
            var data = png[(pos + 8)..(pos + 8 + length)];
            if (type == "IHDR")
            {
                width = (data[0] << 24) | (data[1] << 16) | (data[2] << 8) | data[3];
                height = (data[4] << 24) | (data[5] << 16) | (data[6] << 8) | data[7];
                bitDepth = data[8];
                colorType = data[9];
            }
            else if (type == "IDAT")
                idat.Add(data);
            else if (type == "IEND")
                break;
            pos += 12 + length; // length + type + data + CRC
        }

        Assert.True(width > 0 && height > 0);
        // QRCoder's PngByteQRCode emits a 1-bit grayscale PNG (bitDepth 1,
        // colorType 0): the un-filter below works on whole bytes, so the
        // 1-bit rows need no bit unpacking — the sample byte IS the pixel.
        Assert.True((bitDepth == 8 && colorType is 2 or 3 or 6) || (bitDepth == 1 && colorType == 0),
            $"PNG format: bitDepth={bitDepth}, colorType={colorType}");

        // PLTE (palette) for a color-type-3 PNG — QRCoder's PngByteQRCode
        // emits one (1-bit-indexed palette samples expanded by the un-filter).
        var palette = Array.Empty<(byte R, byte G, byte B)>();
        var pltePos = 8;
        while (pltePos + 8 <= png.Length)
        {
            var len = (png[pltePos] << 24) | (png[pltePos + 1] << 16) | (png[pltePos + 2] << 8) | png[pltePos + 3];
            var typ = System.Text.Encoding.ASCII.GetString(png, pltePos + 4, 4);
            if (typ == "PLTE")
            {
                palette = new (byte, byte, byte)[len / 3];
                for (var i = 0; i < palette.Length; i++)
                    palette[i] = (png[pltePos + 8 + i * 3], png[pltePos + 9 + i * 3], png[pltePos + 10 + i * 3]);
                break;
            }
            if (typ == "IEND") break;
            pltePos += 12 + len;
        }

        var compressed = new byte[idat.Sum(d => d.Length)];
        var off = 0;
        foreach (var d in idat) { d.CopyTo(compressed, off); off += d.Length; }
        // Skip the 2-byte zlib header; DeflateStream wants the raw deflate stream.
        using var inflate = new System.IO.Compression.DeflateStream(new MemoryStream(compressed, 2, compressed.Length - 2), System.IO.Compression.CompressionMode.Decompress);
        var rawStride = colorType == 0 && bitDepth == 1 ? width : width * (colorType == 6 ? 4 : colorType == 3 ? 1 : 3);
        var raw = new byte[height * (1 + rawStride)];
        var read = 0;
        while (read < raw.Length)
        {
            var n = inflate.Read(raw, read, raw.Length - read);
            if (n <= 0) break;
            read += n;
        }
        // A 1-bit image's rows are bit-packed: each scanline occupies
        // ceil(width/8) bytes, not width — un-filter on that byte stride, then
        // expand the bits (MSB-first) to pixels below.
        var bitPacked = colorType == 0 && bitDepth == 1;
        if (bitPacked)
            Assert.True(read >= height * (1 + (width + 7) / 8), $"inflated {read} bytes, expected ≥ {height * (1 + (width + 7) / 8)}");
        else
            Assert.Equal(raw.Length, read);

        // Un-filter scanlines (filter types 0-4), producing packed RGB. The
        // filter unit is a whole byte for every form (PNG's filter bytes apply
        // per-sample, and for 1-bit forms each scanline is ceil(width/8) bytes);
        // the 1-bit rows are then bit-expanded below.
        var channels = colorType == 6 ? 4 : (colorType == 3 || bitPacked) ? 1 : 3;
        var stride = channels == 1 ? (bitPacked ? (width + 7) / 8 : width) : width * channels;
        var rgb = new byte[width * height * 3];
        var prev = new byte[stride];
        var cur = new byte[stride];
        for (var y = 0; y < height; y++)
        {
            var filter = raw[y * (stride + 1)];
            Array.Copy(raw, y * (stride + 1) + 1, cur, 0, stride);
            switch (filter)
            {
                case 0: break; // None
                case 1: // Sub
                    for (var i = channels; i < stride; i++) cur[i] += cur[i - channels];
                    break;
                case 2: // Up
                    for (var i = 0; i < stride; i++) cur[i] += prev[i];
                    break;
                case 3: // Average
                    for (var i = 0; i < stride; i++)
                    {
                        var a = i >= channels ? cur[i - channels] : 0;
                        cur[i] += (byte)((a + prev[i]) / 2);
                    }
                    break;
                case 4: // Paeth
                    for (var i = 0; i < stride; i++)
                    {
                        var a = i >= channels ? cur[i - channels] : 0;
                        var b = prev[i];
                        var c = i >= channels ? prev[i - channels] : 0;
                        var p = a + b - c;
                        var pa = Math.Abs(p - a); var pb = Math.Abs(p - b); var pc = Math.Abs(p - c);
                        byte pred = pa <= pb && pa <= pc ? (byte)a : pb <= pc ? (byte)b : (byte)c;
                        cur[i] += pred;
                    }
                    break;
                default: throw new InvalidOperationException($"PNG filter {filter}");
            }
            for (var x = 0; x < width; x++)
            {
                var dst = (y * width + x) * 3;
                byte v;
                if (bitPacked)
                {
                    // 1-bit grayscale: MSB-first bit unpack.
                    v = (byte)((cur[x / 8] >> (7 - (x % 8))) & 1);
                    v = (byte)(v == 0 ? 0 : 255); // white/black module
                }
                else if (channels == 1)
                {
                    // Palette-indexed: PLTE lookup.
                    v = palette[cur[x]].R;
                }
                else
                {
                    var src = x * channels;
                    rgb[dst] = cur[src];
                    rgb[dst + 1] = cur[src + 1];
                    rgb[dst + 2] = cur[src + 2];
                    continue;
                }
                rgb[dst] = v; rgb[dst + 1] = v; rgb[dst + 2] = v;
            }
            (prev, cur) = (cur, prev);
        }
        return (width, height, rgb);
    }

    private static NoticeController BuildControllerWithHost(
        IEventService events, IAnnouncementService announcements, string host)
    {
        var userInfo = Substitute.For<IUserInfoService>();
        var localization = Substitute.For<Kumunita.Core.Localization.ILocalizationService>();
        localization.GetDefaultLanguageCodeAsync().Returns("en");
        localization.GetDefaultTimezoneAsync().Returns("UTC");
        var timezone = new EffectiveTimezoneResolver(userInfo, localization, new HttpContextAccessor());
        var dateFormat = new EffectiveDateFormatResolver(userInfo, localization, new HttpContextAccessor());
        var controller = new NoticeController(events, announcements, userInfo, timezone, dateFormat, localization);
        var ctx = new DefaultHttpContext();
        ctx.Request.Scheme = "https";
        ctx.Request.Host = new HostString(host);
        controller.ControllerContext = new ControllerContext { HttpContext = ctx };
        return controller;
    }

    /// <summary>The card's "Done when": the event notice's QR decodes to the
    /// event's **detail** route URL — not the notice route, absolute (the
    /// origin is unknowable from a paper sheet on a noticeboard).</summary>
    [Fact]
    public async Task EventNotice_QrCarriesTheEventDetailUrl()
    {
        var events = Substitute.For<IEventService>();
        events.GetAsync("ev-qr", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new Event
            {
                Id = "ev-qr", Title = "Cleanup day", Body = "Bring gloves.",
                AuthorId = "subj-1", Start = new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero),
                End = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero),
                Location = "Park gate", LanguageCode = "en",
                IsDraft = false, IsDeleted = false, Audience = null,
            });

        var controller = BuildControllerWithHost(events, Substitute.For<IAnnouncementService>(), "kumunita.example");
        var view = Assert.IsType<ViewResult>(await controller.Event("ev-qr"));
        var model = Assert.IsType<NoticePageViewModel>(view.Model);

        Assert.False(string.IsNullOrEmpty(model.QrDataUri));
        Assert.Equal("https://kumunita.example/events/ev-qr", DecodeQrDataUri(model.QrDataUri!));
    }

    /// <summary>The same proof for the announcement lane: the QR decodes to
    /// the announcement's detail route URL, absolute.</summary>
    [Fact]
    public async Task AnnouncementNotice_QrCarriesTheAnnouncementDetailUrl()
    {
        var announcements = Substitute.For<IAnnouncementService>();
        announcements.GetAsync("ann-qr", Arg.Any<string?>(), Arg.Any<IReadOnlySet<string>>())
            .Returns(new Announcement
            {
                Id = "ann-qr", Title = "Scheduled maintenance", Body = "Saturday 02:00–04:00 UTC.",
                Scope = AnnouncementScope.Public, CommunityId = null, AuthorId = "subj-1",
                LanguageCode = "en", Created = new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero),
            });

        var controller = BuildControllerWithHost(Substitute.For<IEventService>(), announcements, "kumunita.example");
        var view = Assert.IsType<ViewResult>(await controller.Announcement("ann-qr"));
        var model = Assert.IsType<NoticePageViewModel>(view.Model);

        Assert.False(string.IsNullOrEmpty(model.QrDataUri));
        Assert.Equal("https://kumunita.example/announcements/ann-qr", DecodeQrDataUri(model.QrDataUri!));
    }
}