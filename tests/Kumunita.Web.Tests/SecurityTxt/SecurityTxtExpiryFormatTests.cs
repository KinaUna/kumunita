using Kumunita.Core;
using Xunit;

namespace Kumunita.Web.Tests;

/// <summary>
/// Round 7 / KD1 (2027-01-01) — the pure shaper
/// <see cref="SecurityTxtExpiry"/>, seen through the public seam
/// (<see cref="SecurityTxtExpiry.Format"/>).
/// <para>
/// KD1: security.txt's <c>Expires</c> is a **configured date-time the operator
/// renews** (<see cref="CommunityOptions.SecurityTxtExpires"/>), served as
/// RFC 3339 UTC (<c>yyyy-MM-ddTHH:mm:ssZ</c>). This test pins the format legs:
/// the configured instant is served exactly in RFC 3339 UTC (offset shifted to
/// Z), and a **bare date is rejected** — RFC 9116 §2.5.5's ABNF
/// <c>date-time = year 2DIGIT "-" 2DIGIT "-" 2DIGIT "T" time hour minute
/// [second] [fraction] offset</c> makes the RFC 3339 shape a MUST (the syntax
/// is normative); a <c>yyyy-MM-dd</c> date does not satisfy it, and the format
/// must not accept one.
/// </para>
/// <para>
/// Harness: the direct-call idiom (no TestServer) — the same seam-crossing
/// style as <see cref="SecurityTxtResponseTests"/>.
/// </para>
/// </summary>
public sealed class SecurityTxtExpiryFormatTests
{
    /// <summary>
    /// The configured instant, served exactly as RFC 3339 UTC — the input's
    /// +02:00 offset is shifted to Z (UTC), per RFC 9116 §2.5.5's normative
    /// RFC 3339 date-time syntax (MUST).
    /// </summary>
    [Fact]
    public void Format_ConfiguredOffset_ShiftsToRfc3339Utc()
    {
        var configured = new DateTimeOffset(2027, 6, 15, 12, 0, 0, TimeSpan.FromHours(2));

        var served = SecurityTxtExpiry.Format(configured, Now);

        Assert.Equal("2027-06-15T10:00:00Z", served);
    }

    /// <summary>
    /// A configured UTC instant is served unchanged in shape (still RFC 3339
    /// UTC — RFC 9116 §2.5.5, MUST).
    /// </summary>
    [Fact]
    public void Format_ConfiguredUtc_ServesRfc3339Utc()
    {
        var configured = new DateTimeOffset(2027, 3, 1, 0, 0, 0, TimeSpan.Zero);

        var served = SecurityTxtExpiry.Format(configured, Now);

        Assert.Equal("2027-03-01T00:00:00Z", served);
    }

    /// <summary>
    /// A **bare date is not an RFC 3339 date-time** (RFC 9116 §2.5.5 — the ABNF
    /// requires the <c>T</c>-separated time and offset; the shape is a MUST).
    /// The served <c>Expires</c> value must carry the RFC 3339 date-time shape,
    /// never a bare <c>yyyy-MM-dd</c> date — the round-5 H04 red was exactly
    /// this: serving a bare date as if it were the field's contract.
    /// </summary>
    [Fact]
    public void Format_BareDate_IsRejected()
    {
        var configured = new DateTimeOffset(2027, 6, 15, 12, 0, 0, TimeSpan.Zero);
        var served = SecurityTxtExpiry.Format(configured, Now);

        // The served value must carry the RFC 3339 date-time shape (T + Z),
        // never a bare yyyy-MM-dd date:
        Assert.Matches(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}Z$", served);
    }

    /// <summary>
    /// KD2 (Per, revised 2027-01-02): when the configured expiry is unset, the
    /// served value is **present but already stale** — the start of the
    /// current UTC day. RFC 9116 §2.5.5: the <c>Expires</c> field **MUST**
    /// always be present, so it is never omitted; an expired date tells
    /// researchers not to rely on the file yet, and the K02
    /// <c>securitytxt-expires-unset</c> admin warning tells the operator.
    /// </summary>
    [Fact]
    public void Format_Unset_ServesStartOfTodayUtc()
    {
        // 09:30 on 2 Jan at +01:00 is 08:30 UTC the same day → 00:00Z that day.
        var now = new DateTimeOffset(2027, 1, 2, 9, 30, 0, TimeSpan.FromHours(1));

        var served = SecurityTxtExpiry.Format(null, now);

        Assert.Equal("2027-01-02T00:00:00Z", served);
        // Present and stale: never after now.
        Assert.True(DateTimeOffset.Parse(served) <= now);
    }

    /// <summary>
    /// The UTC day decides, not the local one: 00:30 on 3 Jan at +01:00 is
    /// 23:30 UTC on 2 Jan, so the stale value is the start of 2 Jan UTC.
    /// </summary>
    [Fact]
    public void Format_Unset_UsesTheUtcDay()
    {
        var now = new DateTimeOffset(2027, 1, 3, 0, 30, 0, TimeSpan.FromHours(1));

        Assert.Equal("2027-01-02T00:00:00Z", SecurityTxtExpiry.Format(null, now));
    }

    private static readonly DateTimeOffset Now = new DateTimeOffset(2027, 1, 2, 9, 30, 0, TimeSpan.Zero);
}
