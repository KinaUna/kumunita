using Kumunita.Core.Localization;
using Kumunita.Web.Security;
using Microsoft.AspNetCore.Http;
using NSubstitute;

namespace Kumunita.Web.Tests;

/// <summary>
/// IMPROVE-SOCIETY I01 (E1) — the <c>&lt;html lang&gt;</c> attribute is no
/// longer the hard-coded <c>lang="en"</c>: the layout renders it from the
/// per-request **effective language** the rest of the layout already resolves
/// (the ADR 0049 chain: the <c>kumunita.locale</c> preference cookie first,
/// then the enabled <c>Accept-Language</c> match, then the instance default →
/// <c>en</c> floor).
/// <para>
/// **Test model (the house idiom, the <see cref="AdminOnboardingBannerTests"/>
/// / <see cref="NavMoreFoldTests"/> shape):** the Web suite has no
/// <c>RazorPage</c> / <c>RenderViewToString</c> / TestServer harness, so the
/// layout's rendered contract is pinned two ways, both without a running
/// server:
/// </para>
/// <list type="number">
/// <item>
/// <b>Structural pin</b> — the <c>&lt;html&gt;</c> tag in
/// <c>Views/Shared/_Layout.cshtml</c> carries <c>lang="@effLang"</c>
/// (a Razor expression, credited by the society gate's
/// <c>count_html_lang_static</c>: a *literal quoted* <c>lang="..."</c> in a
/// shared view is the finding), and <c>effLang</c> is resolved through
/// <see cref="EffectiveLanguageCode.ResolveAsync(HttpRequest?, ILocalizationService?, ITranslationProvider?)"/>
/// — the same seam the client-strings bundle, the a11y names, and the nav
/// labels resolve.
/// </item>
/// <item>
/// <b>Behavioural pin</b> — the seam the tag binds to is driven with the
/// real <see cref="EffectiveLanguageCode"/> + mocked provider/localization
/// against a <see cref="DefaultHttpContext"/> request: the
/// <c>kumunita.locale</c> cookie <c>de</c> resolves to <c>de</c>, and with
/// neither cookie nor <c>Accept-Language</c> the chain falls to the
/// instance-default → <c>en</c> floor (the provider contract, M·1).
/// </item>
/// </list>
/// The end-to-end "a browser with the cookie de sees
/// <c>lang="de"</c>" render is the Playwright e2e surface (the ADR 0107/0111
/// precedent — the <see cref="RequestLanguageBrowserFallbackTests"/>
/// behavioural seams + this structural pin together close the E1 finding).
/// </summary>
public sealed class HtmlLangAttributeTests
{
    private static string LayoutPath()
    {
        var dir = new System.IO.DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !System.IO.File.Exists(System.IO.Path.Combine(dir.FullName, "Kumunita.slnx")))
            dir = dir.Parent;
        Assert.True(dir is not null, "Could not locate the repository root (Kumunita.slnx) from the test output directory.");
        return System.IO.Path.Combine(dir.FullName, "src/Kumunita.Web/Views/Shared/_Layout.cshtml");
    }

    private static string LoadLayoutSource() => StripRazorComments(System.IO.File.ReadAllText(LayoutPath()));

    // Razor block comments (@* ... *@) can mention markup shapes — e.g. the
    // note above the layout's <html> tag contains the bare token "<html>" —
    // so raw source must have comments stripped before any structural match,
    // or the regex lands on the comment, not the real element.
    private static string StripRazorComments(string src) =>
        System.Text.RegularExpressions.Regex.Replace(src, @"@\*[\s\S]*?\*@", string.Empty);

    // ── Structural pin 1: the <html> tag renders lang from effLang ────────
    // I01 (E1): the layout stops hard-coding lang="en". The gate's
    // count_html_lang_static only matches a LITERAL quoted lang="..." in a
    // shared view — a Razor @ expression is credited. The tag must bind to
    // the resolved effLang (not some other variable), so both halves are
    // pinned: the exact attribute shape AND the variable it reads.

    [Fact(DisplayName = "I01: the <html> tag carries lang=@effLang (no literal quoted lang= in the layout)")]
    public void HtmlTag_LangIsTheResolvedEffectiveLanguage()
    {
        var src = LoadLayoutSource();
        var htmlTag = System.Text.RegularExpressions.Regex.Match(
            src, @"<html\b[^>]*>", System.Text.RegularExpressions.RegexOptions.Singleline);
        Assert.True(htmlTag.Success, "The layout has no <html> tag to pin.");
        string tag = htmlTag.Value;

        // (a) The attribute is a Razor expression — an unquoted value bound to
        // the resolved code (a literal lang="en" is the finding E1 — this
        // assertion is the unit-level twin of the gate, which matches a
        // quoted lang="..." in a shared view).
        Assert.Contains("lang=@effLang", tag);

        // (b) The variable it reads is resolved through the shared seam (the
        // same call the client-strings bundle, the a11y names, and the nav
        // labels use) — the ADR 0049 chain.
        Assert.Contains("EffectiveLanguageCode.ResolveAsync", src);
    }

    // ── Behavioural pin: the seam the tag binds to ─────────────────────────
    // Drive the real EffectiveLanguageCode against a DefaultHttpContext
    // request (the RequestLanguageBrowserFallbackTests shape) with the
    // provider/localization mocked:
    //  - cookie kumunita.locale=de  → "de" (a de cookie ⇒ lang="de");
    //  - no cookie, no Accept-Language → the provider's instance-default →
    //    "en" floor (the default floor: no cookie ⇒ lang="en").

    private static (HttpRequest Request, ITranslationProvider Provider, ILocalizationService Localization) Build(
        string? cookie, string? acceptLanguage, string instanceDefault)
    {
        var context = new DefaultHttpContext();
        if (cookie is not null)
            context.Request.Headers.Cookie = $"kumunita.locale={cookie}";
        if (acceptLanguage is not null)
            context.Request.Headers.AcceptLanguage = acceptLanguage;

        var provider = Substitute.For<ITranslationProvider>();
        // An enabled preference/browser match resolves to itself; the null
        // branch is the instance-default → en floor (M·1). The two are pinned
        // separately because NSubstitute's Arg.Any<string> also matches null.
        provider.ResolveEffectiveLanguageAsync(Arg.Is<string>(c => c != null))
            .Returns(call => call.ArgAt<string>(0));
        provider.ResolveEffectiveLanguageAsync((string?)null)
            .Returns(Task.FromResult(instanceDefault));

        var localization = Substitute.For<ILocalizationService>();
        localization.ListLanguagesAsync().Returns(Task.FromResult<IReadOnlyList<LanguageCatalog>>(
            new[]
            {
                new LanguageCatalog { Id = "en", NativeName = "English", Enabled = true, SortOrder = 0 },
                new LanguageCatalog { Id = "de", NativeName = "Deutsch", Enabled = true, SortOrder = 1 },
            }.ToList()));

        return (context.Request, provider, localization);
    }

    [Fact(DisplayName = "I01: the kumunita.locale=de cookie resolves the tag's language to de")]
    public async Task EffectiveLanguage_DeCookie_ResolvesDe()
    {
        var (request, provider, localization) = Build(cookie: "de", acceptLanguage: null, instanceDefault: "en");
        string code = await EffectiveLanguageCode.ResolveAsync(request, localization, provider);
        Assert.Equal("de", code);   // the cookie is the FIRST preference (ADR 0046/0049)
    }

    [Fact(DisplayName = "I01: no cookie, no Accept-Language → the instance-default → en floor")]
    public async Task EffectiveLanguage_NoSignal_FallsToEnFloor()
    {
        var (request, provider, localization) = Build(cookie: null, acceptLanguage: null, instanceDefault: "en");
        string code = await EffectiveLanguageCode.ResolveAsync(request, localization, provider);
        Assert.Equal("en", code);
    }

    [Fact(DisplayName = "I01: the effective language is enabled-only (an Accept-Language match against a disabled code is dropped)")]
    public async Task EffectiveLanguage_DisabledLanguage_IsNotPicked()
    {
        var (request, provider, localization) = Build(cookie: null, acceptLanguage: "fr", instanceDefault: "en");
        // fr is not in the enabled catalog → the browser branch finds no
        // candidate and the chain falls to the instance default (en), exactly
        // the TagHelper's enabled-only rule (ADR 0046).
        string code = await EffectiveLanguageCode.ResolveAsync(request, localization, provider);
        Assert.Equal("en", code);
    }

    // ── I08 (E9) — the skip-to-content link (structural pin) ──────────────
    // Pinned here (not a new file): the same layout-source contract idiom as
    // the I01 structural pin above — walk up to the repo root, regex the
    // layout source. A skip link is pure markup; no TestServer harness exists
    // in the Web suite, so the structural pin is the whole test.

    [Fact(DisplayName = "I08: the layout carries a skip-to-content link targeting #main, before the nav")]
    public void Layout_CarriesSkipLink_TargetingMain_BeforeNav()
    {
        var src = LoadLayoutSource();

        // (a) The link: first focusable element, href="#main", the
        // visually-hidden-focusable utility (Bootstrap 5 ships it — the same
        // bootstrap build the layout links above).
        var link = System.Text.RegularExpressions.Regex.Match(
            src,
            "<a\\b[^>]*href=\"#main\"[^>]*class=\"visually-hidden-focusable\"",
            System.Text.RegularExpressions.RegexOptions.Singleline);
        Assert.True(link.Success, "The layout has no skip-to-content link <a href=\"#main\" class=\"visually-hidden-focusable\">.");

        // (b) The anchor target: <main role="main" id="main">.
        var main = System.Text.RegularExpressions.Regex.Match(
            src, "<main\\b[^>]*role=\"main\"[^>]*id=\"main\"",
            System.Text.RegularExpressions.RegexOptions.Singleline);
        Assert.True(main.Success, "<main> does not carry id=\"main\" — the skip link has no anchor target.");

        // (c) Tab order: the skip link precedes the nav (it must be the FIRST
        // focusable in the document).
        int linkIndex = System.Text.RegularExpressions.Regex.Match(src, "<a\\b[^>]*href=\"#main\"").Index;
        int navIndex = src.IndexOf("<nav", System.StringComparison.Ordinal);
        Assert.True(linkIndex >= 0 && navIndex >= 0 && linkIndex < navIndex,
            "The skip link must be the first focusable — it must appear before the <nav>.");

        // (d) The gate's regex (society-measure.py SKIP_LINK) matches this
        // markup: visually-hidden-focusable. (Asserted via the class in (a).)
        Assert.Contains("visually-hidden-focusable", src);
    }
}
