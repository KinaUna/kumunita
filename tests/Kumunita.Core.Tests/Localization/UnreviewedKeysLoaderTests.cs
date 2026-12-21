using System.Text.Json;
using Kumunita.Core.Localization;
using Xunit;

namespace Kumunita.Core.Tests.Localization;

/// <summary>
/// The `_unreviewed.json` bookkeeping files (ADR 0005; the machine-
/// translated baseline's review state): a `_`-prefixed file is not a
/// translation surface, so <see cref="KnownTranslationKeys"/> must skip
/// it — a generated list must never pollute the value maps. The
/// generator itself is `tools/society/unreviewed-keys.py`; its `--check`
/// pins the account-keeping (every `en` key in a language file or in
/// the list).
/// </summary>
public sealed class UnreviewedKeysLoaderTests
{
    [Fact(DisplayName = "Loader skips _-prefixed bookkeeping files: value maps hold only real keys")]
    public void Underscore_Prefixed_Files_Do_Not_Enter_The_Value_Maps()
    {
        // The de/fr/da value maps contain only keys with string values from
        // surface files — no key is the "_unreviewed" bookkeeping name, and
        // no key outside the `en` universe enters a map via a bookkeeping file.
        var universe = new HashSet<string>(KnownTranslationKeys.EnValues.Keys, StringComparer.Ordinal);
        foreach (var dict in new[] { KnownTranslationKeys.DeValues, KnownTranslationKeys.FrValues, KnownTranslationKeys.DaValues })
        {
            Assert.False(dict.ContainsKey("_unreviewed"));
            Assert.All(dict.Keys, key => Assert.True(universe.Contains(key), $"Key '{key}' is outside the en universe."));
        }
        // The `en` map is the universe the lists are generated from.
        Assert.True(KnownTranslationKeys.EnValues.Count > 0);
    }

    [Fact(DisplayName = "Generated lists hold exactly the en universe, sorted ordinally")]
    public void Generated_Lists_Cover_The_En_Universe()
    {
        var root = RepoRoot();
        var universe = new HashSet<string>(KnownTranslationKeys.EnValues.Keys, StringComparer.Ordinal);
        foreach (var lang in new[] { "de", "fr", "da" })
        {
            var path = Path.Combine(root, "src", "Kumunita.Core", "Localization", "Keys", lang, "_unreviewed.json");
            Assert.True(File.Exists(path), $"Missing {path} — run python3 tools/society/unreviewed-keys.py.");
            var listed = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(path))
                ?? throw new InvalidOperationException($"{path} did not deserialize.");
            Assert.Equal(universe.Count, listed.Count);
            Assert.Equal(universe, new HashSet<string>(listed, StringComparer.Ordinal));
            Assert.Equal(listed.OrderBy(k => k, StringComparer.Ordinal), listed);
        }
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Kumunita.slnx")))
            dir = dir.Parent;
        Assert.True(dir is not null, "Could not locate the repo root (Kumunita.slnx).");
        return dir!.FullName;
    }
}
