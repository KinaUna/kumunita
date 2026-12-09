namespace Kumunita.Web.Tests;

/// <summary>
/// IMPROVE-SOCIETY I44 (batch 1) — the <c>_Byline</c> partial: the author
/// byline (avatar + name + time) extracted from the six surfaces that
/// rendered it inline into ONE shared shape.
/// <para>
/// **Test model (the house idiom, the <see cref="UgcContentLangDirTests"/> /
/// <see cref="HtmlLangAttributeTests"/> shape):** the Web suite has no
/// <c>RazorPage</c> / <c>RenderViewToString</c> / TestServer harness, so the
/// extraction is pinned two ways, both without a running server:
/// </para>
/// <list type="number">
/// <item>
/// <b>Structural pin (the partial)</b> — <c>Views/Shared/_Byline.cshtml</c>
/// renders exactly the ADR 0185/0186 author stack (<c>airy-post-author</c>
/// → <c>name</c> + <c>when</c>) bound to the model, with no hard-coded
/// name/time.
/// </item>
/// <item>
/// <b>Structural pin (the call sites)</b> — the four batch-1 views render
/// the author stack through <c>&lt;partial name="_Byline" … /&gt;</c> and
/// no longer carry the inline <c>airy-post-author</c> stack of their own.
/// The two reply-row surfaces (<c>Groups/_GroupPostReplies</c>,
/// <c>Shared/_PostReply</c>) keep their own render — their shape is
/// deliberately different (right-aligned row, ⋮ menu beside the name), so
/// they are recorded as justified survivors of batch 1 (I45–I46 revisit).
/// </item>
/// </list>
/// <para>
/// <b>I45 (batch 2)</b> — the shape check, per view: only
/// <c>Announcement/Index</c> + <c>Announcement/Detail</c> carry the
/// <c>airy-post-author</c> stack the partial renders; both moved onto it.
/// The other six named views (<c>Event/Detail</c>, <c>Event/_EventCard</c>,
/// <c>Blog/Feed</c>, <c>Page/Show</c>, <c>Inventory/Detail</c>,
/// <c>Moderation/Index</c>, <c>Moderation/Resolve</c>) render their author
/// as a plain text field (no avatar, no <c>name</c>/<c>when</c> stack) —
/// forcing them through the partial would CHANGE the render, so they are
/// recorded as justified survivors below. The batch's rule, as batch 1's:
/// the extraction is invisible.
/// </para>
/// </summary>
public sealed class BylinePartialTests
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

    // ── The partial ──────────────────────────────────────────────────────────

    [Fact(DisplayName = "I44: the _Byline partial renders the ADR 0185/0186 author stack bound to the model")]
    public void Partial_RendersAuthorStackBoundToModel()
    {
        var src = Read("src/Kumunita.Web/Views/Shared/_Byline.cshtml");

        // The one shape: the airy author stack (the ADR 0185/0186 feed-card
        // header's inner author markup) — name + when, bound to the model.
        Assert.Contains("class=\"airy-post-author\"", src);
        Assert.Contains("@Model.DisplayName", src);
        Assert.Contains("@Model.WhenHtml", src);
        // The avatar's subject id rides on the model (the audited serving
        // lane target) — the partial never hard-codes an author.
        Assert.Contains("@Model.SubjectId", src);
        // No hard-coded author name or language anywhere in the partial.
        Assert.DoesNotContain("lang=\"en\"", src);
    }

    [Fact(DisplayName = "I44: the four batch-1 views render the author stack through the _Byline partial")]
    public void Batch1Views_UseThePartial()
    {
        foreach (var view in new[]
        {
            "src/Kumunita.Web/Views/Posts/Index.cshtml",
            "src/Kumunita.Web/Views/Posts/Detail.cshtml",
            "src/Kumunita.Web/Views/Groups/Detail.cshtml",
            "src/Kumunita.Web/Views/Groups/PostDetail.cshtml",
        })
        {
            var src = Read(view);
            Assert.Contains("partial name=\"_Byline\"", src);
        }
    }

    [Fact(DisplayName = "I44: the reply-row surfaces keep their own render (justified survivors of batch 1)")]
    public void ReplyRowSurvivors_KeepOwnRender()
    {
        // The reply row's shape is deliberately different (right-aligned
        // d-flex row, the ⋮ action menu beside the name, no when-line):
        // forcing it through the header variant would CHANGE the render, and
        // the unit's rule is the extraction is invisible. I45–I46 revisit.
        foreach (var view in new[]
        {
            "src/Kumunita.Web/Views/Groups/_GroupPostReplies.cshtml",
            "src/Kumunita.Web/Views/Shared/_PostReply.cshtml",
        })
        {
            var src = Read(view);
            Assert.Contains("kw-avatar", src);
            Assert.DoesNotContain("partial name=\"_Byline\"", src);
        }
    }

    // ── I45 (batch 2) ───────────────────────────────────────────────────────

    [Fact(DisplayName = "I45: the announcement surfaces render the author stack through the _Byline partial")]
    public void Batch2Views_UseThePartial()
    {
        // The shape check (per view, the I44 lesson): only the two
        // Announcement views carry the airy-post-author stack the partial
        // renders; both moved onto it. The batch's rule, as batch 1's: the
        // extraction is invisible — a view moves only where the render comes
        // out byte-identical.
        foreach (var view in new[]
        {
            "src/Kumunita.Web/Views/Announcement/Index.cshtml",
            "src/Kumunita.Web/Views/Announcement/Detail.cshtml",
        })
        {
            var src = Read(view);
            Assert.Contains("partial name=\"_Byline\"", src);
            // The inline airy-post-author stack is gone from the moved views.
            Assert.DoesNotContain("class=\"airy-post-author\"", src);
        }
    }

    [Fact(DisplayName = "I45: the non-stack author renders keep their own shape (justified survivors of batch 2)")]
    public void Batch2Survivors_KeepOwnRender()
    {
        // Each of these renders its author as a PLAIN TEXT field — no
        // kw-avatar, no airy-post-author name/when stack:
        //   · Event/Detail — the kmb-detail-author footer band (the
        //     inline "Created"/"edited" labels), the shape I44 already
        //     recorded for Groups/EventDetail;
        //   · Event/_EventCard — the kmb-event-org line (the organizer
        //     name, no avatar);
        //   · Blog/Feed, Page/Show, Inventory/Detail, Moderation/Index,
        //     Moderation/Resolve — the author name in a plain dl/heading
        //     slot (the pages.by "by" line, the dl dd creator row, the
        //     queue row's target-author cell).
        // Forcing them through the partial would CHANGE the render (it adds
        // the avatar + the name/when stack), so they are recorded as
        // justified survivors — the extraction is invisible.
        foreach (var view in new[]
        {
            "src/Kumunita.Web/Views/Event/Detail.cshtml",
            "src/Kumunita.Web/Views/Event/_EventCard.cshtml",
            "src/Kumunita.Web/Views/Blog/Feed.cshtml",
            "src/Kumunita.Web/Views/Page/Show.cshtml",
            "src/Kumunita.Web/Views/Inventory/Detail.cshtml",
            "src/Kumunita.Web/Views/Moderation/Index.cshtml",
            "src/Kumunita.Web/Views/Moderation/Resolve.cshtml",
        })
        {
            var src = Read(view);
            Assert.DoesNotContain("partial name=\"_Byline\"", src);
            Assert.DoesNotContain("class=\"airy-post-author\"", src);
        }
    }
}