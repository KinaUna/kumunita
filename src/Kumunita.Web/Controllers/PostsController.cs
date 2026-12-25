using Kumunita.Core.Identity;
using Kumunita.Core.Localization;
using Kumunita.Core.Moderation;
using Kumunita.Core.Posts;
using Kumunita.Core.UserInfo; // G07f — HelperActionId (the closed action vocabulary)
using Kumunita.Core.Query;
using Kumunita.Core.Tags;
using Kumunita.Core.UserInfo;
using Kumunita.Web.Models;
using Kumunita.Web.Security;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Kumunita.Web.Controllers;

/// <summary>
/// The community posts surface (M3, plan U7) — the three routes
/// <c>/community/{componentId}</c> (feed), <c>/posts/{id}</c> (detail +
/// one-level replies), <c>/posts/new</c> (compose). A *thin* HTTP layer
/// (ADR 0006-D): routes + authz + shape; all access decisions come from
/// <see cref="PostService"/> (the single decision path, C1 through C6); the
/// controller never re-derives access (the M2
/// <see cref="Kumunita.Web.Controllers.DirectoryController"/> M2 thin-
/// controller precedent, the same "route + authz + shape" pattern).
/// <para>
/// <b>§2.3 candidate-filter table at the Web layer</b> (the M3 Web-layer
/// precondition that Core never sees):
/// <list type="number">
/// <item>Unauthenticated ⇒ challenge (the <see cref="AuthorizeAttribute"/>) —
/// Core never sees an empty actor (Core requires a non-empty
/// <c>actorId</c>).</item>
/// <item>Missing/disabled component ⇒ 404 (via the
/// <see cref="IUserInfoService.GetComponentsAsync(bool)"/> candidate-set
/// read — a "which community?" precondition that the
/// <see cref="PostService.ListFeedAsync"/> feed query targets).
/// No candidate posts are loaded, no <c>AccessAudit</c> row (C-M3·2: the
/// component is a *feed organizer*, not a decision).</item>
/// <item>Present enabled component ⇒ <c>PostService.ListFeedAsync</c> —
/// the M3's §2.3 candidate-filter + single <c>CanSeeAsync</c> shape, the
/// Core's <see cref="PostToAuditableResource"/> adapter is the sole
/// <c>AccessAudit</c> subject (C3).</item>
/// </list>
/// <para>
/// <b>Detail / 403 shape:</b> a <see
/// cref="Kumunita.Core.Posts.PostService.GetPostAsync"/> result with
/// <c>Post = null</c> covers **both** "does not exist" (no decision row
/// ran, C3) and "audience denied" (the <c>CanAsync</c> decision row <i>was</i>
/// written — the audit trail distinguishes; M3 has no moderator
/// branch that changes the outcome, C5). The controller maps both to
/// the <see cref="StatusCode(int)"/> 403 shape — the M3's § U7 "403 on
/// denied, not a blank page" — because a 404 is information-leaky (its
/// shape distinguishes "id exists" from "id doesn't"; a generic 403
/// tells the viewer *nothing* about which ids are real).
/// <para>
/// <b>Write lane (POST /posts/new)</b> (the M3 write path, the M2
/// <see cref="Kumunita.Web.Controllers.ProfileController">Edit</see> POST
/// precedent): open the controller's own
/// <see cref="DocumentStore.LightweightSession()"/> session, delegate the
/// write to <see cref="PostService.CreatePostAsync"/> (the C3 same-
/// transaction lane: the service is the <b>caller</b> of the session,
/// and the service's <c>SaveChangesAsync</c> is the single write),
/// redirect to the new <c>/posts/{id}</c>. The <b>audience</b> editor
/// (a M2 reusable <see cref="Kumunita.Web.Models.AudienceEditorModel"/>,
/// the "reuse, don't re-invent" pin) round-trips through
/// <see cref="Kumunita.Web.Models.AudienceEditorModel.BuildAudience()"/>
/// (the single deserialization site — the M2 single-source pin) into the
/// <see cref="Kumunita.Core.Authorization.Audience"/> the
/// <see cref="PostDraft"/> carries — the <b>author's choice verbatim</b>
/// (ADR 0001-B), never a second <c>Audience</c> object. The component
/// picker (<c>ComponentId</c>) is a **feed organizer / candidate filter**
/// selection (C-M3·2): the component is *which community* the post
/// lands under, not an access decision — the audience is the *only*
/// access boundary on this form.
/// </para>
/// </summary>
[Authorize]
public sealed class PostsController(
    PostService posts,
    IModerationService moderation,
    IUserInfoService userInfo, ICommunityMembershipService community, IProfileSettingsService profileSettings, IGroupService groupService,
    ILocalizationService localization,
    IDocumentStore store,
    // ADR 0044 (TG lane) — the tag read seam. The Detail action renders the
    // post's tags (display names resolved in the viewer's language) and the
    // Edit GET pre-seeds the existing tag slugs for the tag-suggest input.
    // **Optional** (default null) so the existing test-construction sites
    // that build this controller without a tag service keep compiling —
    // the tag display/seed surfaces are no-ops when the seam is absent.
    // DI always supplies the live <c>ITagService</c> in the app.
    ITagService? tags = null,
    // ADR 0051 (extending ADR 0049 to the /community list surfaces) — the
    // per-request translation read seam, used only to auto-select which of an
    // item's pre-rendered variants (ADR 0022 posts, ADR 0026 community names)
    // is default-visible in the feed rows. **Optional** so any test-construction
    // site exercising the as-authored fallback keeps compiling; DI always
    // supplies the seam in the app. (PostService is sealed — this controller is
    // exercised by the integration/FACES lanes, not NSubstitute, per
    // TranslationDisplayTests.)
    ITranslationProvider? translationProvider = null,
    // G07f (IMPROVE-SOCIETY round 3) — the **one** shared Web helper that
    // answers "who is the editor while acting?" (the ADR 0308 D9 marker):
    // while acting as a managed account, the post's Edit/Delete render flags
    // compare against the managed account, never the raw actor (GD1). The
    // detail lane resolves it here; the helper lives in
    // <see cref="EditorSubject"/> — never a per-controller copy.
    EditorSubject? editorSubject = null) : Controller
{
    private static string? SubjectId(System.Security.Claims.ClaimsPrincipal user) =>
        KumunitaPrincipal.SubjectId(user);

    // G07f (IMPROVE-SOCIETY round 3) — the batch-1 editor posture: the
    // standing input the Edit/Delete render flags compare against. While the
    // acting-as marker (ADR 0308 D9) names a managed account, the editor is
    // that managed account (GD1 — acting as Ingrid shows Edit/Delete on
    // **Ingrid's** items, not the helper's own); otherwise the actor. The
    // resolution goes through the **one** shared EditorSubject helper
    // (Kumunita.Web.Security) — never a per-controller copy. The render
    // shape (ForAsync) enforces the live grant (invariant C-4) but does not
    // write the delegation.edit Allow row — ADR 0308 D1 as proposed,
    // owner confirmation at close: the mutation's ResolveEditorAsync alone
    // owns that row (GD2). When the helper
    // is absent (the pre-seam test-construction shape) the posture degrades
    // to the actor — the pre-G07f behaviour, never a widened lane.
    private async Task<string> ResolveEditorForRenderAsync(
        string actor, string actionId, string targetId)
    {
        if (string.IsNullOrEmpty(actor) || editorSubject is null)
            return actor;
        return await editorSubject.ForAsync(User, actionId, targetId);
    }

    // ── Feed (GET /community/{componentId}) ──────────────────────────────

    /// <summary>
    /// The community feed (F1/F2/F8/F9, the §2.3 candidate-filter shape):
    /// the visible posts for <paramref name="componentId"/> (the
    /// candidate filter is the component's <c>Post</c> set — a *feed
    /// organizer*, never an access decision; C-M3·2) + the hidden count
    /// (the <see cref="FeedResult.HiddenCount"/> row's count; the hidden
    /// posts' rows' fields never reach the view model — F1/F2).
    /// §2.3 row 2 (missing/disabled component) is a 404 at this layer;
    /// §2.3 row 1 (unauth) is the <see cref="AuthorizeAttribute"/>.
    /// </summary>
    [HttpGet("/community/{componentId}")]
    public async Task<IActionResult> Index([FromRoute] string componentId, int page = 1,
        string? sort = null, string? dir = null)
    {
        if (string.IsNullOrEmpty(componentId))
            return NotFound();

        var actor = SubjectId(User) ?? string.Empty;

        // M26 U10 (C-SORT·3) — the ?sort=/?dir= → SortSpec mapping is Web-only:
        // read the query params, parse against the surface's closed allowlist
        // (the Core SortKeys.Parse), pass the resolved SortSpec? to the seam.
        // A null pair (the viewer chose no sort) → null SortSpec → the seam's
        // current hardcoded order exactly (C-SORT·2, F1).
        var feedSort = HasSortParam(sort, dir)
            ? SortKeys.Parse(sort, dir, PostFeedAllowedKeys, "created", defaultDir: true)
            : null;

        // §2.3 row 2 — the missing/disabled-component 404. The
        // <see cref="IUserInfoService.GetComponentsAsync(bool)"/>
        // candidate set (M3's single freeze-surface ADD — the composer's
        // component picker, the feed's grouping, the feed's candidate
        // filter — the same read lane serves all three) is a *candidate*
        // set, never a visible set (C-M3·2) and never an <c>AccessAudit</c>
        // subject (C-M3·2; the Core-layer seam test
        // GetComponentsAsync_CandidateFilterEmitsNoAuditRow pins this).
        var components = await profileSettings.GetComponentsAsync(enabledOnly: true);
        var component = components.FirstOrDefault(c => c.Id == componentId);
        if (component is null)
            // §2.3 row 2: missing/disabled component — the pre-feed
            // 404 (no candidate posts loaded, no audit row). A disabled
            // component is the same class of bug as a missing one —
            // the "enabledOnly" flag on the read is the Web-layer
            // pin, the Core never branches on <c>Enabled</c> for its
            // own access decision.
            return NotFound();

        // A guardian-blocked community is invisible to the child — the same
        // 404 shape as a missing/disabled one (the MessagingRestricted "hide
        // the surface" precedent). This works for a MANDATORY community too:
        // the child's effective set (GetEffectiveCommunityIdsAsync) excludes
        // it even though their implicit membership cannot be removed (ADR 0012).
        // Admin/moderator standing is unaffected (they still manage it) — the
        // block is the child's personal ceiling, read from the child's profile.
        // (`actor` is non-nullable by construction — `SubjectId(User) ?? string.Empty` —
        // so the `actor is not null` guard it carried before was always true; dropping
        // it also clears a Roslyn dataflow quirk (CS8604) that only this site tripped.)
        if (!KumunitaPrincipal.IsGlobalAdmin(User)
            && !KumunitaPrincipal.HasRole(User, Roles.ModeratorComponent(componentId)))
        {
            var effective = await userInfo.GetEffectiveCommunityIdsAsync(actor);
            if (effective is null || !effective.Contains(componentId))
                return NotFound();
        }

        // The resident's items-per-page preference (FeedPaging resolves
        // Profile.PageSize → PageSizer default/clamp); a no-actor read uses the
        // platform default. Passed to the seam (the Skip/Take window) and the
        // pager's PageSize.
        int pageSize = await FeedPaging.PageSizeAsync(userInfo, actor);
        var feed = await posts.ListFeedAsync(componentId, actor, page: page, sort: feedSort, pageSize: pageSize);

        // Whether the current viewer holds a posting right on *this* community —
        // the exact rule the composer's POST gate enforces (AccessibleComponentsAsync
        // mirrors PostService.CreatePostAsync's gate). Drives the "Write a post"
        // button's visibility in the view: if the viewer can't post to this
        // component, the button would just dead-end on the composer, so we hide it.
        var accessible = await AccessibleComponentsAsync(User);
        var canPost = accessible.Any(c => c.Id == componentId);

        // ADR 0012 — the feed-header surface flags (the CommunityController
        // route gates are the SoD walls; these only decide what the view
        // offers to this viewer): mandatory state (the badge), management
        // standing (the "Manage" link), the self-leave offer (a member with
        // no management standing, optional community only).
        var manages = KumunitaPrincipal.IsGlobalAdmin(User)
            || KumunitaPrincipal.HasRole(User, Roles.ModeratorComponent(componentId));
        var isMandatory = component.Mandatory;
        var canLeave = canPost && !manages && !isMandatory;

        // ADR 0026 / ADR 0053 — the feed-header "Translations" link (next to
        // the ADR 0012 "Manage members" link): offered when the viewer holds
        // the community's translation standing (GlobalAdmin ∪ Translator —
        // the same rule the dedicated page's gate accepts; a component
        // moderator may view the rows via the page but the feed only
        // advertises it to the standing that acts on it).
        var canTranslate = community.CanTranslateCommunity(
            actor, KumunitaPrincipal.RoleSet(User));

        // ADR 0051 — extend ADR 0049's default-visible-variant rule (already in
        // force on the detail views) to this list surface: the feed header shows
        // the community's name in the viewer's current language when a
        // translation exists (else the authored name), and each row shows the
        // post's title/body in the viewer's current language when a translation
        // exists (else the authored — the ADR 0022 floor). One read of the shared
        // per-request chain; a "a read, not a decision" surface (the feed's
        // CanSeeAsync already ran). No Core / schema change.
        string? effLang = null;
        if (translationProvider is not null)
        {
            effLang = await EffectiveLanguageCode.ResolveAsync(HttpContext?.Request, localization, translationProvider);
            component.Name = await ResolveCommunityNameAsync(component.Id, component.Name, effLang);
            foreach (var p in feed.Visible)
                await ApplyTranslationToPostAsync(p, effLang);
        }
        // The sidebar directory (the viewer's own community list, the
        // airy-side-list rail) shows each community's name in the viewer's
        // current language when a translation exists (the ADR 0026 floor),
        // matching the header and the row badges above — the ADR 0051 extension
        // to the community directory surface (a read, not a decision: the
        // component's enabled-visibility gate already ran).
        var accessibleLinks = new List<CommunityLink>(accessible.Count);
        foreach (var c in accessible)
            accessibleLinks.Add(new CommunityLink(
                c.Id,
                effLang is not null ? await ResolveCommunityNameAsync(c.Id, c.Name, effLang) : c.Name));

        // ADR 0226 — one batched read for the page's reply counts (the feed card footer).
        var replyCounts = await posts.CountRepliesAsync(feed.Visible.Select(p => p.Id).ToList());
        var items = new List<PostListItem>(feed.Visible.Count);
        foreach (var post in feed.Visible)
        {
            // The author's display name — a <c>GetProfileAsync</c> read
            // (a *display* lookup, never an <c>AccessAudit</c> subject;
            // the audience decision is <b>already made</b> by
            // <see cref="PostService.ListFeedAsync"/>'s single
            // <c>CanSeeAsync</c> call). The M2
            // <see cref="Kumunita.Web.Controllers.GroupsController"/>
            // detail display-name precedent (N+1 acceptable; the
            // feed's <c>Post</c> count is small by design — a
            // neighborhood, not a firehose).
            var profile = await userInfo.GetProfileAsync(post.AuthorId);
            var preview = MarkdownRenderer.PlainTextPreview(post.Body, 200);
            items.Add(new PostListItem(
                post.Id,
                post.Title,
                preview,
                post.Created,
                profile?.DisplayName ?? post.AuthorId,
                post.AuthorId,
                ReplyCount: replyCounts.GetValueOrDefault(post.Id),
                AuthorActedById: post.ActedById));
        }

        return View(new FeedViewModel
        {
            ComponentId = componentId,
            ComponentName = component.Name,
            Items = items,
            Total = feed.Total,
            CanPost = canPost,
            IsMandatory = isMandatory,
            CanManageCommunity = manages,
            CanTranslateCommunity = canTranslate,
            CanLeaveCommunity = canLeave,
            // The viewer's own community directory only: communities they have
            // access to (membership ∪ moderator scope ∪ GlobalAdmin — the same
            // <see cref="AccessibleComponentsAsync"/> rule driving CanPost). A
            // viewer with no reachable communities renders no pill directory;
            // a GlobalAdmin still sees every enabled community.
            Communities = accessibleLinks,
            // M26 U10 (C-SORT·8) — the pager-carry rule: when the request
            // carried a sort (a non-blank ?sort=), the sort/dir pairs join the
            // pager's FilterParams so prev/next preserve the sort across HasMore
            // windows. An unsorted read leaves the FilterParams empty —
            // byte-identical to pre-M26 (C-SORT·2).
            Pager = BuildFeedPager(componentId, page, pageSize, feed.HasMore, sort, dir),
            // M26 U10 (D-SORT·5) — the one shared sort control. Non-null here
            // because this surface offers sorting; the _Sort partial renders
            // the link set over the closed allowlist (created/modified/title).
            // A null Sort (a no-sort surface, U11–U15) would render nothing
            // (the _Pager null ⇒ no partial precedent).
            Sort = SortViewModel.ForRoute(
                $"/community/{componentId}",
                currentKey: feedSort?.Key,
                currentDir: feedSort is { } s ? (s.Descending ? "desc" : "asc") : null,
                options: [
                    ("created", "desc"),
                    ("modified", "desc"),
                    ("title", "asc"),
                ]),
        });
    }

    // M26 U10 (C-SORT·1) — the community post feed's closed sort allowlist
    // (design §2.2 row 1: created/modified/title; surface default created desc).
    private static readonly IReadOnlySet<string> PostFeedAllowedKeys =
        new HashSet<string>(StringComparer.Ordinal) { "created", "modified", "title" };

    // M26 U10 (C-SORT·3) — the sort param is "carried" only when the request
    // actually specified one (a non-blank key). ?dir= alone (no key) is not
    // a sort choice; the seam sees null → the default order (C-SORT·2, F1).
    private static bool HasSortParam(string? sort, string? dir)
        => !string.IsNullOrWhiteSpace(sort);

    // M26 U10 (C-SORT·8) — build the pager's FilterParams: the existing
    // page/filters (none on this surface, D9) + the sort/dir pairs only when
    // the request carried them (a non-blank ?sort=). The existing Pager/HasMore
    // behavior is otherwise untouched (the one-page no-render null is
    // preserved). The pairs echo the request's own values (the way the M7
    // filters ride along) so prev/next preserve the sort across windows.
    private static PagedViewModel? BuildFeedPager(
        string componentId, int page, int pageSize, bool hasMore, string? sort, string? dir)
    {
        if (page <= 1 && !hasMore)
            return null;

        return PagedViewModel.ForRoute(
            $"/community/{componentId}", page, pageSize, hasMore,
            SortViewModel.SortFilterParams(sort, dir));
    }

    // ── All-sections feed (GET /community) ────────────────────────────────

    /// <summary>
    /// The all-sections community feed: the union of visible posts across
    /// every <b>enabled</b> <c>Component</c>, each row labelled with its
    /// section name (the <see cref="PostListItem.ComponentName"/> badge).
    /// <para>
    /// The same ADR invariants as the single-section feed apply:
    /// <see cref="PostService.ListAllFeedAsync"/> is the seam — one
    /// <c>CanSeeAsync</c> pass over the whole candidate set (C6/C-M3·3),
    /// one aggregate <c>AccessAudit</c> row (not one per component; a
    /// per-component call would leak "which components hold content" via
    /// the audit lane). The <see cref="IUserInfoService.GetComponentsAsync(bool)"/>
    /// candidate set (enabled only) is the *feed organizer* — never an
    /// access decision (C-M3·2).
    /// </para>
    /// <para>
    /// When no enabled components exist (a bootstrap edge), the action
    /// renders an empty feed (the "no posts yet" shape, not a 404 — a 404
    /// would be indistinguishable from a missing route).
    /// </para>
    /// </summary>
    [HttpGet("/community")]
    public async Task<IActionResult> AllSections(int page = 1, string? sort = null, string? dir = null)
    {
        var actor = SubjectId(User) ?? string.Empty;

        // M26 U11 (C-SORT·3) — same Web-only sort mapping as the Index reference
        // surface (U10); the allowlist is the same post-feed set (created/modified/title).
        var feedSort = HasSortParam(sort, dir)
            ? SortKeys.Parse(sort, dir, PostFeedAllowedKeys, "created", defaultDir: true)
            : null;

        var components = await profileSettings.GetComponentsAsync(enabledOnly: true);
        // The viewer's posting reach is the same rule the composer's POST gate uses
        // (AccessibleComponentsAsync mirrors PostService.CreatePostAsync's gate). On
        // the all-sections feed, "Write a post" is offered only when the viewer can
        // actually post to *at least one* enabled community — otherwise the button
        // would just dead-end on an empty composer.
        var accessible = await AccessibleComponentsAsync(User);
        var canPost = accessible.Count > 0;

        if (components.Count == 0)
        {
            // M26 U11 (D-SORT·5) — the sort control is offered even on the
            // empty-feed shape (the same U10 Index precedent): the closed
            // allowlist is a surface property, not a data property, and the
            // control's links are well-formed (an empty page) when clicked.
            return View("Index", new FeedViewModel
            {
                ComponentName = "Community",
                Items = [],
                Total = 0,
                CanPost = false, // no communities at all, so no posting right to offer
                Sort = SortViewModel.ForRoute(
                    "/community",
                    currentKey: feedSort?.Key,
                    currentDir: feedSort is { } empty ? (empty.Descending ? "desc" : "asc") : null,
                    options: [
                        ("created", "desc"),
                        ("modified", "desc"),
                        ("title", "asc"),
                    ]),
            });
        }

        var componentIds = components.Select(c => c.Id).ToList();
        var nameByComponentId = components.ToDictionary(c => c.Id, c => c.Name);

        int pageSize = await FeedPaging.PageSizeAsync(userInfo, actor);
        var feed = await posts.ListAllFeedAsync(componentIds, actor, page: page, sort: feedSort, pageSize: pageSize);

        // ADR 0051 — the all-sections feed shows each post + its section name in
        // the viewer's current language when a translation exists, else the
        // authored-in text (the ADR 0022/0026 floor). One read of the shared
        // per-request chain; a read, not a decision (ListAllFeedAsync's
        // CanSeeAsync already ran). No Core / schema change.
        string? effLang = null;
        if (translationProvider is not null)
        {
            effLang = await EffectiveLanguageCode.ResolveAsync(HttpContext?.Request, localization, translationProvider);
            foreach (var c in components)
                nameByComponentId[c.Id] = await ResolveCommunityNameAsync(c.Id, nameByComponentId[c.Id], effLang);
            foreach (var p in feed.Visible)
                await ApplyTranslationToPostAsync(p, effLang);
        }
        // The sidebar directory (the viewer's own community list, the
        // airy-side-list rail) shows each community's name in the viewer's
        // current language when a translation exists (the ADR 0026 floor),
        // matching the row section badges above — the ADR 0051 extension to the
        // community directory surface (a read, not a decision: the component's
        // enabled-visibility gate already ran).
        var accessibleLinks = new List<CommunityLink>(accessible.Count);
        foreach (var c in accessible)
            accessibleLinks.Add(new CommunityLink(
                c.Id,
                effLang is not null ? await ResolveCommunityNameAsync(c.Id, c.Name, effLang) : c.Name));

        // ADR 0226 — one batched read for the page's reply counts (the feed card footer).
        var replyCounts = await posts.CountRepliesAsync(feed.Visible.Select(p => p.Id).ToList());
        var items = new List<PostListItem>(feed.Visible.Count);
        foreach (var post in feed.Visible)
        {
            var profile = await userInfo.GetProfileAsync(post.AuthorId);
            var preview = MarkdownRenderer.PlainTextPreview(post.Body, 200);
            items.Add(new PostListItem(
                post.Id,
                post.Title,
                preview,
                post.Created,
                profile?.DisplayName ?? post.AuthorId,
                post.AuthorId,
                nameByComponentId.TryGetValue(post.ComponentId, out var name) ? name : null,
                post.ComponentId,
                replyCounts.GetValueOrDefault(post.Id),
                AuthorActedById: post.ActedById));
        }

        return View("Index", new FeedViewModel
        {
            ComponentName = "Community",
            Items = items,
            Total = feed.Total,
            CanPost = canPost,
            // The viewer's own community directory only — the same reachable
            // set that drives CanPost above (a member sees their communities,
            // a GlobalAdmin sees every enabled one), so a viewer with no
            // reachable communities renders no pill directory.
            Communities = accessibleLinks,
            // M7 (ADR 0090 D5) — the pager (F2 one-page no-render pin): null on
            // a single page so the _Pager partial renders nothing. No filter
            // form on this surface (D9) — the links carry ?page=N only.
            // M26 U11 (C-SORT·8) — the pager-carry rule (the U10 Index
            // reference, reused): when the request carried a sort (a non-blank
            // ?sort=), the sort/dir pairs join the pager's FilterParams so
            // prev/next preserve the sort. An unsorted read leaves the
            // FilterParams empty — byte-identical to pre-M26 (C-SORT·2).
            Pager = (feed.HasMore || page > 1)
                ? PagedViewModel.ForRoute("/community", page, pageSize, feed.HasMore,
                    SortViewModel.SortFilterParams(sort, dir))
                : null,
            // M26 U11 (D-SORT·5) — the one shared sort control (the U10
            // reference, reused — no fork): the closed post-feed allowlist
            // (created desc, modified desc, title asc — design §2.2 row 1).
            Sort = SortViewModel.ForRoute(
                "/community",
                currentKey: feedSort?.Key,
                currentDir: feedSort is { } fs ? (fs.Descending ? "desc" : "asc") : null,
                options: [
                    ("created", "desc"),
                    ("modified", "desc"),
                    ("title", "asc"),
                ]),
        });
    }

    // ── ADR 0051 — list-surface variant selection (the Web-layer helpers) ──

    /// <summary>
    /// ADR 0051 — pick the community's name in the viewer's current language
    /// from its user-added name/description translation (ADR 0026), falling
    /// back to the authored <paramref name="fallbackName"/> when no translation
    /// row for <paramref name="effLang"/> exists or its name is blank (the
    /// ADR 0026 floor). A "a read, not a decision" surface — the community's
    /// enabled-visibility gate already ran; this only chooses which stored,
    /// human-authored row to show.
    /// </summary>
    private async Task<string> ResolveCommunityNameAsync(string componentId, string fallbackName, string effLang)
    {
        if (translationProvider is null)
            return fallbackName;
        var translations = await community.GetCommunityTranslationsAsync(componentId);
        var match = translations.FirstOrDefault(t => String.Equals(t.LanguageCode, effLang, StringComparison.OrdinalIgnoreCase));
        return match is not null && !string.IsNullOrWhiteSpace(match.Name) ? match.Name : fallbackName;
    }

    /// <summary>
    /// ADR 0051 — in place, swap <paramref name="post"/>'s Title/Body to the
    /// translation row in the viewer's current language when one exists: the
    /// translation's body (required on the row), and its title when non-blank
    /// (otherwise the authored title is kept — the ADR 0022 floor). A read, not
    /// a decision: the post's <c>CanSeeAsync</c> already ran in the feed read.
    /// No content is generated, rewritten, or fetched — only the exact
    /// human-authored row (ADR 0018/0022) is selected.
    /// </summary>
    private async Task ApplyTranslationToPostAsync(Post post, string effLang)
    {
        if (translationProvider is null)
            return;
        var translations = await posts.GetPostTranslationsAsync(post.Id);
        var match = translations.FirstOrDefault(t => String.Equals(t.LanguageCode, effLang, StringComparison.OrdinalIgnoreCase));
        if (match is null)
            return;
        if (!string.IsNullOrWhiteSpace(match.Title))
            post.Title = match.Title; // blank translation title → the authored-in title
        post.Body = match.Body; // Body is required on a translation row
    }

    // ── Detail + one-level replies (GET /posts/{id}) ─────────────────────

    /// <summary>
    /// A post's detail + its one-level replies (F10, §2.4 4-shape table):
    /// the <see cref="Kumunita.Core.Posts.PostService.GetPostAsync"/>
    /// shape — one <c>CanAsync</c> decision row (C-M3·3, C6), the
    /// <b>already-authorized</b> reply list (C-M3·1: no second
    /// <c>Can*Async</c> on a reply — the reply's visibility inherits the
    /// parent's single <c>Read</c> decision; a
    /// <b>Denied</b> parent <b>short-circuits</b> at the parent — the
    /// replies' rows are *not* loaded at the Core layer either). A
    /// missing post is the same <c>Post = null</c> shape (the "no
    /// decision row ran" vs. "decision row Deny'd" distinction is on
    /// the <c>AccessAudit</c> row, not the Web shape) — the controller
    /// maps both to the 403 fail-closed (the §2.3 "403 on denied, not
    /// a blank page"; a 404 is information-leaky about which ids are
    /// real).
    /// </summary>
    [HttpGet("/posts/{id}")]
    public async Task<IActionResult> Detail([FromRoute] string id)
    {
        if (string.IsNullOrEmpty(id))
            return NotFound();

        var actor = SubjectId(User) ?? string.Empty;

        var result = await posts.GetPostAsync(id, actor);
        if (result.Post is null)
        {
            // Forbid() is the idiomatic ASP.NET Core 403 (the "403 on
            // denied, not a blank page" § U7 pin). Deliberately not
            // NotFound(): a 404 says "this id is not real" — the very
            // information-leak the §2.3 fail-closed posture avoids.
            return Forbid();
        }

        // The author's display name (a <c>GetProfileAsync</c> read, not
        // a decision — the audience decision is already made by
        // <see cref="PostService.GetPostAsync"/>'s single
        // <c>CanAsync</c> call). The M2
        // <see cref="Kumunita.Web.Controllers.GroupsController"/> detail
        // display-name precedent.
        var authorProfile = await userInfo.GetProfileAsync(result.Post.AuthorId);

        // The <b>already-authorized</b> reply list (C-M3·1: no
        // re-check in the controller; no second <c>Can*Async</c> call —
        // the reply's visibility inherits the parent's single
        // <c>Read</c> decision; the parent's Allow was the
        // <see cref="PostService.GetPostAsync"/> shape, so the replies
        // are all "visible under the parent"). Each reply's
        // <see cref="Kumunita.Web.Models.ReplyItem.AuthorDisplayName"/>
        // is a <c>GetProfileAsync</c> read (the N+1 acceptable — the
        // reply count is small by design; one-level).
        // ADR 0022 — the post's user-added translations (a "a read, not a
        // decision" surface; the parent's single Read decision already ran in
        // GetPostAsync) and the enabled-catalog language set the chips /
        // "add a translation" candidate list render from.
        var postTranslations = await posts.GetPostTranslationsAsync(result.Post.Id);
        var enabledLanguages = await ComposerSeedOptions.SeedLanguagePickerAsync(localization);
        var translationCodes = postTranslations.Select(t => t.LanguageCode).ToHashSet();
        var languages = enabledLanguages
            .Select(l => new LanguageOption(l.Code, l.NativeName, translationCodes.Contains(l.Code)))
            .ToList();
        var actorRoles = KumunitaPrincipal.RoleSet(User);
        var canTranslate = PostTranslationPolicy.CanAddTranslation(
            result.Post.GroupId.Length > 0, result.Post.ComponentId, result.Post.AuthorId, actor, actorRoles);

        // G07f — the editor the post's Edit/Delete render flags compare
        // against (GD1): while acting as a managed account (the ADR 0308 D9
        // marker) the standing input is the **managed account** — Ingrid's
        // post shows Edit/Delete to a helper acting as Ingrid, and the
        // helper's own post doesn't (and the reverse when not acting). The
        // read/visibility lane above stays actor-scoped (the plan row: do not
        // widen); only the write-posture flag moves. Out-of-scope acting
        // refuses at the seam (<see cref="UnauthorizedAccessException"/>) —
        // mapped to the same 403 posture as the write lanes.
        var editor = await ResolveEditorForRenderAsync(actor, HelperScope.HelperActionId.Post, result.Post.Id);

        // ADR 0044 (TG lane) — the post's tags, resolved to display names in
        // the viewer's language (the ADR 0005 preference order —
        // ListForActorAsync already does the TagTranslation lookup). A "a
        // read, not a decision" surface: the post's single Read decision ran
        // in GetPostAsync above, and the tag seam is access-scoped by
        // construction (C-TG·1 — a tag is a label, never a gate; a dangling
        // TagId whose Tag row the actor can't resolve is simply dropped, so
        // a broken reference renders as *nothing*, not a 404/error). One
        // read of the shared per-request chain; N+1 not applicable (a single
        // base-query call, the M2 GroupsController display-name precedent).
        // No ITagService (test construction site) ⇒ empty list (no-op).
        var tagRows = new List<(string Slug, string DisplayedName)>();
        if (tags is not null && result.Post.TagIds.Count > 0)
        {
            var postTagIds = result.Post.TagIds.ToHashSet(StringComparer.Ordinal);
            // The viewer's per-request effective language (ADR 0005 / ADR 0049 —
            // the exact <c>EffectiveLanguageCode</c> chain the group-name and
            // post-translation surfaces use) so a tag's <c>TagTranslation</c> in
            // that language resolves; null (test-construction site) falls to the
            // instance-default → en floor.
            var tagPreferred = await EffectiveLanguageCode.ResolvePreferredAsync(HttpContext?.Request, localization, translationProvider);
            var readable = await tags.ListForActorAsync(actor, tagPreferred);
            tagRows = readable
                .Where(t => postTagIds.Contains(t.Tag.Id))
                .Select(t => (Slug: t.Tag.Slug, DisplayedName: t.DisplayedName))
                .OrderBy(x => x.DisplayedName, StringComparer.Ordinal)
                .ThenBy(x => x.Slug, StringComparer.Ordinal)
                .ToList();
        }

        // Batch-load every reply's translations up front (one query for the
        // whole reply list — the M2 read-lane "one query per surface" preference).
        var replyIds = result.Replies.Select(r => r.Id).ToList();
        var allReplyTranslations = await posts.GetReplyTranslationsAsync(replyIds);
        var translationsByReply = allReplyTranslations
            .GroupBy(t => t.ReplyId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<Kumunita.Core.Posts.ReplyTranslation>)g.ToList());

        var replyItems = new List<ReplyItem>(result.Replies.Count);
        foreach (var reply in result.Replies)
        {
            var replyAuthorProfile = await userInfo.GetProfileAsync(reply.AuthorId);
            // ADR 0022 — the reply's standing is its parent's (community lane,
            // same component scope); the reply's own author is the Owner branch.
            var canTranslateReply = PostTranslationPolicy.CanAddTranslation(
                result.Post.GroupId.Length > 0, result.Post.ComponentId, reply.AuthorId, actor, actorRoles);
            replyItems.Add(new ReplyItem(
                reply.Id,
                replyAuthorProfile?.DisplayName ?? reply.AuthorId,
                reply.AuthorId,
                reply.Body,
                reply.Created,
                reply.Modified,
                // G07f (GD1) — the reply's Edit/Delete posture compares
                // against the resolved **editor** (while acting as Ingrid,
                // Ingrid's replies show Edit/Delete), not the raw actor.
                string.Equals(reply.AuthorId, editor, StringComparison.Ordinal),
                translationsByReply.TryGetValue(reply.Id, out var trs) ? trs : [],
                canTranslateReply,
                reply.DeletedAt, reply.LanguageCode,
                reply.ActedById)); // ADR 0308 D4 — the acting-as pair ("· via {helper}" label)
        }

        // ADR 0018 — the reply form's authored-in language picker options
        // (the enabled catalog, the SeedLanguagePickerAsync source), stored
        // on ViewData (the same read-only channel the composer's grant
        // picker uses — the detail VM is a projection, not a form-bound
        // model, so it does not carry picker option lists).
        ViewData["Reply_Languages"] = enabledLanguages;

        // Back-link display name — the post's community name in the viewer's
        // language (the ADR 0026 floor, exactly the feed's
        // ResolveCommunityNameAsync idiom; a read, not a decision: the
        // post's single Read decision already ran in GetPostAsync). A
        // display gap, not an error: when the component cannot be resolved
        // the raw ComponentId stays the fallback (the page still renders).
        string? communityName = null;
        if (result.Post.ComponentId.Length > 0)
        {
            communityName = (await profileSettings.GetComponentsAsync(enabledOnly: true))
                .FirstOrDefault(c => c.Id == result.Post.ComponentId)?.Name;
            if (communityName is not null && translationProvider is not null)
            {
                string? backLinkLang = await EffectiveLanguageCode.ResolveAsync(HttpContext?.Request, localization, translationProvider);
                communityName = await ResolveCommunityNameAsync(result.Post.ComponentId, communityName, backLinkLang);
            }
        }

        return View(new PostDetailViewModel
        {
            Post = result.Post,
            AuthorDisplayName = authorProfile?.DisplayName ?? result.Post.AuthorId,
            AuthorSubjectId = result.Post.AuthorId,
            AuthorActedById = result.Post.ActedById,
            Replies = replyItems,
            // G07f (GD1) — the post's Edit/Delete posture compares against
            // the resolved editor (while acting as Ingrid, Ingrid's post
            // shows Edit/Delete; the helper's own doesn't).
            IsAuthor = string.Equals(result.Post.AuthorId, editor, StringComparison.Ordinal),
            PostTranslations = postTranslations,
            Languages = languages,
            CanTranslate = canTranslate,
            OriginalLanguageCode = result.Post.LanguageCode, // TD·1/TD·4 (ADR 0027) — the authored-in code, read from the ADR 0018 field.
            Tags = tagRows,
            CommunityDisplayName = communityName ?? result.Post.ComponentId,
        });
    }

    // ── Compose (GET + POST /posts/new) ──────────────────────────────────

    /// <summary>
    /// The composer's <c>GET</c>. Seeds the form with:
    /// <list type="bullet">
    /// <item><b>Component picker</b> (a <c>ComponentId</c> dropdown) —
    /// the <see cref="IUserInfoService.GetComponentsAsync(bool)"/>
    /// candidate set (M3's single freeze-surface ADD; C-M3·2: a *feed
    /// organizer* / *candidate filter*; the composer's picker is the
    /// "which community is this post for" bucket, never an access
    /// decision). Enabled only (the disabled components are not
    /// visible to the user — the "not on this form" shape,
    /// not a "visible but not pickable" shape).</item>
    /// <item><b>Audience editor</b> (a <see
    /// cref="Kumunita.Web.Models.AudienceEditorModel"/> — the M2
    /// reuse-verbatim pin, U7's "reuse, don't re-invent") — seeded
    /// with the bootstrap self-only shape (ADR 0001-B; invariant C1: an
    /// empty audience's <b>owner branch</b> is the only way the author
    /// sees their own draft, so the editor's <b>default</b> is an
    /// *empty audience* — the "you'll only see this post yourself
    /// until you add a grant" shape; the user adds a grant to share
    /// it, never the reverse).</item>
    /// </list>
    /// A missing/unreadable component list is fail-safe: the form seeds
    /// an empty shape (the M2
    /// <see cref="Kumunita.Web.Controllers.ProfileController">Edit</see>
    /// GET's "missing <c>Profile</c> row ⇒ empty editor" precedent). The
    /// picker itself is the <b>poster-reachable</b> enabled set (the
    /// <see cref="AccessibleComponentsAsync"/> rule mirrors the POST gate
    /// in <see cref="PostService.CreatePostAsync"/>), not the full enabled
    /// set.
    /// </summary>
    /// <summary>
    /// The enabled components <paramref name="user"/> can post to — the
    /// picker's candidate set, filtered by the **same** posting-right rule the
    /// <see cref="PostService.CreatePostAsync"/> gate applies at POST time:
    /// a <c>GlobalAdmin</c> sees every enabled component; a per-component
    /// Moderator (<see cref="Kumunita.Core.Identity.Roles.ModeratorComponent(string)"/>
    /// claim) sees their scoped components **plus** any explicit memberships;
    /// everyone else sees only the components they hold a
    /// <c>ComponentMembership</c> row for. Keeping the picker and the POST
    /// gate on one rule is what stops a plain member from selecting a
    /// community they can never post to (the POST gate remains the
    /// authoritative deny and is unchanged).
    /// </summary>
    private async Task<IReadOnlyList<Component>> AccessibleComponentsAsync(
        System.Security.Claims.ClaimsPrincipal user)
    {
        var all = await profileSettings.GetComponentsAsync(enabledOnly: true);

        if (KumunitaPrincipal.IsGlobalAdmin(user))
            return all; // GlobalAdmin bypasses the membership check

        var accessible = new HashSet<string>();
        var subject = SubjectId(user);
        if (!string.IsNullOrEmpty(subject))
            // The EFFECTIVE community set — raw membership MINUS the guardian's
            // per-community block (Profile.BlockedCommunityIds). This is the
            // child's own posting reach + the sidebar community directory, so a
            // guardian-blocked community (a mandatory one included — ADR 0012's
            // "cannot remove" is bypassed by "block") is hidden from both. A
            // non-child reads the identical set to the raw read.
            accessible.UnionWith(await userInfo.GetEffectiveCommunityIdsAsync(subject));

        // Per-component Moderator scope grants a posting right on top of
        // explicit membership rows (the same claim set the POST gate reads).
        var prefix = Kumunita.Core.Identity.Roles.ModeratorComponent(string.Empty); // "moderator:"
        foreach (var role in KumunitaPrincipal.RoleSet(user))
        {
            if (role.StartsWith(prefix, StringComparison.Ordinal) && role.Length > prefix.Length)
                accessible.Add(role[prefix.Length..]);
        }

        return all.Where(c => accessible.Contains(c.Id)).ToList();
    }

    // U05, IMPROVE lane — the composer trio is defined once in
    // <see cref="ComposerSeedOptions"/>; the per-controller stubs that used to
    // live here are deleted (C11 — the call sites call the helper directly).

    /// <summary>
    /// The create-lane composer's <b>default authored-in language</b> (the
    /// picker's pre-selection): the actor's per-request **effective**
    /// language (ADR 0049 — the <c>kumunita.locale</c> cookie → first enabled
    /// <c>Accept-Language</c> match → instance default → <c>en</c> floor, the
    /// exact <see cref="EffectiveLanguageCode.ResolveAsync"/> chain the
    /// <c>&lt;kw-l&gt;</c> TagHelper resolves UI strings through) — "write in
    /// the language you're reading in", the ADR 0018 "instance default"
    /// pre-selection generalized. A null <see cref="ITranslationProvider"/>
    /// (test-construction site) falls back to the instance default — the
    /// legacy behavior, so the existing mock sites keep passing.
    /// </summary>
    private async Task<string> ResolveComposeDefaultLanguageAsync()
    {
        if (translationProvider is null)
            return await localization.GetDefaultLanguageCodeAsync().ConfigureAwait(false);
        return await EffectiveLanguageCode.ResolveAsync(HttpContext?.Request, localization, translationProvider).ConfigureAwait(false);
    }

    [HttpGet("/posts/new")]
    public async Task<IActionResult> New()
    {
        // The picker is seeded with the poster-reachable set only: a plain
        // member no longer sees communities they cannot post to; the POST
        // gate in <see cref="PostService.CreatePostAsync"/> remains the
        // authoritative deny (mapped to a form error).
        var components = await AccessibleComponentsAsync(User);

        // The composer's default selection is the *first* enabled, reachable
        // component (a "which community?" — not a "which is my
        // default?"). A "no reachable components" shape is a
        // fail-closed empty form (the §2.3 404 shape, not on the
        // composer — the user can still sign-in / create a component
        // via M1's seeder; the "no enabled components" edge is a
        // bootstrap edge, not a runtime error).
        var first = components.FirstOrDefault();
        var model = new PostComposeViewModel
        {
            Components = components.Select(c => (c.Id, c.Name)).ToList(),
            ComponentId = first is null ? string.Empty : first.Id, // empty when zero reachable components
            Languages = await ComposerSeedOptions.SeedLanguagePickerAsync(localization), // ADR 0018 — the authored-in language picker.
            // ADR 0018 / ADR 0049 — pre-select the actor's current effective
            // language so the picker highlights the right option and a
            // no-change submit is a concrete BCP-47 code (never an empty row).
            LanguageCode = await ResolveComposeDefaultLanguageAsync(),
            // ADR 0036 — the composer's <b>default</b> audience is
            // "all community members": CommunityVisible is seeded
            // <c>true</c> (the community branch allows every member of
            // the target component), grants stay empty (the granular
            // picker is hidden until the poster opts into a narrower
            // audience). Unchecking the box and adding grants is the
            // opt-in to granular restriction — the audience written on
            // <c>POST</c> is still the composer's verbatim choice
            // (ADR 0001-B; the M2
            // <see cref="Kumunita.Web.Controllers.ProfileController"/>
            // "never a second audience object" pin applies verbatim
            // here: exactly one <c>Audience</c> is the writer's
            // shape at the <c>POST</c>).
            Audience = new AudienceEditorModel
            {
                Mode = "Any",
                Grants = "[]",
                CommunityVisible = true,
            },
        };

        // The "Who to grant to" option lists (verified residents +
        // groups) the shared _GrantPickers partial renders — the same
        // single source the M2 Profile/Edit editor uses.
        await ComposerSeedOptions.SeedGrantPickerOptionsAsync(this, userInfo, groupService, profileSettings);

        return View(model);
    }

    /// <summary>
    /// The composer's <c>POST</c> (the M3 write lane, the M2
    /// <see cref="Kumunita.Web.Controllers.ProfileController">Edit</see>
    /// POST precedent). Validates the shape (<see
    /// cref="PostComposeViewModel.IsValid"/> — the §2.3 "a guard is a
    /// shape, not a controller-assert" pin; the M3's § U7 "403 on
    /// denied" pin is for the *detail*, not the composer — the
    /// composer's validation is <c>Model.IsValid</c>, not a
    /// runtime-thrown shape), writes through
    /// <see cref="PostService.CreatePostAsync"/> (the
    /// <see cref="IDocumentStore.LightweightSession()"/> lane — the C3
    /// same-transaction shape: the controller opens the session, the
    /// service's <c>SaveChangesAsync</c> is the single write),
    /// redirects to the new post's <c>/posts/{id}</c> (the M2
    /// "redirect after write" precedent).
    /// <para>
    /// **ADR 0001-B / ADR 0006-E lane:** the audience editor's
    /// <see cref="Kumunita.Web.Models.AudienceEditorModel.BuildAudience()"/>
    /// deserializer is the single deserialization site (the M2 single-
    /// source pin); the
    /// <see cref="Kumunita.Core.Posts.PostDraft"/>'s
    /// <see cref="Kumunita.Core.Authorization.Audience"/> is the
    /// composer's <b>verbatim</b> choice (never a second
    /// <c>Audience</c> object, never an auto-augmented shape — the
    /// M3's seam test
    /// <see cref="Kumunita.Core.Posts.PostService"/>
    /// <c>AuthorAudienceWrittenVerbatim</c> pins the DB row's
    /// <c>Audience</c> as bit-identical to the draft's). The component
    /// picker (<c>ComponentId</c>) is a *feed organizer* selection
    /// (C-M3·2: the "which community?" — a <b>filter</b>, never a gate;
    /// a "disabled component" write is a <c>Model.IsValid</c> false
    /// shape at the Web layer, not a Core-thrown shape).
    /// </para>
    /// </summary>
    [HttpPost("/posts/new")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("write")]
    public async Task<IActionResult> New([FromForm] PostComposeViewModel model)
    {
        var actor = SubjectId(User);
        if (string.IsNullOrEmpty(actor))
        {
            ModelState.AddModelError(string.Empty, await this.FlashAsync("validation.signin_post", "You must sign in to post."));
            return View(model);
        }

        // Re-load the *reachable* component set with the same rule as the
        // <c>GET</c>'s picker (single source: <see cref="AccessibleComponentsAsync"/>)
        // — the <c>Model.IsValid</c> guard is a *shape* guard (the component,
        // the body, the audience editor's <c>IsValid</c>); the "is that
        // component enabled and reachable" check is the <b>Web-layer
        // precondition</b> that the <c>Post.Draft</c> write targets a real,
        // admissible component (the §2.3 row 2 shape).
        var components = await AccessibleComponentsAsync(User);
        model.Components = components.Select(c => (c.Id, c.Name)).ToList();
        model.Languages = await ComposerSeedOptions.SeedLanguagePickerAsync(localization); // ADR 0018 — re-seed on re-render

        // Re-seed the picker option lists so a failed-shape re-render
        // below still shows the "Who to grant to" options (the
        // unauthenticated guard above renders without them — an
        // acceptable edge: the picker then shows its empty-pool note).
        await ComposerSeedOptions.SeedGrantPickerOptionsAsync(this, userInfo, groupService, profileSettings);

        if (!model.IsValid)
        {
            if (string.IsNullOrWhiteSpace(model.ComponentId))
                ModelState.AddModelError(nameof(model.ComponentId), await this.FlashAsync("validation.choose_community", "Choose a community."));
            if (string.IsNullOrWhiteSpace(model.Body))
                ModelState.AddModelError(nameof(model.Body), await this.FlashAsync("validation.body_required", "Body is required."));
            if (model.Audience is null || !model.Audience.IsValid)
                ModelState.AddModelError("Audience.Mode", await this.FlashAsync("validation.audience_mode", "Audience mode is required (Any or All)."));
            return View(model);
        }

        if (components.All(c => c.Id != model.ComponentId))
        {
            // §2.3 row 2 — the "not in the reachable set" write path (disabled
            // component, or one the actor is not a member of / has no
            // moderator scope on). The shape is a form error, not a 404 (a 404
            // on POST is a non-standard shape; the M2 <see
            // cref="GroupsController"/> "a form is a shape" precedent applies).
            ModelState.AddModelError(nameof(model.ComponentId), await this.FlashAsync("validation.community_not_enabled", "That community is not enabled, or you do not have a posting right on it."));
            return View(model);
        }

        // §2.3 row 4 (the <c>Unauthenticated</c> row) is the
        // <see cref="AuthorizeAttribute"/>; §2.3 row 5 (the
        // <c>Authenticated, unverified</c> row) is the same shape
        // as the verified row (M3's §2.3 differs from M2's
        // <b>on purpose</b>: M3's candidate set is "this
        // component's posts," not "the viewer's candidate set" —
        // verification state never gates the feed; the audience
        // decision is the <c>CanSeeAsync</c> shape on the
        // <b>read</b> side, the <b>write</b> side is the
        // author's choice verbatim).
        var draft = new PostDraft(
            ComponentId: model.ComponentId,
            Title: string.IsNullOrWhiteSpace(model.Title) ? null : model.Title,
            Body: model.Body,
            Audience: model.Audience.BuildAudience(),
            LanguageCode: string.IsNullOrWhiteSpace(model.LanguageCode) ? null : model.LanguageCode, // ADR 0018 — null/empty ⇒ instance default materialized server-side.
            ImageIds: ContentImageIds.ExtractContentImageIds(model.Body), // RC R·3 — server-side parse of the body's /content-image/{id} links; the client never sends the ids (a form field would be spoofable).
            AttachmentIds: AttachmentIds.ExtractAttachmentIds(model.Body), // ATT U7 (C-ATT·4) — server-side parse of the body's /attachment/{id} links; the client never sends the ids (a form field would be spoofable).
            IsDraft: model.SaveAsDraft, // ADR 0037 — draft mode: saved but invisible to all but the author until published.
            TagSlugs: TagSlugParser.Parse(model.TagIds)); // TG (ADR 0044, U8b) — the tag input (client/lib/tag-suggest.ts posts a JSON array of label strings; the server parses + normalizes).

        // C3 same-transaction lane: the controller opens the
        // <c>IDocumentStore.LightweightSession()</c>, the
        // <see cref="PostService.CreatePostAsync"/> service's
        // <c>SaveChangesAsync</c> is the single write. One
        // <c>SaveChangesAsync</c>; the <c>Post</c> document and
        // the in-session <c>AccessAudit</c> row (the write's audit
        // row, the C3 "audit always on" shape) commit or roll back
        // atomically.
        await using var session = store.LightweightSession();

        // Posting-right gate (Core <see cref="PostService.CreatePostAsync"/>):
        // the actor's admissible role set — the same claim-set-as-principal
        // shape the <c>AnnouncementController</c>'s private <c>RoleSet</c>
        // helper hands Core; we share it via <see cref="KumunitaPrincipal
        // .RoleSet"/>. The Core call throws
        // <see cref="UnauthorizedAccessException"/> when the actor is not a
        // GlobalAdmin and has no <c>ComponentMembership</c> row on
        // <c>draft.ComponentId</c> — mapped to a form error here (matching the
        // composer's "a form is a shape" precedent; no 403 on a POST).
        var roles = KumunitaPrincipal.RoleSet(User);
        Post post;
        try
        {
            post = await posts.CreatePostAsync(draft, actor, roles, session);
        }
        catch (UnauthorizedAccessException)
        {
            ModelState.AddModelError(nameof(model.ComponentId), await this.FlashAsync("validation.not_member_yet", "You are not a member of this community yet. An admin can add you under /admin → Accounts."));
            return View(model);
        }
        catch (ArgumentException ex) when (ex.ParamName == "input")
        {
            // TG (ADR 0044, U8b) — a bad tag slug is an ArgumentException
            // from TagService.DeriveSlug (C-TG·4) — mapped to a form error
            // on the TagIds field (the M3 "a form is a shape" precedent).
            // The `when (ex.ParamName == "input")` guard scopes the catch to
            // the DeriveSlug throws (the `nameof(input)` is "input") and
            // lets any other `ArgumentException` (a real bug) propagate.
            ModelState.AddModelError(nameof(model.TagIds), await this.FlashAsync("validation.tag_invalid", "A tag name is invalid (use letters, digits, hyphens, underscores)."));
            return View(model);
        }

        var component = components.First(c => c.Id == model.ComponentId);
        TempData["info"] = await this.FlashAsync("posts.flash_added", "Post added to “{0}”.", component.Name);
        return Redirect($"/posts/{post.Id}");
    }

    // ── Edit (GET + POST /posts/{id}/edit) — author-only write lane ─────────

    /// <summary>
    /// <c>GET /posts/{id}/edit</c> — the author-only edit lane's shape. The form
    /// is seeded from the post's current Title/Body/Audience (the
    /// <see cref="Kumunita.Web.Models.AudienceEditorModel.FromAudience"/>
    /// round-trip seeds the audience editor from the post's
    /// <see cref="Kumunita.Core.Authorization.Audience"/> value — the inverse
    /// of the composer's <c>BuildAudience</c> deserialization site, so the
    /// "Who to grant to" picker pre-checks the current grants).
    /// <para>
    /// <b>Authz shape (author-only):</b> the acting user must be the post's
    /// author (<see cref="Post.AuthorId"/> == the signed-in subject). A
    /// non-author never reaches the form — the <c>Detail</c> GET's
    /// <c>CanSeeAsync</c> already ran on the read, but the edit lane's decision
    /// is a *different* one (write-by-authorship, not read-by-audience), so it
    /// is re-checked here as a Web-layer shape gate and then re-pinned
    /// server-side by <see cref="PostService.UpdatePostAsync"/> (defense-in-depth:
    /// the same "form is a shape, service is the gate" split the
    /// <see cref="AnnouncementController"/> edit lane uses). A missing id and a
    /// non-author are both a <c>Forbid()</c> 403 (the M3 U7 "403 on denied, not
    /// a blank page" pin; a 404 would leak which ids are real).
    /// </para>
    /// </summary>
    [HttpGet("/posts/{id}/edit")]
    public async Task<IActionResult> Edit(string id)
    {
        if (string.IsNullOrEmpty(id))
            return NotFound();

        var actor = SubjectId(User) ?? string.Empty;
        await using var session = store.QuerySession();
        var post = await session.LoadAsync<Post>(id);
        if (post is null)
            return Forbid();

        // G13 (ADR 0308 D1/D2 as proposed — owner confirmation at close): the
        // write pre-gate resolves the **editor** (the managed account while
        // acting in scope, the actor otherwise) through the one shared
        // EditorSubject resolution render already uses — not the raw actor —
        // and compares the post's author against that editor (GD1: the action
        // that created the item covers changing it). It stays a
        // side-effect-free shape gate: it does not make the decision (the
        // service's UpdatePostAsync is authoritative and owns the single
        // delegation.edit Allow row) and does not write an audit row.
        // Out-of-scope acting → the seam's refusal (CanActForAsync already
        // wrote the delegation.resolve Deny row) maps to this lane's 403.
        string editor;
        try
        {
            editor = await ResolveEditorForRenderAsync(actor, HelperScope.HelperActionId.Post, id);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        if (post.AuthorId != editor)
            return Forbid();

        var model = new PostComposeViewModel
        {
            ComponentId = post.ComponentId,
            Title = post.Title,
            Body = post.Body,
            Audience = AudienceEditorModel.FromAudience(post.Audience),
            // The picker is not editable on the edit lane (the post's feed
            // organizer is immutable after creation — UpdatePostAsync does not
            // touch ComponentId); seed it with the single current component so
            // the read-only display is well-formed.
            Components = await SeedEditableComponentListAsync(post.ComponentId),
            // ADR 0018 (amended 2026-09-13) — the authored-in language tag is
            // editable on this lane: seed the picker from the enabled catalog
            // and pre-select the post's stored tag (the ADR 0017 edit-lane
            // precedent — pre-select the stored value, not the instance default).
            Languages = await ComposerSeedOptions.SeedLanguagePickerAsync(localization),
            LanguageCode = post.LanguageCode,
            // ADR 0044 (TG lane) — the tag-suggest input's starting chips (slugs,
            // each removable). Rendered as data-tag-suggest-initial on #tags.
            ExistingTagSlugs = await SeedExistingTagSlugsAsync(post),
        };
        await ComposerSeedOptions.SeedGrantPickerOptionsAsync(this, userInfo, groupService, profileSettings);
        return View(model);
    }

    /// <summary>
    /// ADR 0044 (TG lane) — the edit form's pre-seeded tag **slugs** (the
    /// tag-suggest input's starting chips). Slugs are the charset-safe business
    /// key (C-TG·4) — seeding a *display name* (possibly translated, with
    /// accents / uppercase) would throw in the service's <c>DeriveSlug</c> on
    /// re-save, so the seed is the slug, not the display name. The slugs come
    /// from the <see cref="Tag"/> rows the post's <c>TagIds</c> resolve to
    /// (<c>TagIds</c> hold Ids, not slugs); a dangling Id whose <see cref="Tag"/>
    /// row is gone is dropped (the C-TG·1 broken-reference floor — renders as
    /// nothing, not an error). Opens its own short-lived query session so the
    /// same call seeds both the edit GET and the POST re-render paths (the
    /// re-render must re-seed, or a validation-error / bad-slug re-render would
    /// open the tag input with no chips — and under the U8b empty-set-detach
    /// semantics a follow-up submit would then silently drop the author's
    /// intended tags). A missing post is an empty list (fail-closed shape —
    /// the author-only gate is the real deny).
    /// </summary>
    private async Task<IReadOnlyList<string>> SeedExistingTagSlugsAsync(Post? post)
    {
        if (post is null || post.TagIds.Count == 0)
            return [];

        await using var session = store.QuerySession();
        var postTagIds = post.TagIds.ToHashSet(StringComparer.Ordinal);
        var tagDocs = await session.Query<Tag>()
            .Where(t => postTagIds.Contains(t.Id))
            .ToListAsync();
        return tagDocs
            .Select(t => t.Slug)
            .Where(s => !string.IsNullOrEmpty(s))
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// <c>POST /posts/{id}/edit</c> — the author-only edit write lane. On
    /// success, redirects to the post's <c>/posts/{id}</c> (the edit is visible
    /// to the viewer immediately). A denied author is a 403 (the
    /// <see cref="PostService.UpdatePostAsync"/>
    /// <c>UnauthorizedAccessException</c> maps to <c>Forbid()</c>; a missing id
    /// is a 404). The audience editor's
    /// <see cref="AudienceEditorModel.BuildAudience"/> deserializer is the
    /// single deserialization site (the M2 single-source pin, carried verbatim
    /// to the edit lane); the post's <see cref="Post.ComponentId"/> is
    /// **immutable** on this lane (the post's feed organizer is a creation-time
    /// choice — a re-targeting edit is out of scope for the author-edit).
    /// </summary>
    [HttpPost("/posts/{id}/edit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string id, [FromForm] PostComposeViewModel model)
    {
        if (string.IsNullOrEmpty(id))
            return NotFound();

        var actor = SubjectId(User);
        if (string.IsNullOrEmpty(actor))
        {
            ModelState.AddModelError(string.Empty, await this.FlashAsync("validation.signin_post_edit", "You must sign in to edit this post."));
            return Forbid();
        }

        // Load the post up front: the author-only gate + the post's real
        // ComponentId (the component is immutable on this lane — the posted
        // model.ComponentId is pinned to the post's own, so a tampered value
        // cannot re-target the post's feed organizer). A missing id or a
        // non-author is a 403 (the M3 U7 "403 on denied, not a blank page"
        // pin; a 404 would leak which ids are real). The service's
        // UpdatePostAsync re-pins the author-only gate at POST (defense-in-depth).
        await using var probe = store.QuerySession();
        var post = await probe.LoadAsync<Post>(id);
        if (post is null)
            return Forbid();

        // G13 (ADR 0308 D1/D2 as proposed — owner confirmation at close): the
        // write pre-gate compares against the **resolved editor** (the managed
        // account while acting in scope, the actor otherwise) via the one
        // shared EditorSubject resolution — not the raw actor (GD1). Side-
        // effect-free shape gate: the service's UpdatePostAsync is the
        // authoritative write gate and the single delegation.edit Allow-row
        // owner (GD2). Out-of-scope acting → the seam's refusal (the
        // delegation.resolve Deny row is the record) maps to this lane's 403.
        string editor;
        try
        {
            editor = await ResolveEditorForRenderAsync(actor, HelperScope.HelperActionId.Post, id);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        if (post.AuthorId != editor)
            return Forbid();

        model.ComponentId = post.ComponentId;
        model.Components = await SeedEditableComponentListAsync(post.ComponentId);
        model.Languages = await ComposerSeedOptions.SeedLanguagePickerAsync(localization); // ADR 0018 — re-seed on re-render
        await ComposerSeedOptions.SeedGrantPickerOptionsAsync(this, userInfo, groupService, profileSettings);
        // ADR 0044 (TG lane) — the re-render (a validation error, or a bad tag
        // slug below) must re-seed the tag input's chips from the post's
        // current tags: the bound model's ExistingTagSlugs is [BindNever] and
        // therefore [] on POST, so without this the tag input would reopen with
        // no chips — and under the U8b empty-set-detach semantics a follow-up
        // submit would silently drop the author's intended tags. Seeded before
        // both re-render returns (the !ModelState.IsValid path and the
        // ArgumentException bad-slug path), so both show a well-formed state.
        model.ExistingTagSlugs = await SeedExistingTagSlugsAsync(post);

        if (string.IsNullOrWhiteSpace(model.Body))
            ModelState.AddModelError(nameof(model.Body), await this.FlashAsync("validation.body_required", "Body is required."));
        if (model.Audience is null || !model.Audience.IsValid)
            ModelState.AddModelError("Audience.Mode", await this.FlashAsync("validation.audience_mode", "Audience mode is required (Any or All)."));

        if (!ModelState.IsValid)
            return View(model);

        // The false branch above guarantees model.Audience is non-null and
        // well-formed; bind it to a local so the deserialization call is
        // null-obviously-safe (the single deserialization site, the M2
        // single-source pin).
        var audienceEditor = model.Audience
            ?? new AudienceEditorModel { Mode = "Any", Grants = "[]" };
        var audience = audienceEditor.BuildAudience();

        await using var session = store.LightweightSession();
        try
        {
            await posts.UpdatePostAsync(
                id,
                actor,
                string.IsNullOrWhiteSpace(model.Title) ? null : model.Title,
                model.Body,
                audience,
                string.IsNullOrWhiteSpace(model.LanguageCode) ? null : model.LanguageCode, // ADR 0018 (amended) — the authored-in tag
                session,
                AttachmentIds.ExtractAttachmentIds(model.Body), // ATT U12 (C-ATT·4/8) — the post edit lane re-parses the re-submitted body (replace-style); the image edit lane stays byte-for-byte (C-ATT·9).
                // TG (ADR 0044, U8b register patch) — tri-state tag submit: the bound
                // TagIds field is string? — null means the field was **not posted**
                // (the client/lib/tag-suggest.ts hidden field only exists when the
                // tag module wired it, i.e. JS is on) ⇒ preserve the post's existing
                // tags (a JS-disabled author editing their body must not lose tags);
                // a **present** field (even an empty `[]` when the author removed
                // every chip) is authoritative ⇒ empty detaches all, non-empty
                // attaches (the U8b register patch's detach semantics in
                // PostService.UpdatePostAsync). TagSlugParser.Parse still normalizes
                // (trim / dedup / drop-blank) the present case.
                model.TagIds is null ? null : TagSlugParser.Parse(model.TagIds));
            TempData["info"] = await this.FlashAsync("posts.flash_updated", "Post updated.");
            return Redirect($"/posts/{id}");
        }
        catch (UnauthorizedAccessException)
        {
            // Not the author — the shape is a 403 (a re-render of the form would
            // leak the post's content to a non-author; a 404 would leak which ids
            // are real; the 403 tells the viewer nothing about either).
            return Forbid();
        }
        catch (ArgumentException ex) when (ex.ParamName == "input")
        {
            // TG (ADR 0044, U8b) — a bad tag slug (C-TG·4) → a form error on
            // the TagIds field (the M3 "a form is a shape" precedent).
            ModelState.AddModelError(nameof(model.TagIds), await this.FlashAsync("validation.tag_invalid", "A tag name is invalid (use letters, digits, hyphens, underscores)."));
            return View(model);
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    /// <summary>
    /// Seeds the edit form's <see cref="PostComposeViewModel.Components"/>
    /// picker list with the **single** component the post already belongs to
    /// (the post's <c>ComponentId</c> is immutable on the edit lane — the feed
    /// organizer is a creation-time choice, never a re-targetable edit). Reads
    /// the component's name so the read-only display is well-formed; returns an
    /// empty list when the component is missing/disabled (a fail-closed shape —
    /// the form still renders, the picker is just empty, and the service's
    /// author-only gate is the real deny).
    /// </summary>
    private async Task<IReadOnlyList<(string Id, string Name)>> SeedEditableComponentListAsync(string? componentId)
    {
        if (string.IsNullOrEmpty(componentId))
            return [];

        var components = await profileSettings.GetComponentsAsync(enabledOnly: true);
        var component = components.FirstOrDefault(c => c.Id == componentId);
        if (component is null)
            return [];

        return new List<(string Id, string Name)> { (component.Id, component.Name) };
    }

    // ── Reply (POST /posts/{id}/replies) — M3b U6 micro-fix ─────────────────

    /// <summary>
    /// A one-level reply write (M3b deferral item 5; M3 deferral list § U6).
    /// The M3 read path (GET <c>/posts/{id}</c>) already showed the reply form
    /// but left the route 404 — this action closes it. A **thin** Web lane
    /// (ADR 0006-D: routes + authz + shape): it **delegates** the write to the
    /// existing, frozen M3 U6 seam
    /// <see cref="PostService.CreateReplyAsync"/> — **no new Core seam, no new
    /// seam-test name** (the §2.5 test-14 shape/absence anchor).
    /// <para>
    /// <b>Authz shape:</b> the reply inherits the parent's single
    /// <c>Read</c> decision (C-M3·1; <see cref="PostService.CreateReplyAsync"/>
    /// re-checks no access). Before opening a write session we re-run the
    /// parent's <c>Read</c> decision via
    /// <see cref="PostService.GetPostAsync"/> — the same fail-closed shape as
    /// this file's <c>Detail</c> GET: the <see cref="PostDetailResult"/> is
    /// <c>Post = null</c> for **both** "does not exist" and "audience
    /// denied" (Core doesn't distinguish — the audit row does), and this
    /// action maps that to the <c>Forbid()</c> 403 shape (the M3 U7 "403 on
    /// denied, not a blank page" pin; a 404 is information-leaky about
    /// which ids are real). This keeps the reply against an
    /// <b>existing, visible</b> parent without reshaping the Core seam.
    /// </para>
    /// <para>
    /// <b>Session shape (C3 same-transaction lane):</b> the controller opens its
    /// own <see cref="IDocumentStore.LightweightSession()"/> and passes it to
    /// <see cref="PostService.CreateReplyAsync"/> (the M3 U6
    /// <c>IDocumentSession</c> overload). That service method performs the
    /// single <c>SaveChangesAsync</c>, so the <c>PostReply</c> document and any
    /// in-session audit row commit or roll back atomically — the
    /// <see cref="PostService.CreatePostAsync"/> <c>LightweightSession</c>
    /// precedent in this file.
    /// </para>
    /// </summary>
    [HttpPost("/posts/{id}/replies")]
    [EnableRateLimiting("write")]
    public async Task<IActionResult> Replies([FromRoute] string id, [FromForm] string? body, [FromForm] string? languageCode)
    {
        if (string.IsNullOrEmpty(id))
            return NotFound();

        var actor = SubjectId(User);
        if (string.IsNullOrEmpty(actor))
        {
            // [Authorize] is the primary gate (class level); this is the
            // fail-closed shape in case the principal carries no subject.
            return Forbid();
        }

        if (string.IsNullOrWhiteSpace(body))
        {
            // A reply is a body-only write (C-M3·1: no own audience, no title).
            // Fail-closed to the detail page — the form is re-presented there.
            TempData["error"] = await this.FlashAsync("posts.flash_reply_needs_text", "A reply needs some text.");
            return Redirect($"/posts/{id}");
        }

        // Authz via the parent's single Read decision (C-M3·1; the reply
        // inherits this, so the decision is the pre-write gate). GetPostAsync
        // returns Post = null for **both** "missing" and "denied" (Core
        // doesn't distinguish; the audit row does), so both map to the
        // Forbid() 403 shape — the M3 U7 "403 on denied, not a blank page"
        // pin and the Detail-GET precedent (a 404 leaks which ids are real).
        var parent = await posts.GetPostAsync(id, actor);
        if (parent.Post is null)
            return Forbid();

        // C3 same-transaction lane: the controller owns the session; the
        // service's SaveChangesAsync is the single write (the M3 U6 precedent
        // in this file — cf. New()'s CreatePostAsync).
        await using var session = store.LightweightSession();
        await posts.CreateReplyAsync(id, actor, body, session, string.IsNullOrWhiteSpace(languageCode) ? null : languageCode, AttachmentIds.ExtractAttachmentIds(body)); // ADR 0018 — the reply's own authored-in tag; null/empty ⇒ instance default. ATT U7 (C-ATT·4/8) — the reply's attachment ids, parsed server-side from the body (the deliberate asymmetry: the image reply lane does not persist ImageIds, C-ATT·9 — untouched).

        TempData["info"] = await this.FlashAsync("posts.flash_reply_added", "Reply added.");
        return Redirect($"/posts/{id}");
    }

    // ── Reply edit (POST /posts/{id}/replies/{replyId}/edit) — author-only ──

    /// <summary>
    /// A one-level reply <b>edit</b> (ADR 0016, author-only):
    /// <c>POST /posts/{id}/replies/{replyId}/edit</c>. A body-only re-write via
    /// <see cref="PostService.UpdateReplyAsync"/> — the service is the decision:
    /// only the reply's own author may edit it (no moderator or GlobalAdmin
    /// branch; a moderator's lever over a reply is the parent post's Hide/Remove,
    /// not re-writing text). Before writing, the parent's single <c>Read</c>
    /// decision is re-run via <see cref="PostService.GetPostAsync"/> (the same
    /// fail-closed shape as <see cref="Replies"/>: <c>Post = null</c> for both
    /// "does not exist" and "audience denied", mapped to the 403 shape) and the
    /// reply must be **under this post** (a replyId on a different post 403s —
    /// the component lane's non-leaky posture). A non-author is the
    /// <see cref="UnauthorizedAccessException"/> wall, mapped to the 403 shape.
    /// The edit stamps <c>PostReply.Modified</c> forward (null until first
    /// edited); <c>PostId</c> / <c>AuthorId</c> / <c>Created</c> are untouched.
    /// One <c>SaveChangesAsync</c> (C3 same-transaction lane).
    /// </summary>
    [HttpPost("/posts/{id}/replies/{replyId}/edit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditReply(
        [FromRoute] string id, [FromRoute] string replyId, [FromForm] string? body)
    {
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(replyId))
            return NotFound();

        var actor = SubjectId(User);
        if (string.IsNullOrEmpty(actor))
        {
            ModelState.AddModelError(string.Empty, await this.FlashAsync("validation.signin_reply_edit", "You must sign in to edit this reply."));
            return Forbid();
        }

        if (string.IsNullOrWhiteSpace(body))
        {
            // A reply is a body-only write (C-M3·1: no own audience, no title).
            // Fail-closed to the detail page — the form is re-presented there.
            TempData["error"] = await this.FlashAsync("posts.flash_reply_needs_text", "A reply needs some text.");
            return Redirect($"/posts/{id}");
        }

        // The parent's single Read decision (C-M3·1; the reply inherits it) is
        // the pre-write gate: GetPostAsync returns Post = null for **both**
        // "missing" and "denied" (Core doesn't distinguish — the audit row does),
        // so both map to the Forbid() 403 shape — the component lane's non-leaky
        // posture (the Replies / Detail-GET precedent; a 404 leaks which ids are
        // real).
        var parent = await posts.GetPostAsync(id, actor);
        if (parent.Post is null)
            return Forbid();

        // The reply must be **under this post** (a replyId on a different post is
        // not reachable through this lane — the 403 shape, non-leaky).
        if (parent.Replies.All(r => r.Id != replyId))
            return Forbid();

        // C3 same-transaction lane: the controller owns the session; the
        // service's SaveChangesAsync is the single write (the Replies() precedent).
        await using var session = store.LightweightSession();
        try
        {
            await posts.UpdateReplyAsync(replyId, actor, body, session, AttachmentIds.ExtractAttachmentIds(body)); // ATT U7 (C-ATT·4/8) — the reply's re-parsed attachment ids (replace-style, the U4 lane's existing idiom); the image reply lane stays byte-for-byte (C-ATT·9).
        }
        catch (UnauthorizedAccessException)
        {
            // Not the author — the 403 shape (the component lane's non-leaky
            // posture; a re-render would leak the reply's content to a non-author).
            return Forbid();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }

        TempData["info"] = await this.FlashAsync("posts.flash_reply_updated", "Reply updated.");
        return Redirect($"/posts/{id}");
    }

    // ── Author soft-delete (ADR 0024, component lane — 403 shape) ──────────

    /// <summary>
    /// Author <b>soft-deletes</b> a community post (ADR 0024):
    /// <c>POST /posts/{id}/delete</c>. A thin Web lane (ADR 0006-D) delegating
    /// the write + author-stand decision to
    /// <see cref="PostService.DeletePostAsync"/> — the record is kept
    /// (<see cref="Post.DeletedAt"/> stamped), never hard-deleted. The
    /// component lane's non-leaky posture: a non-author is a 403 (<see
    /// cref="Forbid"/>) and a missing post a 404 (<see cref="NotFound"/>) —
    /// the <see cref="EditReply"/> precedent. The parent's single <c>Read</c>
    /// decision (C-M3·1) is re-run as the pre-write gate (a <c>Post = null</c>
    /// shape is a 403).
    /// </summary>
    [HttpPost("/posts/{id}/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePost([FromRoute] string id)
    {
        if (string.IsNullOrEmpty(id))
            return NotFound();

        var actor = SubjectId(User);
        if (string.IsNullOrEmpty(actor))
        {
            ModelState.AddModelError(string.Empty, await this.FlashAsync("validation.signin_post_delete", "You must sign in to delete this post."));
            return Forbid();
        }

        // The parent's single Read decision (C-M3·1) is the pre-write gate —
        // GetPostAsync returns Post = null for **both** "missing" and "denied"
        // (the EditReply precedent), so both map to the 403 shape (non-leaky).
        var parent = await posts.GetPostAsync(id, actor);
        if (parent.Post is null)
            return Forbid();

        await using var session = store.LightweightSession();
        try
        {
            await posts.DeletePostAsync(id, actor, session);
        }
        catch (UnauthorizedAccessException)
        {
            // Non-author — the 403 shape (a re-render would leak the post's
            // content to a non-author).
            return Forbid();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }

        TempData["info"] = await this.FlashAsync("posts.flash_deleted", "Post deleted.");
        return Redirect($"/posts/{id}");
    }

    // ── Publish (POST /posts/{id}/publish) — author-only (ADR 0037) ────────

    /// <summary>
    /// Publish a draft post (ADR 0037): <c>POST /posts/{id}/publish</c>.
    /// <b>Author-only</b> — the sole lever that clears
    /// <see cref="Post.IsDraft"/> is the author's own choice (a non-author,
    /// even a GlobalAdmin, is denied: a draft is invisible to them, so they
    /// have no affordance to reach this; the service re-pins the author gate
    /// server-side). The pre-write gate is the same
    /// <see cref="PostService.GetPostAsync"/> the delete lane uses: a
    /// <c>Post = null</c> (missing <em>or</em> a draft the actor is not the
    /// author of) maps to the 403 shape (non-leaky), and the
    /// <see cref="PostService.PublishPostAsync"/> author gate is the real
    /// decision at POST. A missing id is a 404; on success, redirect back to
    /// the detail page (now live).
    /// </summary>
    [HttpPost("/posts/{id}/publish")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Publish([FromRoute] string id)
    {
        if (string.IsNullOrEmpty(id))
            return NotFound();

        var actor = SubjectId(User);
        if (string.IsNullOrEmpty(actor))
        {
            ModelState.AddModelError(string.Empty, await this.FlashAsync("validation.signin_post_publish", "You must sign in to publish this post."));
            return Forbid();
        }

        // Pre-write gate (the DeletePost precedent): GetPostAsync returns
        // Post = null for **both** "missing" and "draft the actor is not the
        // author of" (the ADR 0037 author-only draft gate) → 403 (non-leaky).
        var parent = await posts.GetPostAsync(id, actor);
        if (parent.Post is null)
            return Forbid();

        await using var session = store.LightweightSession();
        try
        {
            await posts.PublishPostAsync(id, actor, session);
        }
        catch (UnauthorizedAccessException)
        {
            // Non-author — the 403 shape (a re-render would leak the post's
            // content to a non-author; a draft is author-only by construction).
            return Forbid();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }

        TempData["info"] = await this.FlashAsync("posts.flash_published", "Post published.");
        return Redirect($"/posts/{id}");
    }

    /// <summary>
    /// Author <b>soft-deletes</b> a community-post reply (ADR 0024):
    /// <c>POST /posts/{id}/replies/{replyId}/delete</c>. The record is kept
    /// (<see cref="PostReply.DeletedAt"/> stamped) — the detail view renders a
    /// placeholder in its place and the reply still counts toward the parent's
    /// count. Same component-lane 403 shape as <see cref="EditReply"/>: the
    /// parent's single <c>Read</c> decision is the pre-write gate, the reply
    /// must be under this post, a non-author is a 403 and a missing reply a
    /// 404.
    /// </summary>
    [HttpPost("/posts/{id}/replies/{replyId}/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteReply([FromRoute] string id, [FromRoute] string replyId)
    {
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(replyId))
            return NotFound();

        var actor = SubjectId(User);
        if (string.IsNullOrEmpty(actor))
        {
            ModelState.AddModelError(string.Empty, await this.FlashAsync("validation.signin_reply_delete", "You must sign in to delete this reply."));
            return Forbid();
        }

        // The parent's single Read decision (C-M3·1) is the pre-write gate
        // (the EditReply precedent: Post = null → 403, non-leaky).
        var parent = await posts.GetPostAsync(id, actor);
        if (parent.Post is null)
            return Forbid();

        // The reply must be **under this post** (a replyId on a different post
        // is not reachable through this lane — the 403 shape, non-leaky).
        if (parent.Replies.All(r => r.Id != replyId))
            return Forbid();

        await using var session = store.LightweightSession();
        try
        {
            await posts.DeleteReplyAsync(replyId, actor, session);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }

        TempData["info"] = await this.FlashAsync("posts.flash_reply_deleted", "Reply deleted.");
        return Redirect($"/posts/{id}");
    }

    // ── Translations (ADR 0022) — user-added post / reply translations ────

    /// <summary>
    /// Adds a **user-added translation** of the post into
    /// <paramref name="languageCode"/> (ADR 0022):
    /// <c>POST /posts/{id}/translations</c>. A thin Web lane (ADR 0006-D:
    /// routes + shape) that delegates the write + standing decision to
    /// <see cref="PostService.PostTranslationLane"/> (the standing
    /// — author / community moderator / GlobalAdmin — is re-pinned
    /// server-side; the detail page's <see cref="PostDetailViewModel
    /// .CanTranslate"/> is only the display affordance).
    /// <para>
    /// <b>Precondition (C-M3·1):</b> the viewer must be able to see the post
    /// (re-run the parent's single <c>Read</c> decision via
    /// <see cref="PostService.GetPostAsync"/> — the exact <c>Replies</c> /
    /// <c>EditReply</c> precedent; a <c>Post = null</c> shape is a 403). A
    /// denied standing actor is a 403 (<see cref="UnauthorizedAccessException"/>
    /// → <c>Forbid()</c>; a re-render would leak content to a non-qualifying
    /// actor); a missing post is a 404.
    /// </para>
    /// <para>
    /// <b>Session shape (C3):</b> the controller owns the
    /// <see cref="IDocumentStore.LightweightSession()"/>; the service's
    /// <c>SaveChangesAsync</c> is the single write — the
    /// <see cref="PostTranslation"/> row and its <c>AccessAudit</c> row commit
    /// atomically.
    /// </para>
    /// </summary>
    [HttpPost("/posts/{id}/translations")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddTranslation(
        [FromRoute] string id,
        [FromForm] string? languageCode,
        [FromForm] string? title,
        [FromForm] string? body)
    {
        if (string.IsNullOrEmpty(id))
            return NotFound();

        var actor = SubjectId(User);
        if (string.IsNullOrEmpty(actor))
            return Forbid();

        if (string.IsNullOrWhiteSpace(languageCode))
        {
            TempData["error"] = await this.FlashAsync("flash.translation_choose_language", "Choose a language for the translation.");
            return Redirect($"/posts/{id}");
        }
        if (string.IsNullOrWhiteSpace(body))
        {
            TempData["error"] = await this.FlashAsync("flash.translation_needs_text", "A translation needs some text.");
            return Redirect($"/posts/{id}");
        }

        // C-M3·1 precondition: the viewer must be able to see the post.
        var existing = await posts.GetPostAsync(id, actor);
        if (existing.Post is null)
            return Forbid();

        var actorRoles = KumunitaPrincipal.RoleSet(User);
        await using var session = store.LightweightSession();
        try
        {
            await posts.PostTranslationLane.AddAsync(
                session,
                id,
                languageCode,
                string.IsNullOrWhiteSpace(title) ? null : title,
                body,
                actor,
                actorRoles);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }

        var name = await SeedLanguageName(languageCode);
        TempData["info"] = await this.FlashAsync("flash.translation_added", "Translation added ({0}).", name);
        return Redirect($"/posts/{id}");
    }

    /// <summary>
    /// Adds a **user-added translation** of a reply into
    /// <paramref name="languageCode"/> (ADR 0022):
    /// <c>POST /posts/{id}/replies/{replyId}/translations</c>. A thin Web lane
    /// (ADR 0006-D) delegating to <see cref="PostService
    /// .AddReplyTranslationAsync"/> (standing re-pinned server-side). Body-only
    /// (a reply has no title — C-M3·1). Precondition + session shape mirror
    /// <see cref="AddTranslation"/>; a denied standing actor is a 403, a missing
    /// post/reply a 404 / 403 (the component lane's non-leaky posture).
    /// </summary>
    [HttpPost("/posts/{id}/replies/{replyId}/translations")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddReplyTranslation(
        [FromRoute] string id, [FromRoute] string replyId, [FromForm] string? languageCode, [FromForm] string? body)
    {
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(replyId))
            return NotFound();

        var actor = SubjectId(User);
        if (string.IsNullOrEmpty(actor))
            return Forbid();

        if (string.IsNullOrWhiteSpace(languageCode))
        {
            TempData["error"] = await this.FlashAsync("flash.translation_choose_language", "Choose a language for the translation.");
            return Redirect($"/posts/{id}");
        }
        if (string.IsNullOrWhiteSpace(body))
        {
            TempData["error"] = await this.FlashAsync("flash.translation_needs_text", "A translation needs some text.");
            return Redirect($"/posts/{id}");
        }

        // C-M3·1 precondition + the reply must be under this post (the EditReply
        // precedent — a replyId on a different post is not reachable here).
        var parent = await posts.GetPostAsync(id, actor);
        if (parent.Post is null)
            return Forbid();
        if (parent.Replies.All(r => r.Id != replyId))
            return Forbid();

        var actorRoles = KumunitaPrincipal.RoleSet(User);
        await using var session = store.LightweightSession();
        try
        {
            await posts.ReplyTranslationLane.AddAsync(session, replyId, languageCode, null, body, actor, actorRoles);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }

        var name = await SeedLanguageName(languageCode);
        TempData["info"] = await this.FlashAsync("flash.translation_added", "Translation added ({0}).", name);
        return Redirect($"/posts/{id}");
    }

    // ── ADR 0048 — edit + delete lanes for post / reply translations ─────
    // ADR 0022 was add-only; ADR 0048 lifts the "add-only" pin on the same
    // standing matrix (author / community moderator / GlobalAdmin), keyed
    // by the (parentId, languageCode) pair the unique index enforces.

    /// <summary>
    /// **Updates** the existing user-added translation of the post in
    /// <paramref name="languageCode"/> (ADR 0048):
    /// <c>POST /posts/{id}/translations/update</c>. Thin Web lane; delegates
    /// to <see cref="PostService.PostTranslationLane"/>. Precondition +
    /// failure shapes mirror <see cref="AddTranslation"/> (denied standing →
    /// 403 <c>Forbid</c>; missing post/row → 404 <c>NotFound</c>).
    /// </summary>
    [HttpPost("/posts/{id}/translations/update")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateTranslation(
        [FromRoute] string id,
        [FromForm] string? languageCode,
        [FromForm] string? title,
        [FromForm] string? body)
    {
        if (string.IsNullOrEmpty(id))
            return NotFound();

        var actor = SubjectId(User);
        if (string.IsNullOrEmpty(actor))
            return Forbid();

        if (string.IsNullOrWhiteSpace(languageCode))
        {
            TempData["error"] = await this.FlashAsync("flash.translation_choose_language", "Choose a language for the translation.");
            return Redirect($"/posts/{id}");
        }
        if (string.IsNullOrWhiteSpace(body))
        {
            TempData["error"] = await this.FlashAsync("flash.translation_needs_text", "A translation needs some text.");
            return Redirect($"/posts/{id}");
        }

        var existing = await posts.GetPostAsync(id, actor);
        if (existing.Post is null)
            return Forbid();

        var actorRoles = KumunitaPrincipal.RoleSet(User);
        await using var session = store.LightweightSession();
        try
        {
            await posts.PostTranslationLane.UpdateAsync(
                session,
                id,
                languageCode,
                string.IsNullOrWhiteSpace(title) ? null : title,
                body,
                actor,
                actorRoles);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }

        var name = await SeedLanguageName(languageCode);
        TempData["info"] = await this.FlashAsync("flash.translation_updated", "Translation updated ({0}).", name);
        return Redirect($"/posts/{id}");
    }

    /// <summary>
    /// **Removes** the existing user-added translation of the post in
    /// <paramref name="languageCode"/> (ADR 0048):
    /// <c>POST /posts/{id}/translations/remove</c>. Thin Web lane; delegates
    /// to <see cref="PostService.PostTranslationLane"/>. Failure
    /// shapes mirror <see cref="AddTranslation"/> (denied standing → 403
    /// <c>Forbid</c>; missing post/row → 404 <c>NotFound</c>).
    /// </summary>
    [HttpPost("/posts/{id}/translations/remove")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveTranslation(
        [FromRoute] string id,
        [FromForm] string? languageCode)
    {
        if (string.IsNullOrEmpty(id))
            return NotFound();

        var actor = SubjectId(User);
        if (string.IsNullOrEmpty(actor))
            return Forbid();

        if (string.IsNullOrWhiteSpace(languageCode))
        {
            TempData["error"] = await this.FlashAsync("flash.translation_choose_language", "Choose a language for the translation.");
            return Redirect($"/posts/{id}");
        }

        var existing = await posts.GetPostAsync(id, actor);
        if (existing.Post is null)
            return Forbid();

        var actorRoles = KumunitaPrincipal.RoleSet(User);
        await using var session = store.LightweightSession();
        try
        {
            await posts.PostTranslationLane.RemoveAsync(session, id, languageCode, actor, actorRoles);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }

        var name = await SeedLanguageName(languageCode);
        TempData["info"] = await this.FlashAsync("flash.translation_removed", "Translation removed ({0}).", name);
        return Redirect($"/posts/{id}");
    }

    /// <summary>
    /// **Updates** the existing user-added translation of a reply in
    /// <paramref name="languageCode"/> (ADR 0048):
    /// <c>POST /posts/{id}/replies/{replyId}/translations/update</c>. Thin Web
    /// lane; delegates to <see cref="PostService.ReplyTranslationLane"/>.
    /// Failure shapes mirror <see cref="AddReplyTranslation"/>.
    /// </summary>
    [HttpPost("/posts/{id}/replies/{replyId}/translations/update")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateReplyTranslation(
        [FromRoute] string id, [FromRoute] string replyId,
        [FromForm] string? languageCode, [FromForm] string? body)
    {
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(replyId))
            return NotFound();

        var actor = SubjectId(User);
        if (string.IsNullOrEmpty(actor))
            return Forbid();

        if (string.IsNullOrWhiteSpace(languageCode))
        {
            TempData["error"] = await this.FlashAsync("flash.translation_choose_language", "Choose a language for the translation.");
            return Redirect($"/posts/{id}");
        }
        if (string.IsNullOrWhiteSpace(body))
        {
            TempData["error"] = await this.FlashAsync("flash.translation_needs_text", "A translation needs some text.");
            return Redirect($"/posts/{id}");
        }

        var parent = await posts.GetPostAsync(id, actor);
        if (parent.Post is null)
            return Forbid();
        if (parent.Replies.All(r => r.Id != replyId))
            return Forbid();

        var actorRoles = KumunitaPrincipal.RoleSet(User);
        await using var session = store.LightweightSession();
        try
        {
            await posts.ReplyTranslationLane.UpdateAsync(session, replyId, languageCode, null, body, actor, actorRoles);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }

        var name = await SeedLanguageName(languageCode);
        TempData["info"] = await this.FlashAsync("flash.translation_updated", "Translation updated ({0}).", name);
        return Redirect($"/posts/{id}");
    }

    /// <summary>
    /// **Removes** the existing user-added translation of a reply in
    /// <paramref name="languageCode"/> (ADR 0048):
    /// <c>POST /posts/{id}/replies/{replyId}/translations/remove</c>. Thin Web
    /// lane; delegates to <see cref="PostService.ReplyTranslationLane"/>.
    /// Failure shapes mirror <see cref="AddReplyTranslation"/>.
    /// </summary>
    [HttpPost("/posts/{id}/replies/{replyId}/translations/remove")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveReplyTranslation(
        [FromRoute] string id, [FromRoute] string replyId, [FromForm] string? languageCode)
    {
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(replyId))
            return NotFound();

        var actor = SubjectId(User);
        if (string.IsNullOrEmpty(actor))
            return Forbid();

        if (string.IsNullOrWhiteSpace(languageCode))
        {
            TempData["error"] = await this.FlashAsync("flash.translation_choose_language", "Choose a language for the translation.");
            return Redirect($"/posts/{id}");
        }

        var parent = await posts.GetPostAsync(id, actor);
        if (parent.Post is null)
            return Forbid();
        if (parent.Replies.All(r => r.Id != replyId))
            return Forbid();

        var actorRoles = KumunitaPrincipal.RoleSet(User);
        await using var session = store.LightweightSession();
        try
        {
            await posts.ReplyTranslationLane.RemoveAsync(session, replyId, languageCode, actor, actorRoles);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }

        var name = await SeedLanguageName(languageCode);
        TempData["info"] = await this.FlashAsync("flash.translation_removed", "Translation removed ({0}).", name);
        return Redirect($"/posts/{id}");
    }

    /// <summary>
    /// Resolves a BCP-47 code to its catalog <c>NativeName</c> for a
    /// <c>TempData</c> confirmation message (a display convenience — a
    /// <see cref="Kumunita.Core.Localization.ILocalizationService
    /// .ListLanguagesAsync"/> read, not a decision). Falls back to the raw
    /// code when the language is not in the catalog (a never-blank shape).
    /// </summary>
    private async Task<string> SeedLanguageName(string code)
    {
        var catalog = await localization.ListLanguagesAsync();
        return catalog.FirstOrDefault(l => l.Id == code)?.NativeName ?? code;
    }

    // ── Report (POST /posts/{id}/report) — M3b U8 resident-facing intake ────

    /// <summary>
    /// A resident-facing **report intake** action (M3b U8; C-M3b·1, F1). The
    /// M3b deferral item 1 surface: any resident who can *currently see* the
    /// post may file a report against it. This is a Web-layer **thin** lane
    /// (ADR 0006-D: routes + shape) that delegates the write to U4's frozen
    /// <see cref="ModerationService.FileReportAsync"/> — the Core lane makes
    /// **no** <c>IAuthorizationService</c> call (it is an *intake* action, not
    /// an access decision; the C-M3b·1 pin holds verbatim), so this action's
    /// only gate is the pre-write **read decision** on the post itself.
    /// <para>
    /// <b>Authz shape</b> (C-M3b·1): the precondition "the resident can see
    /// the post" is enforced here at the Web layer — re-run the post's single
    /// <c>Read</c> decision via <see cref="PostService.GetPostAsync"/>
    /// (the exact <c>Replies</c> precedent above). A <see
    /// cref="PostDetailResult"/> with <c>Post = null</c> covers **both**
    /// "does not exist" and "audience denied" (Core doesn't distinguish — the
    /// audit row does), and this action maps that to the <c>Forbid()</c> 403
    /// shape (the M3 U7 "403 on denied, not a blank page" pin; a 404 is
    /// information-leaky about which ids are real). After this gate the post is
    /// confirmed *existing and visible*, so the lane cannot
    /// <see cref="KeyNotFoundException"/> on a missing post.
    /// </para>
    /// <para>
    /// <b>Session shape (C3 / ADR 0006-C):</b> the controller opens its own
    /// <see cref="IDocumentStore.LightweightSession"/> and passes it to
    /// <see cref="ModerationService.FileReportAsync"/>; that service performs
    /// the single <c>SaveChangesAsync</c>, so the <c>Report</c> row and the
    /// filing <c>AccessAudit</c> row (the pinned filing tag
    /// <c>AccessVia.Admin</c>) commit or roll back atomically — no partial
    /// write, one <c>SaveChangesAsync</c> (the <c>New()</c> / <c>Replies</c>
    /// session precedent in this file).
    /// </para>
    /// </summary>
    [HttpPost("/posts/{id}/report")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("report")]
    public async Task<IActionResult> Report([FromRoute] string id, [FromForm] string? reason)
    {
        if (string.IsNullOrEmpty(id))
            return NotFound();

        var actor = SubjectId(User);
        if (string.IsNullOrEmpty(actor))
        {
            // [Authorize] is the primary gate (class level); this is the
            // fail-closed shape in case the principal carries no subject.
            return Forbid();
        }

        // C-M3b·1 precondition: the resident must be able to *see* the post.
        // GetPostAsync returns Post = null for **both** "missing" and "denied"
        // (Core doesn't distinguish; the audit row does), so both map to the
        // Forbid() 403 shape — the same fail-closed gate the Replies lane uses.
        var existing = await posts.GetPostAsync(id, actor);
        if (existing.Post is null)
            return Forbid();

        // C3 same-transaction lane: the controller owns the session; the
        // service's SaveChangesAsync is the single write (the New()/Replies()
        // precedent). The "reason" is optional — FileReportAsync accepts null.
        await using var session = store.LightweightSession();
        await moderation.FileReportAsync(id, actor, reason, session);

        TempData["info"] = await this.FlashAsync("flash.report_submitted", "Report submitted. A moderator may review it.");
        return Redirect($"/posts/{id}");
    }

    // ── Reply report (POST /posts/{id}/replies/{replyId}/report) ──────────
    // ADR 0023 — the reply-report-target lane. The Web-layer gate is
    // identical to the post-report lane: C-M3·1 "reply-inherits" says a
    // reply has no own audience / no own audit row — its visibility is the
    // parent post's single Read decision. So "can see the post" is exactly
    // the precondition to be able to see (and therefore report) its reply.

    /// <summary>
    /// A resident-facing **reply-report intake** action (ADR 0023). The
    /// Web-layer shape mirrors <see cref="Report"/> exactly — the only
    /// difference is the write target: it delegates to
    /// <see cref="ModerationService.FileReplyReportAsync"/> (the Core lane
    /// loads the reply + its parent post, sets
    /// <see cref="Kumunita.Core.Posts.Report.ReplyId"/> on the
    /// <see cref="Kumunita.Core.Posts.Report"/> row, and writes the filing
    /// audit row with the pinned <c>AccessVia.Admin</c> tag).
    /// <para>
    /// <b>Authz shape (C-M3·1 reply-inherits):</b> the precondition "the
    /// resident can see the post" is the same
    /// <see cref="PostService.GetPostAsync"/> single-Read-decision gate
    /// <see cref="Report"/> uses — a reply has no own audience, so seeing
    /// the post is what makes its reply reportable. A
    /// <see cref="PostDetailResult"/> with <c>Post = null</c> covers both
    /// "does not exist" and "audience denied" and maps to the
    /// <c>Forbid()</c> 403 shape (the same fail-closed pin).
    /// </para>
    /// <para>
    /// <b>Session shape (C3 / ADR 0006-C):</b> the controller opens its own
    /// <see cref="IDocumentStore.LightweightSession"/> and passes it to
    /// <see cref="ModerationService.FileReplyReportAsync"/>; that service
    /// performs the single <c>SaveChangesAsync</c>, so the
    /// <c>Report</c> row and the filing <c>AccessAudit</c> row commit or
    /// roll back atomically — no partial write, one <c>SaveChangesAsync</c>.
    /// </para>
    /// </summary>
    [HttpPost("/posts/{id}/replies/{replyId}/report")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReportReply(
        [FromRoute] string id,
        [FromRoute] string replyId,
        [FromForm] string? reason)
    {
        if (string.IsNullOrEmpty(id))
            return NotFound();
        if (string.IsNullOrEmpty(replyId))
            return NotFound();

        var actor = SubjectId(User);
        if (string.IsNullOrEmpty(actor))
            return Forbid();

        // C-M3·1 reply-inherits: the resident must be able to *see* the
        // parent post. GetPostAsync returns Post = null for **both**
        // "missing" and "denied" (Core doesn't distinguish; the audit row
        // does), so both map to the Forbid() 403 shape — the same
        // fail-closed gate the Report lane uses.
        var existing = await posts.GetPostAsync(id, actor);
        if (existing.Post is null)
            return Forbid();

        // The reply's PostId must match the route's post id — a reply
        // belonging to a different post is not reportable under this
        // route (defensive; the Core lane would load it by replyId alone
        // and could file a report whose PostId disagrees with the route).
        await using var session = store.LightweightSession();
        var reply = await session.LoadAsync<Kumunita.Core.Posts.PostReply>(replyId).ConfigureAwait(false);
        if (reply is null || reply.PostId != id)
            return NotFound();

        await moderation.FileReplyReportAsync(replyId, actor, reason, session);

        TempData["info"] = await this.FlashAsync("flash.report_submitted", "Report submitted. A moderator may review it.");
        return Redirect($"/posts/{id}");
    }

    }
