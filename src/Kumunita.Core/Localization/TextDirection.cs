namespace Kumunita.Core.Localization;

/// <summary>
/// The writing direction of a language — the <c>dir</c> attribute value
/// (IMPROVE-SOCIETY I02, the plan's D6 "plumbing now, CSS later"). The single
/// source of truth for "which direction is this language written in" that the
/// <c>&lt;html dir&gt;</c> wiring (I03) and the content <c>lang</c>/<c>dir</c>
/// batches (I04–I07) all call.
///
/// <para>
/// The RTL set is a **closed** list of primary subtags (the plan names the ten
/// codes; the test in <c>TextDirectionTests</c> pins it — do not add
/// "reasonable" extras such as script aliases). Only the **primary** subtag
/// counts: <c>ar-EG</c> and <c>ar-XA</c> are <c>rtl</c>, <c>en-GB</c> is
/// <c>ltr</c>. Matching is case-insensitive (<c>AR</c> == <c>ar</c>). A
/// <c>null</c>, empty, or otherwise malformed code is fail-safe to
/// <see cref="Ltr"/> — LTR is the platform default, and a bad code must never
/// throw and must never flip direction.
/// </para>
/// </summary>
public static class TextDirection
{
    /// <summary>The left-to-right <c>dir</c> value — the platform default.</summary>
    public const string Ltr = "ltr";

    /// <summary>The right-to-left <c>dir</c> value.</summary>
    public const string Rtl = "rtl";

    /// <summary>
    /// The closed RTL list (primary subtags, case-insensitive): the ten codes
    /// the plan names. <c>ckb</c> is a script-flavoured code that is a primary
    /// subtag here — it is in the closed list as written.
    /// </summary>
    private static readonly HashSet<string> RtlCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        "ar", "he", "fa", "ur", "ps", "sd", "ug", "yi", "dv", "ckb",
    };

    /// <summary>
    /// The <c>dir</c> value for a BCP-47 language tag: <see cref="Rtl"/> if the
    /// tag's primary subtag is in the closed RTL list, else <see cref="Ltr"/>
    /// (region/script subtags ignored; fail-safe LTR for a bad or missing
    /// code — never throws).
    /// </summary>
    public static string For(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return Ltr;
        }

        // Primary subtag only: the part before the first '-' (Bare 'ar' has none).
        string primary = code.Split('-', 2)[0];
        return RtlCodes.Contains(primary) ? Rtl : Ltr;
    }
}
