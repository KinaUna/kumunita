using System.Text.Json;

namespace Kumunita.Core.Localization;

/// <summary>
/// The per-language unreviewed-key lists (ADR 0005; the
/// machine-translated baseline's review state). `tools/society/
/// unreviewed-keys.py` writes `Localization/Keys/&lt;lang&gt;/_unreviewed.json`
/// — every key of the `en` universe, sorted — for de/fr/da. The leading
/// underscore marks a bookkeeping file, not a translation surface: the
/// <see cref="KnownTranslationKeys"/> loader skips it.
/// </summary>
public static class UnreviewedKeys
{
    private static readonly Dictionary<string, HashSet<string>> Cache = new(StringComparer.Ordinal);

    /// <summary>
    /// The unreviewed keys for a language, read from the embedded
    /// `_unreviewed.json` bookkeeping file. Empty for `en` (the source
    /// language) and for codes with no list (admin-authored languages).
    /// </summary>
    public static HashSet<string> For(string languageCode)
    {
        if (Cache.TryGetValue(languageCode, out var cached))
            return cached;

        var prefix = "Kumunita.Core.Localization.Keys." + languageCode + "._unreviewed.json";
        var stream = typeof(UnreviewedKeys).Assembly.GetManifestResourceStream(prefix);
        if (stream is null)
        {
            Cache[languageCode] = new HashSet<string>(StringComparer.Ordinal);
            return Cache[languageCode];
        }

        using (stream)
        {
            var keys = JsonSerializer.Deserialize<List<string>>(stream)
                ?? throw new InvalidOperationException($"Unreviewed-key list '{prefix}' failed to deserialize.");
            var set = new HashSet<string>(keys, StringComparer.Ordinal);
            Cache[languageCode] = set;
            return set;
        }
    }
}
