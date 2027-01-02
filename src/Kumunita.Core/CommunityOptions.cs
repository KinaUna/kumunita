namespace Kumunita.Core;

/// <summary>
/// Per-instance community identity. Same image everywhere, different config
/// (ADR 0002); in production the values come from <c>Community__*</c>
/// environment variables (OPS.md).
/// </summary>
public sealed class CommunityOptions
{
    public const string SectionName = "Community";

    /// <summary>Display name shown to residents (e.g. "Maplewood Residents").</summary>
    public string Name { get; set; } = "Kumunita";

    /// <summary>Contact shown in the footer / reports.</summary>
    public string? SupportEmail { get; set; }

    /// <summary>
    /// The security.txt <c>Expires</c> field (round 7 / KD1, 2027-01-01):
    /// the operator-renewed expiry, served as RFC 3339 UTC via
    /// <see cref="SecurityTxtExpiry.Format"/>. Unset (null) → the served value
    /// is already stale, the start of the current UTC day (KD2, Per, revised
    /// 2027-01-02; RFC 9116 §2.5.5 requires the field to be present); the K02
    /// <c>securitytxt-expires-unset</c> admin warning is the nudge to set it.
    /// </summary>
    public DateTimeOffset? SecurityTxtExpires { get; set; }
}
