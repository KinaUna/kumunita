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
/// <para>
/// <b>I46 (batch 3)</b> — the shape check, per view: of the views the
/// unit names (<c>Projects/*</c>, <c>Todos/*</c>,
/// <c>Boards/BoardIndex</c>, <c>Boards/_BoardBylineLinksTags</c>,
/// <c>Goals/GoalDetail</c>), only <c>Boards/_BoardBylineLinksTags</c>
/// carries the <c>airy-post-author</c> → <c>name</c> + <c>when</c> stack
/// the partial renders (the <c>WhenHtml</c> RenderFragment lets the caller
/// own its Created/Modified label pair) — it moved onto the partial. The
/// rest render the author as a plain text slot (the card author line,
/// the assignee meta line, the footer band's plain <c>name · Created</c>
/// text) — forcing them through the partial would CHANGE the render, so
/// they are recorded as justified survivors below. The batch's rule, as
/// batches 1–2's: the extraction is invisible.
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

    // ── I46 (batch 3) ─────────────────────────────────────────────────

    [Fact(DisplayName = "I46: the board header's author stack renders through the _Byline partial")]
    public void Batch3Views_UseThePartial()
    {
        // The shape check (per view, the I44/I45 lesson): of the views the
        // unit names, only Boards/_BoardBylineLinksTags carries the
        // airy-post-author → name + when stack the partial renders; its
        // when-line (the Created/Modified label pair, not a bare kw-dt)
        // rides in as the WhenHtml RenderFragment, so the render comes out
        // byte-identical — it moved onto the partial. The batch's rule, as
        // batches 1–2's: the extraction is invisible — a view moves only
        // where the render comes out byte-identical.
        var src = Read("src/Kumunita.Web/Views/Boards/_BoardBylineLinksTags.cshtml");
        Assert.Contains("partial name=\"_Byline\"", src);
        // The inline airy-post-author stack is gone from the moved view.
        Assert.DoesNotContain("class=\"airy-post-author\"", src);
    }

    [Fact(DisplayName = "I46: the non-stack author renders keep their own shape (justified survivors of batch 3)")]
    public void Batch3Survivors_KeepOwnRender()
    {
        // Each of these renders its author as a PLAIN TEXT slot — no
        // kw-avatar in the name/when stack, no airy-post-author:
        //   · Projects/ProjectsIndex — the card author line (the plain
        //     "name · kw-dt" meta row under the title);
        //   · Projects/ProjectDetail, Todos/TodoDetail — the footer band's
        //     plain "name · Created kw-dt" text (the kw-avatar is a
        //     separate flex item, not part of an airy author stack);
        //   · Todos/TodosIndex — the kmb-assignee meta row;
        //   · Todos/_TodoSubtasksBoards — the subtask row's plain meta line;
        //   · Todos/_TodoComments — the fw-semibold comment author name
        //     (the reply-row variant shape);
        //   · Boards/BoardIndex — the row's plain "name · kw-dt" meta line;
        //   · Goals/GoalDetail — the header's plain "name · Created" line.
        // Forcing them through the partial would CHANGE the render (it
        // wraps the name in the airy-post-author stack with a when-line
        // slot), so they are recorded as justified survivors — the
        // extraction is invisible.
        foreach (var view in new[]
        {
            "src/Kumunita.Web/Views/Projects/ProjectsIndex.cshtml",
            "src/Kumunita.Web/Views/Projects/ProjectDetail.cshtml",
            "src/Kumunita.Web/Views/Todos/TodosIndex.cshtml",
            "src/Kumunita.Web/Views/Todos/TodoDetail.cshtml",
            "src/Kumunita.Web/Views/Todos/_TodoSubtasksBoards.cshtml",
            "src/Kumunita.Web/Views/Todos/_TodoComments.cshtml",
            "src/Kumunita.Web/Views/Boards/BoardIndex.cshtml",
            "src/Kumunita.Web/Views/Goals/GoalDetail.cshtml",
        })
        {
            var src = Read(view);
            Assert.DoesNotContain("partial name=\"_Byline\"", src);
            Assert.DoesNotContain("class=\"airy-post-author\"", src);
        }
    }

    // ── I47 (the "· via {helper}" label) ────────────────────────────────────

    [Fact(DisplayName = "I47: the _Byline partial renders the \"· via {helper}\" label off the ActedById pair")]
    public void Partial_RendersViaHelperLabel()
    {
        var src = Read("src/Kumunita.Web/Views/Shared/_Byline.cshtml");

        // The label rides on the name span via the shared _ViaHelper
        // partial (ADR 0308 D4 — the label markup + its ActedById pair
        // threaded through; the gate + the name resolution live in the
        // shared partial, ViaHelperLabelPartialTests pins them).
        Assert.Contains("Model.ActedById", src);
        Assert.Contains("partial name=\"_ViaHelper\"", src);
        Assert.Contains("via-helper", Read("src/Kumunita.Web/Views/Shared/_ViaHelper.cshtml"));
    }

    [Fact(DisplayName = "grant-helper-eight: the shared _ViaHelper partial resolves the helper's display name from ActedById")]
    public void Partial_ResolvesHelperDisplayNameFromActedById()
    {
        // ADR 0308 D4 (plan FD4): the display-name resolution belongs to the
        // shared label partial — the same "services from the request services"
        // idiom the _MentionRenderer partial uses — not to a per-view copy.
        // The resolution moved out of _Byline into the shared
        // _ViaHelper partial (the label shape lives in ONE place); _Byline
        // threads the ActedById pair through. The partial resolves the
        // helper's profile itself (the awaited GetProfileAsync read) and
        // falls back to the raw subject id when no profile row exists (never
        // blank, never a crash).
        var src = Read("src/Kumunita.Web/Views/Shared/_ViaHelper.cshtml");

        Assert.Contains("ViaHelperLabel.IsViaHelper", src);
        Assert.Contains("GetProfileAsync", src);
        // The render contract: the "· via {name}" span shows the resolved
        // name, never Model.HelperDisplayName (the plumbing is gone).
        Assert.DoesNotContain("Model.HelperDisplayName", src);
    }

    [Fact(DisplayName = "grant-helper-eight: no view carries the local ResolveViaHelperName copy")]
    public void NoViewCarriesLocalHelperResolution()
    {
        // The plan's S3 grep target: ResolveViaHelperName and
        // BylineModel.HelperDisplayName have 0 occurrences under src/ —
        // the resolution moved into the shared partial, so the seven calling
        // views carry no local copy and no _bylineHelper local.
        var root = System.IO.Path.Combine(RepoRoot(), "src");
        var offenders = new List<string>();
        foreach (var file in System.IO.Directory.EnumerateFiles(root, "*.cs", System.IO.SearchOption.AllDirectories)
            .Concat(System.IO.Directory.EnumerateFiles(root, "*.cshtml", System.IO.SearchOption.AllDirectories)))
        {
            var src = System.IO.File.ReadAllText(file);
            if (src.Contains("ResolveViaHelperName") || src.Contains("HelperDisplayName"))
                offenders.Add(System.IO.Path.GetRelativePath(RepoRoot(), file));
        }

        // The EventRsvpEntry HelperDisplayName plumbing (the controller-
        // resolved RSVP marker, ADR 0308 D4 — EventEditorModel.cs + its two
        // RSVP-list views) is the justified survivor set: it is not
        // BylineModel plumbing and is not part of the shared helper-label seam.
        Assert.Equal(
            new[]
            {
                "src/Kumunita.Web/Models/EventEditorModel.cs",
                "src/Kumunita.Web/Views/Event/Detail.cshtml",
                "src/Kumunita.Web/Views/Groups/EventDetail.cshtml",
            },
            offenders.OrderBy(x => x, System.StringComparer.Ordinal));
    }

    [Fact(DisplayName = "grant-helper-eight: the byline call-site views carry only the ActedById half to the partial")]
    public void CallSites_CarryTheActedByIdPair()
    {
        // The seven views that render the author stack through the partial
        // thread the additive ActedById half only (the BylineModel trailing
        // positional); the partial resolves the helper's display name itself
        // (ADR 0308 D4 / plan FD4). The null/blank common path keeps the
        // served markup byte-identical to the pre-I47 shape.
        foreach (var view in new[]
        {
            "src/Kumunita.Web/Views/Posts/Index.cshtml",
            "src/Kumunita.Web/Views/Posts/Detail.cshtml",
            "src/Kumunita.Web/Views/Groups/Detail.cshtml",
            "src/Kumunita.Web/Views/Groups/PostDetail.cshtml",
            "src/Kumunita.Web/Views/Announcement/Index.cshtml",
            "src/Kumunita.Web/Views/Announcement/Detail.cshtml",
            "src/Kumunita.Web/Views/Boards/_BoardBylineLinksTags.cshtml",
        })
        {
            var src = Read(view);
            Assert.DoesNotContain("ResolveViaHelperName", src);
            Assert.DoesNotContain("_bylineHelper", src);
        }
    }

    [Fact(DisplayName = "I47: the RSVP marker renders \"· via {helper}\" on the event RSVP lists")]
    public void RsvpMarker_RendersOnEventRsvpLists()
    {
        // The plan's D4 "a marker on RSVPs" (ADR 0308 D4): the RSVP row
        // renders "· via {helper}" when the RSVP's ActedById records a
        // helper who acted for the rsvper. The controller resolves the
        // helper half (EventController / GroupsController); the views
        // render it off EventRsvpEntry.HelperDisplayName.
        foreach (var view in new[]
        {
            "src/Kumunita.Web/Views/Event/Detail.cshtml",
            "src/Kumunita.Web/Views/Groups/EventDetail.cshtml",
        })
        {
            var src = Read(view);
            Assert.Contains("rsvp.HelperDisplayName", src);
            Assert.Contains("via-helper", src);
        }
    }

    [Fact(DisplayName = "I47: the events.via_label key exists in en/de/fr/da")]
    public void ViaLabelKey_ExistsInAllLanguages()
    {
        foreach (var lang in new[] { "en", "de", "fr", "da" })
        {
            var src = Read("src/Kumunita.Core/Localization/Keys", lang, "events.json");
            Assert.Contains("events.via_label", src);
        }
    }
}