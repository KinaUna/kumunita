using Kumunita.Core.Localization;

namespace Kumunita.Web.Tests;

/// <summary>
/// IMPROVE-SOCIETY I04 (E2, the plan's D6 "plumbing now, CSS later") — the
/// authored-in language on user content: the <c>_MentionRenderer</c> partial
/// accepts the content's authored-in language code (<c>MentionBodyModel
/// .LanguageCode</c>) and wraps the rendered body in <c>&lt;div lang
/// dir&gt;</c> (blank/unknown → no attributes — the fail-safe).
/// <para>
/// **Test model (the house idiom, the <see cref="HtmlDirAttributeTests"/>
/// shape):** the Web suite has no <c>RazorPage</c> / <c>RenderViewToString</c>
/// / TestServer harness, so the wiring is pinned structurally against the
/// partial source, plus two behavioural pins on the wiring's direction source:
/// </para>
/// <list type="number">
/// <item>
/// <b>Structural pin</b> — the partial source carries both <c>lang=</c> and
/// <c>dir=</c> bound as Razor expressions (a literal <c>lang="en"</c> would
/// pin one language on every page), and the direction comes from
/// <see cref="TextDirection.For"/> (I02 — the single source of truth, never
/// re-derived in the view).
/// </item>
/// <item>
/// <b>Behavioural pin</b> — <see cref="TextDirection.For"/> is driven with
/// the inputs the partial passes through: <c>"ar"</c> → <c>rtl</c>,
/// <c>"en"</c> → <c>ltr</c>, <c>""</c>/<c>null</c> → <c>ltr</c> (the
/// fail-safe). This pins the wiring's direction source — not a re-test of
/// <c>For</c>'s own correctness (that is <c>TextDirectionTests</c>, I02).
/// </item>
/// </list>
/// No NSubstitute, no <c>DefaultHttpContext</c>, no Postgres fixture.
/// </summary>
public sealed class UgcContentLangDirTests
{
    private static string PartialPath()
    {
        var dir = new System.IO.DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !System.IO.File.Exists(System.IO.Path.Combine(dir.FullName, "Kumunita.slnx")))
            dir = dir.Parent;
        Assert.True(dir is not null, "Could not locate the repository root (Kumunita.slnx) from the test output directory.");
        return System.IO.Path.Combine(dir.FullName, "src/Kumunita.Web/Views/Shared/_MentionRenderer.cshtml");
    }

    private static string LoadPartialSource() => System.IO.File.ReadAllText(PartialPath());

    // I05 (IMPROVE-SOCIETY): resolve the repo root once, for the view-source
    // pins below (the Groups/EventDetail direct-render wrapper).
    private static string RepoRoot()
    {
        var dir = new System.IO.DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !System.IO.File.Exists(System.IO.Path.Combine(dir.FullName, "Kumunita.slnx")))
            dir = dir.Parent;
        Assert.True(dir is not null, "Could not locate the repository root (Kumunita.slnx) from the test output directory.");
        return dir.FullName;
    }

    // ── Structural pin: the partial emits lang= and dir= as Razor expressions ──
    // Both attributes must bind to the content's language / the derived
    // direction — a hard-coded lang="en" would misattribute every RTL page,
    // and a bare dir="ltr" would pin the direction on every fragment.

    [Fact(DisplayName = "I04: the _MentionRenderer partial emits lang= as a Razor expression")]
    public void Partial_LangAttributeIsPresent()
    {
        var src = LoadPartialSource();

        Assert.Contains("lang=", src);
        // The lang value must be the content's own code (Model.LanguageCode),
        // never a literal — a hard-coded language would misattribute content.
        Assert.Contains("lang=\"@contentLang\"", src);
        Assert.DoesNotContain("lang=\"en\"", src);
        Assert.DoesNotContain("lang=\"fr\"", src);
    }

    [Fact(DisplayName = "I04: the _MentionRenderer partial emits dir= via TextDirection.For")]
    public void Partial_DirAttributeIsPresent()
    {
        var src = LoadPartialSource();

        // The dir value binds to the derived direction, and the derivation is
        // TextDirection.For (I02) — the single source of truth, never re-derived
        // in the view (no second RTL set here).
        Assert.Contains("dir=", src);
        Assert.Contains("dir=\"@contentDir\"", src);
        Assert.Contains("TextDirection.For", src);
        Assert.DoesNotContain("dir=\"ltr\"", src);
        Assert.DoesNotContain("dir=\"rtl\"", src);
    }

    // ── Structural pin: the wrapper is fail-safe (blank → no attributes) ──
    // The wrapper branch is guarded on the content's language being present:
    // the partial must compute null for a blank/whitespace code, so the bare
    // Html.Raw(final) render (the exact pre-I04 shape) is kept.

    [Fact(DisplayName = "I04: the wrapper is fail-safe — a blank code renders no attributes")]
    public void Partial_WrapperIsFailSafe()
    {
        var src = LoadPartialSource();

        // The blank/whitespace code collapses to null (the fail-safe), and the
        // wrapper is emitted only when the code is present — both the lang and
        // the dir attribute sit inside that guard.
        Assert.Contains("string.IsNullOrWhiteSpace(Model.LanguageCode)", src);
        Assert.Contains("@if (contentLang is not null)", src);
    }

    // ── Structural pin: the model record carries the language ────────────────
    // MentionBodyModel gains LanguageCode as a third positional parameter with
    // an empty default, so existing two-arg constructions stay valid (the
    // fail-safe for a surface with no stored language).

    [Fact(DisplayName = "I04: MentionBodyModel carries LanguageCode with an empty default")]
    public void Model_CarriesLanguageCodeWithDefault()
    {
        var dir = new System.IO.DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !System.IO.File.Exists(System.IO.Path.Combine(dir.FullName, "Kumunita.slnx")))
            dir = dir.Parent;
        Assert.True(dir is not null, "Could not locate the repository root (Kumunita.slnx) from the test output directory.");
        var src = System.IO.File.ReadAllText(System.IO.Path.Combine(
            dir.FullName, "src/Kumunita.Web/Views/Shared/MentionBodyModel.cs"));

        Assert.Contains("string LanguageCode = \"\"", src);
    }

    // ── Behavioural pin: the wiring's direction source ─────────────────────
    // The same inputs the partial passes through (the content's authored-in
    // code through TextDirection.For) drive the I02 contract. This is NOT a
    // re-test of For()'s correctness (TextDirectionTests, I02, covers that) —
    // it pins that the partial's chosen seam produces the direction the wrapper
    // renders, including the fail-safe on a blank code.

    [Theory(DisplayName = "I04: TextDirection.For maps the partial's inputs to the dir value")]
    [InlineData("en", TextDirection.Ltr)]
    [InlineData("ar", TextDirection.Rtl)]
    [InlineData("he", TextDirection.Rtl)]
    [InlineData("ar-EG", TextDirection.Rtl)]
    [InlineData("", TextDirection.Ltr)]
    [InlineData(null, TextDirection.Ltr)]
    public void TextDirectionFor_PartialInputs(string? code, string expected)
    {
        Assert.Equal(expected, TextDirection.For(code));
    }

    // ── I05 structural pin: Groups/EventDetail's direct-render wrapper ────
    // The group-event detail renders the event body WITHOUT the partial
    // (a direct @Html.Raw(MarkdownRenderer.RenderHtml(...))), so it wraps the
    // body itself with lang=/dir= bound to the event's authored-in code, the
    // same fail-safe shape as the partial: blank → no attributes, direction
    // from TextDirection.For (I02 — never re-derived).

    private static string EventDetailSource() => System.IO.File.ReadAllText(
        System.IO.Path.Combine(RepoRoot(), "src/Kumunita.Web/Views/Groups/EventDetail.cshtml"));

    [Fact(DisplayName = "I05: Groups/EventDetail wraps the event body with lang=/dir= bound to the content language")]
    public void EventDetail_DirectRenderCarriesLangDir()
    {
        var src = EventDetailSource();

        // lang carries the event's own code (not a literal), dir comes from
        // TextDirection.For (I02 — the single source of truth).
        Assert.Contains("lang=\"@eventBodyLang\"", src);
        Assert.Contains("dir=\"@Kumunita.Core.Localization.TextDirection.For(eventBodyLang)\"", src);
        Assert.DoesNotContain("lang=\"en\"", src);
        Assert.DoesNotContain("dir=\"ltr\"", src);

        // Fail-safe: a blank/whitespace code collapses to null, and the
        // attributes are emitted only inside the guard — the bare render is
        // kept for no-code content.
        Assert.Contains("string.IsNullOrWhiteSpace(Model.Event.LanguageCode)", src);
        Assert.Contains("@if (eventBodyLang is not null)", src);
    }
}