namespace Kumunita.Core;

/// <summary>
/// The pure shaper for security.txt's <c>Expires</c> field (round 7 / KD1,
/// 2027-01-01). The operator renews the configured date-time
/// (<see cref="CommunityOptions.SecurityTxtExpires"/>); this turns it into the
/// served value — **RFC 3339 UTC** (<c>yyyy-MM-ddTHH:mm:ssZ</c>).
/// <para>
/// RFC 9116 §2.5.5 (the <c>Expires</c> field): the field **MUST always be
/// present and MUST NOT appear more than once**; its value uses the RFC 3339
/// <c>date-time</c> syntax (the ABNF is normative, so a bare <c>yyyy-MM-dd</c>
/// date does not satisfy it); and it is **RECOMMENDED** to be less than a year
/// into the future.
/// </para>
/// <para>
/// KD2 (Per, revised 2027-01-02): when the operator has not configured an
/// expiry, the served value is **already stale** — the start of the current
/// UTC day. The file stays conforming (the field is present) and honestly
/// tells researchers not to rely on it yet; the K02
/// <c>securitytxt-expires-unset</c> admin warning tells the operator. This
/// replaces the 2027-01-01 behaviour (the field omitted), which broke the
/// RFC's MUST.
/// </para>
/// </summary>
public static class SecurityTxtExpiry
{
    /// <summary>
    /// The served <c>Expires</c> value, as RFC 3339 UTC
    /// (<c>yyyy-MM-ddTHH:mm:ssZ</c> — RFC 9116 §2.5.5, MUST). Never null: the
    /// configured instant when set, otherwise the start of <paramref name="now"/>'s
    /// UTC day (KD2 — present but already stale).
    /// </summary>
    public static string Format(DateTimeOffset? configured, DateTimeOffset now)
    {
        var instant = configured?.ToUniversalTime()
            ?? new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero);

        return instant.ToString(
            "yyyy-MM-ddTHH:mm:ss'Z'", System.Globalization.CultureInfo.InvariantCulture);
    }
}
