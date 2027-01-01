namespace Kumunita.Core;

/// <summary>
/// The pure shaper for security.txt's <c>Expires</c> field (round 7 / KD1,
/// 2027-01-01). The operator renews the configured date-time
/// (<see cref="CommunityOptions.SecurityTxtExpires"/>); this turns it into the
/// served value — **RFC 3339 UTC** (<c>yyyy-MM-ddTHH:mm:ssZ</c>).
/// <para>
/// RFC 9116 §2.5.5 (the <c>Expires</c> field) names the requirement level:
/// its ABNF <c>date-time = year 2DIGIT "-" 2DIGIT "-" 2DIGIT "T" time hour
/// minute [second] [fraction] offset</c> makes the RFC 3339 date-time shape a
/// <b>MUST</b> (the syntax is normative — a bare <c>yyyy-MM-dd</c> date is not
/// it); the field's own presence is optional (its absence means "no expiry
/// promised" — the honest signal). KD2 (Per, 2027-01-01): when the operator
/// has not configured an expiry, the field is **omitted entirely** — the K02
/// <c>securitytxt-expires-unset</c> admin warning is the compensating control.
/// </para>
/// </summary>
public static class SecurityTxtExpiry
{
    /// <summary>
    /// The served <c>Expires</c> value for the configured expiry, as RFC 3339
    /// UTC (<c>yyyy-MM-ddTHH:mm:ssZ</c> — RFC 9116 §2.5.5, MUST). Returns
    /// <c>null</c> when unset (KD2: the field is omitted from the served file —
    /// the operator's K02 <c>-unset</c> warning is the nudge to configure it).
    /// </summary>
    public static string? Format(DateTimeOffset? configured)
    {
        // KD2 (decided by Per 2027-01-01): unset → the field is omitted
        // entirely (null). No fabricated expiry — an absent Expires is the
        // honest signal RFC 9116 intends when the operator never set one.
        if (configured is null)
            return null;

        // RFC 3339 UTC — the configured instant shifted to Z.
        return configured.Value.ToUniversalTime().ToString(
            "yyyy-MM-ddTHH:mm:ss'Z'", System.Globalization.CultureInfo.InvariantCulture);
    }
}