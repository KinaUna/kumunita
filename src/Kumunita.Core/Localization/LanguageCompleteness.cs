using System.Collections.Generic;

namespace Kumunita.Core.Localization;

/// <summary>
/// The per-language completeness view (ADR 0005 D; M·12 FACES). Which UI keys
/// are present vs. missing for a language — the admin sees the gap a resident
/// would hit via the per-string fallback (M·2) **before** they hit it. The
/// "known" universe of keys is the instance's seeded `en` set (M·9): a key is
/// *missing* for a language iff it has an `en` row but no row in this language.
/// <para>
/// <b>Reviewed.</b> The bundled de/fr/da baselines are machine-translated:
/// a key is <i>reviewed</i> when it is not on the language's
/// `_unreviewed.json` list <b>or</b> a community override row exists — a
/// stored text that differs from the bundled baseline (the resident's own
/// edit through the editor). <see cref="ReviewedPercent"/> is the share of
/// the `en` universe that is reviewed, whole-number percent, 0 when the
/// universe is empty. <see cref="ReviewedCount"/> / <see cref="TotalKeys"/>
/// carry the same reviewed definition as a fraction, so a handful of fixes
/// moves observably on a large universe where the whole-number percent
/// still reads 0.
/// </para>
/// </summary>
public sealed record LanguageCompleteness(
    string LanguageCode,
    IReadOnlyList<string> PresentKeys,
    IReadOnlyList<string> MissingKeys,
    int ReviewedPercent = 0,
    int ReviewedCount = 0,
    int TotalKeys = 0);
