using System.Text.RegularExpressions;
using Kumunita.Core.Localization;
using Xunit;

namespace Kumunita.Web.Tests.Localization;

/// <summary>
/// The RTL warning on <c>/admin/languages</c> (ADR 0005; the
/// IMPROVE-SOCIETY I02/I09 direction plumbing): adding a right-to-left
/// code must surface that the layout is partly right-to-left until the
/// logical-properties sweep lands. The Web.Tests suite has no
/// <c>RazorPage</c> / <c>RenderViewToString</c> harness, so the surface is
/// pinned structurally (the <c>ManagedAccountsSurfaceTests</c> idiom):
/// the warning markup is gated on the closed RTL set (<see
/// cref="TextDirection"/>), not on a hard-coded code, and the copy is a
/// registered <c>languages.rtl_warning</c> key in all four languages
/// (the closed-set parity the registry tests pin).
/// </summary>
public sealed class LanguagesRtlWarningTests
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

    [Fact(DisplayName = "RTL warning: gated on TextDirection.For over the add form")]
    public void Rtl_Warning_Is_Gated_On_TextDirection_For()
    {
        var html = Index();

        // The warning is keyed to the RTL decision (the closed set in
        // TextDirection), not to a literal "ar" — every RTL code warns.
        Assert.Contains("TextDirection.For(", html, StringComparison.Ordinal);
        Assert.Contains("TextDirection.Rtl", html, StringComparison.Ordinal);

        // The add form is the trigger surface: the warning sits beside it.
        Assert.Contains("name=\"code\"", html, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "RTL warning: binds the registered languages.rtl_warning key")]
    public void Rtl_Warning_Binds_The_Registered_Key()
    {
        var html = Index();

        Assert.Contains("key=\"languages.rtl_warning\"", html, StringComparison.Ordinal);
        // The warning names the eventual fix (the logical-properties sweep),
        // so the copy itself says what "until …" means.
        Assert.Contains("logical", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact(DisplayName = "RTL warning: key present with non-empty copy in all four languages")]
    public void Rtl_Warning_Key_Exists_In_All_Four_Languages()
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
            Assert.True(dict.TryGetValue("languages.rtl_warning", out var text) && !string.IsNullOrWhiteSpace(text),
                $"languages.rtl_warning missing or empty in {lang}.");
        }
    }
}
