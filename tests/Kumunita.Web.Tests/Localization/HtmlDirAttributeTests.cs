using Kumunita.Core.Localization;

namespace Kumunita.Web.Tests;

/// <summary>
/// IMPROVE-SOCIETY I03 (E6, the plan's D6 "plumbing now, CSS later") — the
/// layout's <c>dir</c> wiring: the <c>&lt;html&gt;</c> tag carries a
/// <c>dir</c> derived from the resolved effective language, and the Bootstrap
/// CSS <c>&lt;link&gt;</c> picks the RTL build (<c>bootstrap.rtl.min.css</c>)
/// when the direction is RTL.
/// <para>
/// **Test model (the house idiom, the <see cref="HtmlLangAttributeTests"/>
/// shape):** the Web suite has no <c>RazorPage</c> / <c>RenderViewToString</c>
/// / TestServer harness, so the wiring is pinned structurally against the
/// layout source — the same two-way model I01 uses for <c>lang</c>:
/// </para>
/// <list type="number">
/// <item>
/// <b>Structural pin</b> — the <c>&lt;html&gt;</c> tag in
/// <c>Views/Shared/_Layout.cshtml</c> carries <c>dir=</c> (a Razor
/// expression, not a literal <c>dir="ltr"</c>), and the layout references
/// <c>bootstrap.rtl</c> (the conditional that picks the RTL build). These are
/// the society gate's <c>truth_rtl_dir_support</c> substring contract
/// (<c>"dir="</c> and <c>"bootstrap.rtl"</c>) — the unit-level twin of the
/// gate.
/// </item>
/// <item>
/// <b>Behavioural pin</b> — <see cref="TextDirection.For"/> is driven with
/// the inputs the layout passes through: <c>"en"</c> → <c>ltr</c>,
/// <c>"ar"</c> → <c>rtl</c>, <c>"ar-EG"</c> → <c>rtl</c>. This pins that the
/// layout's wiring calls the right function — the function's own contract is
/// <c>TextDirectionTests</c>' (I02, 26 tests).
/// </item>
/// </list>
/// No NSubstitute, no <c>DefaultHttpContext</c>, no Postgres fixture: pure
/// string assertions on the layout source plus direct <see cref="TextDirection
/// .For"/> calls.
/// </summary>
public sealed class HtmlDirAttributeTests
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

    // ── Structural pin 1: the <html> tag carries dir= ─────────────────────
    // The attribute must be a Razor expression (a literal dir="ltr" would pin
    // the LTR direction on every page); the gate matches the "dir=" substring,
    // so the unit pin asserts the attribute shape on the tag itself.

    [Fact(DisplayName = "I03: the <html> tag carries dir= as a Razor expression")]
    public void HtmlTag_DirAttributeIsPresent()
    {
        var src = LoadLayoutSource();
        var htmlTag = System.Text.RegularExpressions.Regex.Match(
            src, @"<html\b[^>]*>", System.Text.RegularExpressions.RegexOptions.Singleline);
        Assert.True(htmlTag.Success, "The layout has no <html> tag to pin.");
        string tag = htmlTag.Value;

        // The gate's first substring: "dir=". It must bind to the resolved
        // direction, not a literal — a hard-coded dir="ltr" would misdirect
        // every RTL page.
        Assert.Contains("dir=", tag);
        Assert.Contains("TextDirection.For", tag);
        Assert.DoesNotContain("dir=\"", tag);
    }

    // ── Structural pin 2: the Bootstrap CSS <link> picks the RTL build ────
    // The gate's second substring: "bootstrap.rtl". The conditional must
    // compare against TextDirection.Rtl (I02's constant) — not a bare string
    // literal — so the wiring stays bound to the single source of truth.

    [Fact(DisplayName = "I03: the layout references the bootstrap.rtl build conditionally")]
    public void Layout_LoadsBootstrapRtlBuildWhenRtl()
    {
        var src = LoadLayoutSource();

        // The gate's second substring: "bootstrap.rtl".
        Assert.Contains("bootstrap.rtl", src);

        // The picker is bound to TextDirection.Rtl (the I02 constant), not a
        // bare "rtl" literal — the direction source of truth stays TextDirection.
        Assert.Contains("TextDirection.Rtl", src);
    }

    // ── Behavioural pin: the layout's wiring calls the right function ─────
    // The same inputs the layout passes (the resolved effective language code
    // through TextDirection.For) drive the I02 contract. This is NOT a re-test
    // of For()'s correctness (TextDirectionTests, I02, covers that) — it pins
    // that the layout's chosen seam produces the direction the tag and the CSS
    // link render.

    [Theory(DisplayName = "I03: TextDirection.For maps the layout's inputs to the dir value")]
    [InlineData("en", TextDirection.Ltr)]
    [InlineData("ar", TextDirection.Rtl)]
    [InlineData("ar-EG", TextDirection.Rtl)]
    public void TextDirectionFor_LayoutInputs(string code, string expected)
    {
        Assert.Equal(expected, TextDirection.For(code));
    }
}