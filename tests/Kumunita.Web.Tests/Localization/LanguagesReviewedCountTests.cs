using System.Text.RegularExpressions;
using Kumunita.Core.Localization;
using Xunit;

namespace Kumunita.Web.Tests.Localization;

/// <summary>
/// The <b>reviewed count</b> on <c>/admin/languages</c> (ADR 0005): the
/// whole-number percent over the full `en` universe still reads `0 %` after
/// a handful of community fixes, so the row also renders the fraction
/// ("{a} of {b} reviewed") from <see cref="LanguageCompleteness.ReviewedCount"/>
/// / <see cref="LanguageCompleteness.TotalKeys"/>. Structural pin (the house
/// idiom — no Razor render harness): the view resolves the
/// <c>languages.reviewed_count</c> template and substitutes the row's
/// count + total, and the closed-set key is present, non-empty, in all
/// four languages. The Core half (the fraction moves on a handful of
/// overrides) is pinned by <c>ReviewedCountTests</c>.
/// </summary>
public sealed class LanguagesReviewedCountTests
{
    private static readonly DirectoryInfo ViewsDir = ResolveViewsDir();

    private static DirectoryInfo ResolveViewsDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Kumunita.slnx")))
            dir = dir.Parent;
        Assert.True(dir is not null, "Could not locate the repo root (Kumunita.slnx).");
        var views = new DirectoryInfo(Path.Combine(dir!.FullName, "src", "Kumunita.Web", "Views"));
        Assert.True(views.Exists, "Views directory not found.");
        return views;
    }

    private static string StripComments(string raw) =>
        Regex.Replace(raw, @"\@\*.*?\*\@", "", RegexOptions.Singleline);

    private static string Index() =>
        StripComments(File.ReadAllText(Path.Combine(ViewsDir.FullName, "Languages", "Index.cshtml")));

    [Fact(DisplayName = "Reviewed count: the row renders the {a} of {b} fraction from ReviewedCount / TotalKeys")]
    public void Reviewed_Count_Renders_The_Fraction()
    {
        var html = Index();

        Assert.Contains("languages.reviewed_count", html, StringComparison.Ordinal);
        Assert.Contains("row.ReviewedCount.ToString()", html, StringComparison.Ordinal);
        Assert.Contains("row.TotalKeys.ToString()", html, StringComparison.Ordinal);
        Assert.Contains(".Replace(\"{a}\"", html, StringComparison.Ordinal);
        Assert.Contains(".Replace(\"{b}\"", html, StringComparison.Ordinal);

        // The percent rendering stays (the fraction is additive).
        Assert.Contains("row.ReviewedPercent.ToString()", html, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "The languages.reviewed_count key is present, non-empty, in en/de/fr/da")]
    public void Reviewed_Count_Key_Is_Present_In_All_Four_Languages()
    {
        var registries = new (string Name, IReadOnlyDictionary<string, string> Dict)[]
        {
            ("en", KnownTranslationKeys.EnValues),
            ("de", KnownTranslationKeys.DeValues),
            ("fr", KnownTranslationKeys.FrValues),
            ("da", KnownTranslationKeys.DaValues),
        };

        foreach (var (name, dict) in registries)
        {
            Assert.True(dict.ContainsKey("languages.reviewed_count"),
                $"'{name}' registry missing 'languages.reviewed_count'.");
            Assert.False(string.IsNullOrWhiteSpace(dict["languages.reviewed_count"]),
                $"The 'languages.reviewed_count' value in '{name}' must be non-empty.");
            Assert.Contains("{a}", dict["languages.reviewed_count"], StringComparison.Ordinal);
            Assert.Contains("{b}", dict["languages.reviewed_count"], StringComparison.Ordinal);
        }
    }
}
