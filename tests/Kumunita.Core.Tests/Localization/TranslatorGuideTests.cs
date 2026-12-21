using Xunit;

namespace Kumunita.Core.Tests.Localization;

/// <summary>
/// The translator guide's machine-translation section (ADR 0005): every
/// language's `translator.md` tells its readers the UI strings may be
/// machine-translated, names the appointment route, and links the
/// "Needs review" filter — the review loop I17 shipped.
/// </summary>
public sealed class TranslatorGuideTests
{
    [Fact(DisplayName = "Translator guide: machine-translation section + Needs review filter in all four languages")]
    public void Translator_Guide_Covers_Machine_Translation_And_The_Filter()
    {
        var root = RepoRoot();
        var markers = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["en"] = new[] { "machine-translated", "Needs review", "N % reviewed" },
            ["de"] = new[] { "maschinell übersetzt", "Prüfung ausstehend", "N % geprüft" },
            ["fr"] = new[] { "traduite par machine", "À vérifier", "N % vérifiées" },
            ["da"] = new[] { "maskinoversat", "Skal gennemgås", "N % gennemgået" },
        };
        foreach (var (lang, needles) in markers)
        {
            var path = Path.Combine(root, "src", "Kumunita.Core", "Bootstrap", "GuidePages", lang, "translator.md");
            Assert.True(File.Exists(path), $"Missing {path}.");
            var body = File.ReadAllText(path);
            foreach (var needle in needles)
                Assert.Contains(needle, body, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact(DisplayName = "Admin note: docs/guides/translator-appointment.md names the grant and the filter")]
    public void Admin_Note_Names_The_Grant_And_Filter()
    {
        var path = Path.Combine(RepoRoot(), "docs", "guides", "translator-appointment.md");
        Assert.True(File.Exists(path), $"Missing {path}.");
        var body = File.ReadAllText(path);
        Assert.Contains("Translator", body, StringComparison.Ordinal);
        Assert.Contains("Needs review", body, StringComparison.Ordinal);
        Assert.Contains("translator.md", body, StringComparison.Ordinal);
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
