using System.Text.RegularExpressions;
using Kumunita.Core.Localization;
using Xunit;

namespace Kumunita.Web.Tests.Localization;

/// <summary>
/// The "Needs review" filter on the translations editor and the
/// "% reviewed" column on `/admin/languages` (ADR 0005; the review
/// surface for the machine-translated baseline). Structural pins in the
/// <c>ManagedAccountsSurfaceTests</c> idiom: the filter is a plain link
/// carrying `?needsReview=true`, the rows are pre-filtered server-side
/// (a key survives only when it is unreviewed **and** its stored text
/// still equals the bundled baseline), and the index column renders the
/// completeness <see cref="LanguageCompleteness.ReviewedPercent"/>.
/// </summary>
public sealed class NeedsReviewFilterTests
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

    private static string Translations() =>
        StripComments(File.ReadAllText(Path.Combine(ViewsDir.FullName, "Languages", "Translations.cshtml")));

    [Fact(DisplayName = "Index: reviewed-percent column rendered from the row model")]
    public void Index_Shows_Reviewed_Percent()
    {
        var html = Index();
        Assert.Contains("ReviewedPercent", html, StringComparison.Ordinal);
        // The {n} template is server-resolved (kw-l does not interpolate).
        Assert.Contains("GetAsync(\"languages.reviewed\"", html, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "Translations: Needs review filter links with ?needsReview=true")]
    public void Translations_Needs_Review_Filter_Link()
    {
        var html = Translations();
        Assert.Contains("needsReview=true", html, StringComparison.Ordinal);
        Assert.Contains("key=\"translations.needs_review\"", html, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "Translations: filter keys present with non-empty copy in all four languages")]
    public void Filter_Keys_Exist_In_All_Four_Languages()
    {
        var values = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal)
        {
            ["en"] = KnownTranslationKeys.EnValues,
            ["de"] = KnownTranslationKeys.DeValues,
            ["fr"] = KnownTranslationKeys.FrValues,
            ["da"] = KnownTranslationKeys.DaValues,
        };
        foreach (var (lang, dict) in values)
        {
            foreach (var key in new[] { "languages.reviewed", "translations.needs_review", "translations.needs_review_active", "translations.needs_review_clear" })
                Assert.True(dict.TryGetValue(key, out var text) && !string.IsNullOrWhiteSpace(text),
                    $"{key} missing or empty in {lang}.");
        }
    }
}
