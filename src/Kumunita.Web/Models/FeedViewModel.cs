using Kumunita.Core.Posts;

namespace Kumunita.Web.Models;

/// <summary>
/// The community feed surface (M3, plan U7) — the <b>list</b> for
/// <c>/community/{componentId}</c>. A *projection* of
/// <c>PostService.ListFeedAsync</c>'s <see cref="FeedResult"/> — never a
/// re-derivation of access: the audience decision is already done at the Core
/// layer (the single <c>CanSeeAsync</c> over the component's candidate set,
/// one aggregate <see cref="Kumunita.Core.Authorization.AccessAudit"/> row;
/// invariant C-M3·3). <see cref="Items"/> carries only the allowed posts; a
/// hidden post's <c>Body</c>/<c>AuthorId</c> never reach this model (F1/F2 —
/// the M3 analog of M2's "never hidden-row fields" privacy pin).
/// <para>
/// <b>Component is a feed organizer, never a gate</b> (C-M3·2): the
/// <see cref="ComponentName"/> is the *label* the feed lands under (a display
/// lookup, not an access decision); the component's absence / disabled state
/// is enforced by the controller as a 404 precondition (the §2.3
/// candidate-filter table), not as a post-level gate.
/// <para>
/// <b>Author display name</b> (per <see cref="PostListItem.AuthorDisplayName"/>)
/// is a <b>read-only</b> <see cref="Kumunita.Core.UserInfo.IUserInfoService.GetProfileAsync"/>
/// lookup (the M2 <see cref="Kumunita.Web.Controllers.GroupsController"/> N+1
/// display-name precedent — "a read, not a decision"). The audience *decision*
/// was already made by <c>ListFeedAsync</c>; this lookup never produces an
/// <c>AccessAudit</c> row for the author (C-M3·2: the candidate filter is not an
/// audit subject either).
/// </para>
/// </summary>
public sealed class FeedViewModel
{
    public string ComponentId { get; set; } = string.Empty;
    public string ComponentName { get; set; } = string.Empty;
    public IReadOnlyList<PostListItem> Items { get; set; } = [];
    public int Total { get; set; }

    /// <summary>
    /// Whether the current viewer holds a posting right on the community
    /// this feed belongs to (or, for the all-sections feed, on *any*
    /// enabled community) — the same rule the POST gate in
    /// <see cref="Kumunita.Core.Posts.PostService.CreatePostAsync"/> enforces
    /// (GlobalAdmin bypass; a <see cref="Kumunita.Core.Identity.Roles.ModeratorComponent(string)"/>
    /// claim for this component; or a <c>ComponentMembership</c> row). The
    /// view hides the "Write a post" button when this is false rather than
    /// sending the user to a composer they'd only bounce back from.
    /// </summary>
    public bool CanPost { get; set; }

    /// <summary>
    /// The community is <see cref="Kumunita.Core.UserInfo.Component.Mandatory"/>
    /// (ADR 0012): everyone in the neighborhood is a member, no one may be
    /// removed from or leave it. Single-community feeds only (the
    /// all-sections feed leaves it false); the view renders the badge.
    /// </summary>
    public bool IsMandatory { get; set; }

    /// <summary>
    /// The viewer holds the community's management standing (ADR 0012):
    /// GlobalAdmin ∪ the community's
    /// <see cref="Kumunita.Core.Identity.Roles.ModeratorComponent(string)"/>
    /// scope claim — the same fail-closed rule the
    /// <see cref="Kumunita.Web.Controllers.CommunityController"/> route gates
    /// enforce. Single-community feeds only; the view renders the "Manage"
    /// link to <c>/community/manage/{Id}</c>.
    /// </summary>
    public bool CanManageCommunity { get; set; }

    /// <summary>
    /// The viewer holds the community's translation standing (ADR 0026):
    /// GlobalAdmin ∪ Translator — the same rule the
    /// <see cref="Kumunita.Web.Controllers.CommunityController.Translations"/>
    /// page gate accepts (the page admits manage-standing viewers to *view*
    /// the rows as well, but the feed only advertises the page to its actors).
    /// Single-community feeds only; the view renders the "Translations" link
    /// to <c>/community/translations/{Id}</c> next to the "Manage members"
    /// link (ADR 0053 — the surface's own page, split off from the manage
    /// page).
    /// </summary>
    public bool CanTranslateCommunity { get; set; }

    /// <summary>
    /// The viewer is a member of the community (posting right, this component)
    /// but does **not** hold its management standing, and the community is
    /// optional (not <see cref="IsMandatory"/>): the self-leave lane (ADR
    /// 0008 shape, the
    /// <see cref="Kumunita.Web.Controllers.CommunityController.Leave"/> route)
    /// is offered to exactly this viewer. Single-community feeds only.
    /// </summary>
    public bool CanLeaveCommunity { get; set; }

    /// <summary>
    /// The communities the current viewer has access to, as a navigable list
    /// of links to their individual feeds (<c>/community/{Id}</c>). The same
    /// reachable set that drives <see cref="CanPost"/> (membership ∪
    /// <see cref="Kumunita.Core.Identity.Roles.ModeratorComponent(string)"/>
    /// scope ∪ GlobalAdmin) — the directory never lists a community the
    /// viewer cannot reach. Listing it here is a *display* convenience so a
    /// viewer on either the single-community or the all-sections feed can hop
    /// between communities. On the single-community feed the entry for the
    /// current community (when reachable) is present in the list (rendered
    /// highlighted in the view); on the all-sections feed it is the full
    /// reachable directory.
    /// </summary>
    public IReadOnlyList<CommunityLink> Communities { get; set; } = [];

