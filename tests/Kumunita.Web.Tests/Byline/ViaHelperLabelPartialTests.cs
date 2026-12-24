namespace Kumunita.Web.Tests;

/// <summary>
/// IMPROVE-SOCIETY (the fix round) — the "· via {helper}" label on the
/// authored surfaces the shared <c>_ViaHelper</c> partial serves: post
/// replies (<c>_PostReply</c>, <c>_GroupPostReplies</c>), to-do comments
/// (<c>_TodoComments</c>), and message threads (direct + group).
/// <para>
/// **Test model (the house idiom, the <see cref="BylinePartialTests"/>
/// shape):** the Web suite has no <c>RazorPage</c> / <c>RenderViewToString</c>
/// / TestServer harness, so the label is pinned structurally — the same
/// source-pin idiom the <c>_Byline</c> partial's pins use. One pin per
/// surface family: replies (both reply views), to-do comments, message
/// threads (both thread views). The plan's "render test per surface family"
/// cannot be honoured by the house idiom (no render harness exists in the
/// Web suite), so these are structural source pins — recorded here per the
/// unit's test-first rule.
/// </para>
/// </summary>
public sealed class ViaHelperLabelPartialTests
{
    private static string RepoRoot()
    {
        var dir = new System.IO.DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !System.IO.File.Exists(System.IO.Path.Combine(dir.FullName, "Kumunita.slnx")))
            dir = dir.Parent;
        Assert.True(dir is not null, "Could not locate the repository root (Kumunita.slnx) from the test output directory.");
        return dir.FullName;
    }

    private static string Read(params string[] parts) =>
        System.IO.File.ReadAllText(System.IO.Path.Combine(new[] { RepoRoot() }.Concat(parts).ToArray()));

    // ── The shared label partial ─────────────────────────────────────────────

    [Fact(DisplayName = "grant-helper-nine: the _ViaHelper partial owns the label markup + the name resolution")]
    public void Partial_OwnsTheLabelMarkup()
    {
        // ADR 0308 D4 — the "· via {name}" label markup lives in ONE
        // partial: the gate (ViaHelperLabel.IsViaHelper), the display-name
        // read (GetProfileAsync), and the raw-id fallback all live here, not
        // in a per-view copy.
        var src = Read("src/Kumunita.Web/Views/Shared/_ViaHelper.cshtml");

        Assert.Contains("ViaHelperLabel.IsViaHelper", src);
        Assert.Contains("GetProfileAsync", src);
        Assert.Contains("via-helper", src);
    }

    [Fact(DisplayName = "G09a: the _ViaHelper partial carries no raw-id fallback — no profile means no label")]
    public void Partial_NoRawIdFallback()
    {
        // GD4 — the "via" label never falls back to an id: the name must be
        // set only from a resolved DisplayName; the unconditional
        // `var _viaHelperName = Model.ActedById;` initialiser and any
        // else-branch rendering the raw id are gone (the F08 card).
        var src = Read("src/Kumunita.Web/Views/Shared/_ViaHelper.cshtml");

        Assert.DoesNotContain("var _viaHelperName = Model.ActedById;", src);
        // The name is resolved only from a profile read, and only a resolved
        // display name is ever rendered.
        Assert.Contains("GetProfileAsync", src);
        Assert.Contains("DisplayName", src);
        // The label span renders the resolved name — never Model.ActedById.
        Assert.Contains("via-helper", src);
        Assert.DoesNotContain("via @_viaHelperId", src);
    }

    [Fact(DisplayName = "grant-helper-nine: the _Byline partial reuses the shared label, carrying no own resolution copy")]
    public void Byline_ReusesTheSharedPartial()
    {
        // The label shape lives in ONE place: _Byline renders the author
        // stack through <partial name="_ViaHelper" …/>, so the GetProfileAsync
        // display-name read is gone from _Byline (the F08 resolution moved
        // into the shared label partial).
        var src = Read("src/Kumunita.Web/Views/Shared/_Byline.cshtml");

        Assert.Contains("partial name=\"_ViaHelper\"", src);
        Assert.DoesNotContain("GetProfileAsync", src);
    }

    [Fact(DisplayName = "grant-helper-nine: no view carries a local GetProfileAsync display-name resolution copy")]
    public void NoPerViewResolutionCopy()
    {
        // The plan's done-when grep: no per-view copy of the "· via
        // {helper}" LABEL's display-name resolution. The scan pins the
        // label shape (`via-helper` markup + `GetProfileAsync(` in the same
        // view); a view that resolves a display name for a DIFFERENT purpose
        // (the Profile/Preview avatar monogram, the Guardian/Detail prose
        // mention) is not a label resolution copy. The exact offender set is
        // pinned below.
        var viewDir = System.IO.Path.Combine(RepoRoot(), "src/Kumunita.Web/Views");
        var offenders = new List<string>();
        foreach (var file in System.IO.Directory.EnumerateFiles(viewDir, "*.cshtml", System.IO.SearchOption.AllDirectories))
        {
            var src = System.IO.File.ReadAllText(file);
            if (src.Contains("via-helper", System.StringComparison.Ordinal)
                && src.Contains("GetProfileAsync(", System.StringComparison.Ordinal))
            {
                offenders.Add(System.IO.Path.GetRelativePath(RepoRoot(), file));
            }
        }

        // The shared label partial is the only VIEW carrying the label's
        // display-name resolution now (the per-view copies are gone; the
        // EventRsvpEntry HelperDisplayName rows are controller-resolved,
        // not view-resolved, and are untouched by this unit).
        Assert.Equal(
            new[] { "src/Kumunita.Web/Views/Shared/_ViaHelper.cshtml" },
            offenders.OrderBy(x => x, System.StringComparer.Ordinal));
    }

    // ── The surface families ─────────────────────────────────────────────────

    [Fact(DisplayName = "grant-helper-nine: the reply-row surfaces render the shared via-label partial")]
    public void ReplySurfaces_UseTheSharedPartial()
    {
        // One pin per surface family — replies (the two reply views). The
        // rows keep their own right-aligned shape (the BylinePartialTests
        // doc comment records why); only the LABEL rides the shared partial.
        foreach (var view in new[]
        {
            "src/Kumunita.Web/Views/Shared/_PostReply.cshtml",
            "src/Kumunita.Web/Views/Groups/_GroupPostReplies.cshtml",
        })
        {
            var src = Read(view);
            Assert.Contains("partial name=\"_ViaHelper\"", src);
        }
    }

    [Fact(DisplayName = "grant-helper-nine: the to-do comments surface renders the shared via-label partial")]
    public void TodoCommentsSurface_UsesTheSharedPartial()
    {
        var src = Read("src/Kumunita.Web/Views/Todos/_TodoComments.cshtml");
        Assert.Contains("partial name=\"_ViaHelper\"", src);
    }

    [Fact(DisplayName = "grant-helper-nine: the message-thread surfaces render the shared via-label partial")]
    public void MessageThreadSurfaces_UseTheSharedPartial()
    {
        // One pin per surface family — message threads (direct + group).
        foreach (var view in new[]
        {
            "src/Kumunita.Web/Views/Messages/Thread.cshtml",
            "src/Kumunita.Web/Views/GroupMessages/Thread.cshtml",
        })
        {
            var src = Read(view);
            Assert.Contains("partial name=\"_ViaHelper\"", src);
        }
    }

    // ── The plumbing (models carry ActedById additively) ────────────────────

    [Fact(DisplayName = "grant-helper-nine: the reply row model carries ActedById additively")]
    public void ReplyItem_CarriesActedById()
    {
        var src = Read("src/Kumunita.Web/Models/PostDetailViewModel.cs");
        Assert.Contains("string? ActedById", src);
    }

    [Fact(DisplayName = "grant-helper-nine: the to-do comment row model carries ActedById additively")]
    public void CommentRow_CarriesActedById()
    {
        var src = Read("src/Kumunita.Web/Models/ProjectTodoViewModels.cs");
        Assert.Contains("string? ActedById", src);
    }
}