    /// <summary>
    /// M7 (ADR 0090 D5) — the one-page no-render pin (F2): <c>null</c> when the
    /// section is a single page (<c>page == 1</c> and the seam's
    /// <see cref="Kumunita.Core.Posts.FeedResult.HasMore"/> is <c>false</c>);
    /// the <c>_Pager</c> partial renders nothing when this is <c>null</c>.
    /// Serves both the single-community feed (<c>/community/{id}</c>) and the
    /// all-sections feed (<c>/community</c>) — each route sets its own
    /// <c>BaseUrl</c>. The <see cref="Kumunita.Web.Models.PagedViewModel"/>
    /// carries the <c>HasMore</c> signal (D1 — the sole paging signal); there is
    /// no viewer-facing total (C-M7·7 — banned).
    /// </summary>
    public PagedViewModel? Pager { get; set; }

    /// <summary>
    /// M26 U10 (D-SORT·5) — the one shared sort control: the <c>_Sort</c>
    /// partial's model. The <see cref="Kumunita.Web.Models.SortViewModel"/>
    /// carries the surface's <b>closed</b> allowlist (F9 — the control offers
    /// exactly those keys, no dead options); <c>null</c> renders nothing (the
    /// no-sort pin — the <c>_Pager</c> null ⇒ no partial precedent). This
    /// reference surface (the community post feed) always sets it; U11–U15
    /// reuse the same partial per-surface with their own allowed-key
    /// <see cref="Kumunita.Web.Models.SortViewModel.Options"/>.
    /// </summary>
    public SortViewModel? Sort { get; set; }
}

/// <summary>
/// One community entry in a <see cref="FeedViewModel.Communities"/> list —
/// the minimum pair needed to render a link: the component's
/// <c>Id</c> (the <c>/community/{id}</c> route value) and its
/// <c>Name</c> (the visible label). No <c>Enabled</c> /
/// <c>SortOrder</c> / other <see cref="Kumunita.Core.UserInfo.Component"/>
/// fields — the view only needs to draw an anchor, and the controller
/// already filtered to the enabled candidate set before projecting here.
/// </summary>
public sealed record CommunityLink(string Id, string Name);

/// <summary>
/// One visible feed row. The low-entropy projection: the <see cref="Post"/>'s
/// <c>Id</c> (for the detail link), <c>Title</c> (nullable), a
/// <see cref="BodyPreview"/> (truncated body, the list's one-line "what's it
/// about"), the <see cref="Post.Created"/> timestamp, and the author's
/// <see cref="AuthorDisplayName"/> (a <c>GetProfileAsync</c> read, not a
/// decision — see <see cref="FeedViewModel"/> doc). No <c>Audience</c>, no
/// <c>ComponentId</c> (the feed is already component-scoped; the component is
/// the feed's *label*, not a per-row gate), no email/phone/contact — never
/// any <see cref="Kumunita.Core.UserInfo.Profile"/>'s own fields beyond a
/// display name.
/// </summary>
public sealed record PostListItem(
    string Id,
    string? Title,
    string BodyPreview,
    DateTimeOffset Created,
    string AuthorDisplayName,
    /// <summary>The author's subject id (the <see cref="Post"/>'s
    /// <c>AuthorId</c>) — a display convenience: the row's avatar links the
    /// audited serving lane <c>GET /profile/avatar/{subjectId}</c> (the same
    /// "a read, not a decision" pin as <see cref="AuthorDisplayName"/>; the
    /// gate + audit run on the endpoint, never on this field).</summary>
    string AuthorSubjectId,
    string? ComponentName = null,
    string? ComponentId = null,
    /// <summary>The post's reply count (ADR 0226) — soft-deleted replies still
    /// count (ADR 0024), the same number the detail's "Replies (N)" shows. A
    /// display convenience read per feed page via
    /// <c>PostService.CountRepliesAsync</c>; <c>0</c> where a surface does not
    /// load it (drafts, tests).</summary>
    int ReplyCount = 0,
    /// <summary>The acting-as owner's subject id (ADR 0308 D4 — the
    /// <see cref="Kumunita.Core.Posts.Post"/>'s additive <c>ActedById</c>
    /// field; <c>null</c> on the common path, the author is themself). The
    /// "· via {helper}" label (I47) renders off this pair — a display
    /// convenience, never a gate.</summary>
    string? AuthorActedById = null);

/// <summary>
/// Model of the shared <c>_PostCardFoot</c> partial (ADR 0226): where the card's
/// "N replies" link goes (already ending in <c>#replies</c>), the count, the post
/// id, whether the viewer has bookmarked it (ADR 0227, one batched read per page
/// in the host view) and where the bookmark forms return to (the current feed URL).
/// </summary>
public sealed record PostCardFootModel(string RepliesHref, int ReplyCount, string PostId, bool IsBookmarked, string ReturnUrl);
