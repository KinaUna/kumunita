using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Kumunita.Web.Models;

/// <summary>
/// One <b>group row</b> on the <c>/groups</c> list (M2 plan U9; F14 — "my group
/// list shows only groups I own plus groups I belong to").
/// <para>
/// **Exact 3-field projection (U9 pin)** — <see cref="Id"/>, <see cref="Name"/>,
/// <see cref="MemberCount"/>. The source <see cref="Kumunita.Core.UserInfo.Group"/>'s
/// <c>OwnerId</c>, <c>Description</c>, and <c>Created</c> are *not* on this record
/// (the plan's U9 line: "<c>GroupViewModel</c> is a small projection
/// <c>{ Guid Id, string Name, int MemberCount }</c>" — the <c>Group</c> document
/// itself is not a view model; the <c>GroupId</c> in the plan is an opaque
/// <see cref="Kumunita.Core.UserInfo.Group.Id"/> string, see U7's
/// <c>VisibleProfile.SubjectId</c> deviation pin on the opaque subject lane).
/// <see cref="Kumunita.Core.UserInfo.GroupMembership"/> rows never reach the model
/// — only their <see cref="MemberCount"/> does.
/// </para>
/// </summary>
/// <param name="Id">The <see cref="Kumunita.Core.UserInfo.Group.Id"/> (opaque
/// string; not a guaranteed <see cref="Guid"/>).</param>
/// <param name="Name">The group's name (the list's display cell).</param>
/// <param name="MemberCount">The number of the group's active
/// <see cref="Kumunita.Core.UserInfo.GroupMembership"/> rows — U9's second
/// M2 <see cref="Kumunita.Core.UserInfo.IUserInfoService.GetGroupMembersAsync"/>
/// read (the design doc §2.2 contingent-ADD lane the drift-guard opened with
/// <c>GetGroupsForUserAsync</c>).</param>
public sealed record GroupViewModel(string Id, string Name, int MemberCount);

/// <summary>
/// One <b>invitation the actor received</b> on the <c>/groups</c> list
/// (m2b — the "Your invitations" card; the accept/decline self-lane's UI
/// shape). <see cref="GroupId"/> is the route's <c>{id}</c> the two action
/// forms post to; <see cref="GroupName"/> is the display label (resolved at
/// projection through the m2b <c>GetGroupAsync</c> read — the invitee cannot
/// reach the group detail, owner ∪ member gate, until they accept; the name
/// must not depend on it). The <see cref="Kumunita.Core.UserInfo.GroupInvitation"/>
/// source row's <c>Status</c> / <c>InvitedAt</c> / resolution stamps never
/// reach the model — the card only ever carries <em>pending</em> rows, and
/// "who resolved it" is an <c>AccessAudit</c> lane fact, not a UI fact
/// (docs/design/m2b-group-invitations.md).
/// </summary>
public sealed record InvitationViewModel(
    string GroupId,
    string GroupName,
    string InvitedByDisplayName);

/// <summary>
/// One <b>join request the actor made</b> on the <c>/groups</c> list
/// (ADR 0094 — the "Your join requests" card; the withdraw self-lane's UI
/// shape). The <see cref="Kumunita.Core.UserInfo.GroupJoinRequest"/> source
/// row's <c>Status</c> / <c>RequestedAt</c> / resolution stamps never reach
/// the model — the card only ever carries <em>pending</em> rows (the read
/// lane filters them), and "when resolved, by whom" is an
/// <see cref="Kumunita.Core.Authorization.AccessAudit"/> lane fact, not a UI
/// fact (the <see cref="InvitationViewModel"/> pin carried to the join-request
/// axis). There is no "invited by" cell: the resident <em>initiated</em> the
/// request, so <c>GroupId</c> + <c>GroupName</c> is the whole row.
/// </summary>
public sealed record JoinRequestViewModel(
    string GroupId,
    string GroupName);

/// <summary>
/// The <b>group list</b> view model (M2 plan U9 + m2b). Holds the
/// <see cref="IReadOnlyList{GroupViewModel}"/> projection the
/// <c>/groups</c> <c>Index</c> action renders plus — since m2b — the actor's
/// own pending invitations (<see cref="Invitations"/>; empty for an actor
/// without any). The view has no channel to a
/// <see cref="Kumunita.Core.UserInfo.Group"/>'s raw fields.
/// </summary>
public sealed class GroupListViewModel
{
    /// <summary>The groups the actor owns or is a member of (F14's projection).</summary>
    public IReadOnlyList<GroupViewModel> Groups { get; init; } = Array.Empty<GroupViewModel>();

    /// <summary>
    /// The actor's <b>own</b> pending group invitations (m2b read lane #2 —
    /// the <c>GetPendingInvitationsForUserAsync</c> projection, each row's
    /// group name resolved through the single-group read). Empty when the
    /// actor holds none; the card is then absent from the view (not an
    /// "no invitations" placeholder — an empty pending list is the absence of
    /// a feature, not a state).
    /// </summary>
    public IReadOnlyList<InvitationViewModel> Invitations { get; init; } = Array.Empty<InvitationViewModel>();

    /// <summary>
    /// <b>Public</b> groups the actor is <b>not</b> yet a member of (ADR 0094
    /// — the "Other public groups" directory the <c>Request to join</c> lane
    /// is offered on). Same <see cref="GroupViewModel"/> 3-tuple as
    /// <see cref="Groups"/> (the row is the same projection — a group the
    /// actor can see but not join yet); the only lane difference is the view's
    /// affordance (a request button rather than a detail link). Empty when
    /// there is nothing to request; the section is then absent.
    /// </summary>
    public IReadOnlyList<GroupViewModel> PublicGroups { get; init; } = Array.Empty<GroupViewModel>();

    /// <summary>
    /// The actor's <b>own</b> pending join requests (ADR 0094 read lane — the
    /// <c>/groups</c> list's "Your join requests" card + the withdraw
    /// self-lane's UI). Empty when the actor holds none; the card is then
    /// absent from the view (not a "no requests" placeholder).
    /// </summary>
    public IReadOnlyList<JoinRequestViewModel> MyJoinRequests { get; init; } = Array.Empty<JoinRequestViewModel>();
}

/// <summary>
/// The <b>create group</b> form model (M2 plan U9). Bound via <c>[FromForm]</c> on
/// <c>GroupsController.Create</c>. The *owner* is never form-bound — it is minted
/// by the Web layer from <c>KumunitaPrincipal.SubjectId(User)</c> and passed to the
/// M1 seam <see cref="Kumunita.Core.UserInfo.IUserInfoService.CreateGroupAsync"/>
/// (the actor is the owner; ADR 0003 SoD by structural identity, not a re-gate).
/// <see cref="Name"/> is required (a nameless group is a dead row);
/// <see cref="Description"/> is optional (M1's
/// <see cref="Kumunita.Core.UserInfo.Group.Description"/> is a nullable
/// <c>string?</c>).
/// <para>
/// ADR 0010 adds <see cref="IsPrivate"/> (opt-in; <c>false</c> keeps the
/// group public — the back-office "keep it out of the grant/access lists"
/// switch, not a role/ACL: a private group's privacy gate is ADR 0003 SoD by
/// the same standing as its description edit lane — owner ∪ GlobalAdmin).
/// </para>
/// </summary>
public sealed class GroupCreateModel
{
    [Required, MaxLength(100)]
    [Display(Name = "Group name")]
    public string? Name { get; set; }

    [MaxLength(500)]
    [Display(Name = "Description (optional)")]
    public string? Description { get; set; }

    [Display(Name = "Private group")]
    public bool IsPrivate { get; set; }
}

/// <summary>
/// One <b>pending invitation row</b> on the <c>/groups/{id}</c> invite lane
/// (m2b — the owner's "Pending invitations" list with its cancel links).
/// Strict projection, the <see cref="GroupMemberViewModel"/> 2-tuple pin
/// carried to the invitation axis: <see cref="SubjectId"/> (the invitee's
/// opaque <see cref="Kumunita.Core.UserInfo.GroupInvitation.UserId"/> — the
/// cancel route's <c>{subjectId}</c>) + <see cref="DisplayName"/> (a single
/// <see cref="Kumunita.Core.UserInfo.IUserInfoService.GetProfileAsync"/>
/// read; the raw subject id when the profile is absent — fail-safe, not a
/// silent blank row). The source row's <c>InvitedBy</c> / <c>InvitedAt</c>
/// / <c>Status</c> never reach the model: the list shows only <em>pending</em>
/// rows, and "who invited, when" is an <c>AccessAudit</c> lane fact, not a
/// member-list-shaped UI fact (docs/design/m2b-group-invitations.md).
/// </summary>
public sealed record PendingInvitationViewModel(string SubjectId, string DisplayName);

/// <summary>
/// One <b>pending join request</b> on the <c>/groups/{id}</c> review surface
/// (ADR 0094 — the owner ∪ GlobalAdmin's approve/decline list). The
/// <see cref="PendingInvitationViewModel"/> 2-tuple pin carried to the
/// join-request axis: <see cref="SubjectId"/> (the requester's opaque
/// <see cref="Kumunita.Core.UserInfo.GroupJoinRequest.UserId"/> — the
/// approve/decline route's <c>{subjectId}</c>) + <see cref="DisplayName"/>
/// (a <see cref="IUserInfoService.GetProfileAsync"/> / catalog lookup; the raw
/// subject id when the profile is absent — fail-safe, not a silent blank row).
/// The source row's <c>RequestedAt</c> / <c>Status</c> never reach the model
/// (audit-lane and read-lane facts — the list shows only <em>pending</em> rows).
/// </summary>
public sealed record PendingJoinRequestViewModel(string SubjectId, string DisplayName);

/// <summary>
/// One <b>member row</b> on the <c>/groups/{id}</c> member list (M2 plan U10).
/// <para>
/// **Exact 2-field projection pin** — <see cref="SubjectId"/> +
/// <see cref="DisplayName"/>. The <see cref="Kumunita.Core.UserInfo.GroupMembership"/>
/// source row never reaches the model (its <c>GroupId</c> is the route's <c>{id}</c>,
/// its <c>AddedBy</c> is an audit-lane fact, not a UI fact), and the
/// <see cref="Kumunita.Core.UserInfo.Profile"/>'s contact fields
/// (<c>Email</c>/<c>Phone</c>) are <b>not</b> on this record — a member list is not
/// a contact directory; the <c>Directory</c> surface (M2 U7/U8) owns the §9-gated
/// contact block, the <c>Groups</c> surface never opens it (view-model-level
/// C-M2·1 pin, ADR 0006-D — the Web shapes HTTP and the projection decides what
/// reaches the Razor view). U9's note: "reuse <c>GetGroupMembersAsync</c>, do
/// <b>not</b> open a third member-read seam" — this record is the <b>shape</b>
/// of that one lane's U10 consumer.
/// </para>
/// </summary>
/// <param name="SubjectId">The member's opaque
/// <see cref="Kumunita.Core.UserInfo.GroupMembership.UserId"/> subject (a
/// <see cref="Kumunita.Core.UserInfo.Profile.SubjectId"/>).</param>
/// <param name="DisplayName">The member's
/// <see cref="Kumunita.Core.UserInfo.Profile.DisplayName"/> — resolved at
/// projection from the frozen <see cref="Kumunita.Core.UserInfo.IUserInfoService.GetProfileAsync"/>
/// lane; an owner with no profile falls back to the raw
/// <see cref="SubjectId"/> (fail-safe, not a silent blank row).</param>
public sealed record GroupMemberViewModel(string SubjectId, string DisplayName);

/// <summary>
/// The <b>group detail</b> view model (M2 plan U10 — <c>/groups/{id}</c>). Holds
/// the group's identity, its <see cref="OwnerSubjectId"/> (the opaque
/// <see cref="Kumunita.Core.UserInfo.Group.OwnerId"/> — the actor compares this
/// against their own subject to see the "You are the owner" badge and the
/// add/remove forms remain visible), the owner's
/// <see cref="OwnerDisplayName"/> (the display-only
/// <see cref="Kumunita.Core.UserInfo.Profile.DisplayName"/> of that subject —
/// a member *list row* is its own record; the owner also appears in
/// <see cref="Members"/> because <c>CreateGroupAsync</c> commits the owner's own
/// <see cref="Kumunita.Core.UserInfo.GroupMembership"/> row in M1, so the detail
/// "projects owner and members" with one member-list lane — U9's
/// <see cref="Kumunita.Core.UserInfo.IUserInfoService.GetGroupMembersAsync"/>),
/// and <see cref="IsOwner"/> (a display-only badge + a hint; the <b>real</b> ADR
/// 0003 SoD pin lives in the projection rule of
/// <see cref="Kumunita.Core.UserInfo.IUserInfoService.GetGroupsForUserAsync"/>
/// and in M1's <c>Via: Owner</c> audit derivation in the write path — this
/// field is a <i>presentation</i> state, not a gate).
/// <para>
/// **Not a <see cref="Kumunita.Core.UserInfo.Group"/> dump** — <c>GroupId</c> is
/// carried only to survive the add/remove POSTs (a form field) and
/// <c>Created</c> is omitted (a M1-era admin-surface fact, not a resident-facing
/// one). <see cref="Description"/> is carried since ADR 0009 (the detail's
/// "About" block + the owner ∪ GlobalAdmin edit lane's form default), and
/// <c>IsOwner</c> is derived from a string compare
/// rather than a separate role claim (the single identity source is the
/// signed-in principal — ADR 0003 SoD by structural identity, mirroring U9).
/// </para>
/// </summary>
/// <param name="GroupId">The <see cref="Kumunita.Core.UserInfo.Group.Id"/>
/// (opaque string — same pin as the U9 list-row <see cref="GroupViewModel.Id"/>
/// deviation from the frozen <see cref="Kumunita.Core.UserInfo.Group"/>.</param>
/// <param name="Name">The group's name (the detail header).</param>
/// <param name="Description">The group's optional
/// <see cref="Kumunita.Core.UserInfo.Group.Description"/> (rendered under the
/// header when non-empty — ADR 0009); null when the group holds none. The
/// edit lane's form default is <b>the actor minting nothing form-bound</b>:
/// the lane's standing (owner ∪ GlobalAdmin, ADR 0007's new-lane rule) is the
/// controller's <c>TryResolveOwnerSurface</c> gate, never a field here.</param>
/// <param name="OwnerSubjectId">The group owner's opaque
/// <see cref="Kumunita.Core.UserInfo.Group.OwnerId"/> subject (the form's
/// "removedBy" hint + the <see cref="IsOwner"/> compare source — never a
/// claim, never a form-writable field).</param>
/// <param name="OwnerDisplayName">The owner's display name (a single
/// <see cref="Kumunita.Core.UserInfo.IUserInfoService.GetProfileAsync"/> read;
/// falls back to <paramref name="OwnerSubjectId"/> when the profile is absent —
/// fail-safe, not a silent "(owner)" stub).</param>
/// <param name="IsOwner">Whether the signed-in actor is <paramref
/// name="OwnerSubjectId"/> — a <b>presentation</b> state ("You are the owner"
/// badge on the <c>Detail</c> view); the SoD <b>gate</b> is M1's
/// <see cref="Kumunita.Core.UserInfo.IUserInfoService.AddGroupMemberAsync"/>
/// / <see cref="Kumunita.Core.UserInfo.IUserInfoService.RemoveGroupMemberAsync"/>
/// derivation (<c>Via: Owner</c>/<c>Via: Admin</c>) + the
/// <see cref="Kumunita.Core.UserInfo.IUserInfoService.GetGroupsForUserAsync"/>
/// projection (non-owner/non-member 404 from the route).</param>
/// <param name="Members">The per-group member rows (owner included — see
/// <see cref="GroupMemberViewModel"/>'s doc for the owner-row pin), projected
/// through <see cref="Kumunita.Core.UserInfo.IUserInfoService.GetGroupMembersAsync"/>
/// (the U9 second M2 read — one read lane serves both U9's <c>MemberCount</c>
/// and U10's <c>Members</c>; never a third seam, design doc §2.7).</param>
/// <param name="PendingInvitations">The group's pending invitations
/// (m2b read lane #3 — the <c>GetPendingInvitationsForGroupAsync</c>
/// projection, each row's display name resolved through
/// <see cref="Kumunita.Core.UserInfo.IUserInfoService.GetProfileAsync"/>).
/// Empty when the group holds none; the invite lane then renders its
/// invite form only. The detail's <see cref="IsOwner"/> badge is the
/// *presentation* hint for it — the real SoD gate (C-M2b·1: owner ∪
/// GlobalAdmin) is in the controller's invite/cancel actions, not on this
/// carrier.</param>
/// <param name="IsPrivate">ADR 0010 — the group's
/// <see cref="Kumunita.Core.UserInfo.Group.IsPrivate"/></param>
public sealed record GroupDetailViewModel(
    string GroupId,
    string Name,
    string? Description,
    string OwnerSubjectId,
    string OwnerDisplayName,
    bool IsOwner,
    IReadOnlyList<GroupMemberViewModel> Members,
    IReadOnlyList<PendingInvitationViewModel> PendingInvitations,
    IReadOnlyList<ResidentOption> ResidentCandidates,
    bool IsPrivate = false)
{
    // ── Group posts (ADR 0013) — the membership-scoped feed lives on the
    //    detail page (GroupPosts / GroupPostsTotal); the composer is its
    //    own page (GET /groups/{id}/posts/new + the paired POST). The
    //    Detail action loads the feed from the same
    //    ListGroupFeedAsync / GetGroupIdsAsync lanes the old
    //    /groups/{id}/posts page used, so the access decision + aggregate
    //    audit row are unchanged (G·1/G·3/G·5).
    //    These are object-initializer properties (not positional params) so
    //    their defaults may be non-constant (a C# positional default must be a
    //    compile-time constant — [] is not), and the existing shape-pinning Web
    //    test keeps compiling unchanged. ──
    public IReadOnlyList<PostListItem> GroupPosts { get; init; } = [];

    public int GroupPostsTotal { get; init; }

    public bool CanPost { get; init; }

    // ── ADR 0026 — group name/description translations ─────────────────────
    // The same three properties the ADR 0022 post-detail surface carries
    // (PostDetailViewModel): the row set (a "a read, not a decision" surface —
    // visibility already inherited the group's owner∪member reach), the enabled
    // catalog language set (with its HasTranslation flag) the chips / "add a
    // translation" candidate list render from, and the standing pin (a display
    // convenience, not a gate — the real deny is UserInfoService's
    // AddGroupTranslationAsync standing check, which re-runs the same rule
    // server-side). Reusing the ADR 0022 LanguageOption record (PostDetailViewModel
    // file) — the same (code, native name, has translation) shape.
    public IReadOnlyList<Kumunita.Core.UserInfo.GroupTranslation> GroupTranslations { get; init; } = [];

    public IReadOnlyList<LanguageOption> Languages { get; init; } = [];

    public bool CanTranslate { get; init; }

    // ── ADR 0094 — resident self-initiated join requests (public groups) ──
    // The owner ∪ GlobalAdmin's review surface on the detail page: the group's
    // pending join requests (each row's display name resolved through the same
    // catalog read as the member rows). Object-initializer property (not a
    // positional param) so the existing positional shape-pin keeps its
    // ordering.
    public IReadOnlyList<PendingJoinRequestViewModel> PendingJoinRequests { get; init; } = [];

    // ── Group events (ADR 0089) — the membership-scoped events feed lives on
    //    the same detail page (the group-posts lane's shape, carried to the M4
    //    event surface): the feed rows + total + the "New event" button's
    //    visibility pin. The Detail action loads the feed from
    //    <c>IEventService.ListGroupEventsAsync</c> (the single access decision
    //    + aggregate AccessAudit row, GE·5) and reuses the same
    //    <c>GetGroupIdsAsync</c> membership read that drives <see cref="CanPost"/>
    //    — the detail page is member-scoped by its owner ∪ member gate, so every
    //    viewer here is a member and sees the feed + the "New event" button.
    //    Object-initializer properties (not positional params) for the same
    //    non-constant-default + shape-pinning reasons as the group-post slots. ──
    public IReadOnlyList<GroupEventListItem> GroupEvents { get; init; } = [];

    public int GroupEventsTotal { get; init; }

    /// <summary>Whether the actor is a member of this group (the "New event"
    /// button's visibility pin — the <see cref="CanPost"/> analog for the M4
    /// event surface; the POST create gate is the authoritative deny, GE·3).</summary>
    public bool CanCreateEvent { get; init; }

    // ── M7 (ADR 0090 D5) — the two paged sections' pagers ──────────────────────
    // The detail page renders **two** paged sections (the group posts + the
    // group events) — each carries its own <see cref="PagedViewModel"/> (the
    // section-scoped names make each <c>_Pager</c>'s <c>BaseUrl</c> +
    // <c>FilterParams</c> unambiguous). The F2 one-page no-render pin: null on
    // a single page — the <c>_Pager</c> partial renders nothing. Object-initializer
    // properties (not positional params) so the existing shape-pinning Web test
    // keeps compiling unchanged.
    /// <summary>The group-posts section's pager (M7, ADR 0090 D5) — null on a
    /// single page (F2); the <c>_Pager</c> partial renders nothing then.</summary>
    public PagedViewModel? PagerPosts { get; init; }

    /// <summary>The group-events section's pager (M7, ADR 0090 D5) — null on a
    /// single page (F2); the <c>_Pager</c> partial renders nothing then.</summary>
    public PagedViewModel? PagerEvents { get; init; }

    // ── M26 U11 (D-SORT·5) — the two list sections' sort controls ──────────────
    // The detail page renders **two** list surfaces (the group posts + the
    // group events), each with its own closed allowlist (U2 §2.2 rows 2–3 vs
    // row 6). The _Sort partial (one shared control — no per-surface fork,
    // C-SORT·1) renders nothing when the VM field is null (the no-sort pin,
    // the _Pager null ⇒ no partial precedent). Object-initializer properties
    // (not positional params) so the existing shape-pinning Web test keeps
    // compiling unchanged.
    /// <summary>The group-posts section's sort control (M26 U11) — the closed
    /// post-feed allowlist (U2 §2.2 row 2: created desc, modified desc, title asc).</summary>
    public SortViewModel? SortPosts { get; init; }

    /// <summary>The group-events section's sort control (M26 U11) — the closed
    /// group-events allowlist (U2 §2.2 row 6: start asc, created desc — no
    /// title; F9, no dead options on the section's _Sort link set).</summary>
    public SortViewModel? SortEvents { get; init; }
}

// U10's add/remove routes carry a single [FromForm] subjectId each (the route
// distinguishes add vs remove) — no dedicated form model needed, matching
// U7/U8's "a form is a field, not a record" pin. The owner id the write seams
// take (`addedBy` / `removedBy`) is always the actor's subject, minted
// from the signed-in principal by the controller — never a form field.

/// <summary>
/// One selectable resident for the detail's "Add a member" dropdown — the
/// same two-field shape as <see cref="GroupMemberViewModel"/>, projected from
/// a non-blocked <see cref="Kumunita.Core.UserInfo.Profile"/> (the directory's
/// visibility surface — every non-blocked resident, the platform is
/// invitation-only) <i>minus</i> the group's current members (adding someone
/// already in is a no-op the form should not offer). The view renders it as
/// a plain <c>&lt;option&gt;</c> and filters client-side (name contains).
/// </summary>
/// <param name="SubjectId">The resident's
/// <see cref="Kumunita.Core.UserInfo.Profile.SubjectId"/> (the form's
/// <c>subjectId</c> field value — the add-member seam's <c>userId</c>).</param>
/// <param name="DisplayName">The resident's
/// <see cref="Kumunita.Core.UserInfo.Profile.DisplayName"/> (falling back to
/// the raw <see cref="SubjectId"/> when the name is blank — fail-safe, not a
/// silent blank option).</param>
public sealed record ResidentOption(string SubjectId, string DisplayName);
// ── Group posts (ADR 0013, group-posts milestone U7) — the channel's three
//    view-model types. Mirrors of the M3 post surface's view types (U7 pin:
//    "mirror, minus the audience slot") — the group lane's access decision
//    is membership (G·1), so there is no audience editor and no component
//    picker; the group's membership is the audience proxy. The rows reuse
//    the M3 <see cref="PostListItem"/> / <see cref="ReplyItem"/> records
//    verbatim (same namespace; "reuse, don't re-invent"). The controller
//    (GroupsController's group-post actions) is the only writer of these. ──

/// <summary>
/// The <b>group post detail</b> surface (ADR 0013, U7) —
/// <c>GET /groups/{id}/posts/{postId}</c> + its one-level reply list. A
/// *projection* of
/// <see cref="Kumunita.Core.Posts.PostService.GetGroupPostAsync"/>'s
/// <see cref="Kumunita.Core.Posts.PostDetailResult"/> — the single detail
/// decision row (G·5, TargetId = the post id) is already written at the
/// Core layer, and the <see cref="Replies"/> list is the
/// <b>already-authorized</b> one-level set returned *as-is* under the
/// parent's single group-lane decision (G·7 — no second evaluation, no
/// per-reply row; the C-M3·1 analog). A <b>denied</b> or <b>missing</b>
/// post is mapped by the controller to a 404 (the group lane's fail-closed
/// shape — G·3/G·4, the GroupsController "a non-visible group 404s"
/// precedent; the audience lane is never evaluated, G·8) before this model
/// is built, so the view never receives one for a post the viewer may not
/// read. <see cref="GroupId"/> is the reply form's <b>target slot</b>
/// (the M3 <see cref="PostDetailViewModel"/>'s reply-form target analog —
/// the form posts to <c>/groups/{GroupId}/posts/{Post.Id}/replies</c>).
/// <para>
/// **No dedicated reply view-model** (the U7 pin, exactly as M3 renders
/// its reply form inline on the detail page): a one-field <c>body</c>
/// plain form, no per-reply audience (G·7 — a reply inherits the parent's
/// single group-lane decision).
/// </para>
/// </summary>
public sealed class GroupPostDetailViewModel
{
    public string GroupId { get; set; } = string.Empty;

    /// <summary>
    /// The post's **group's name** (the <see cref="GroupId"/>'s stored
    /// <c>Group.Name</c>), shown in the **viewer's language** when a
    /// user-added name translation exists for it (the ADR 0026 floor,
    /// exactly the community-name idiom the feed's
    /// <c>ResolveCommunityNameAsync</c> uses), and feeding the "back to the
    /// group" link's label on the detail page. A display pin, not a gate:
    /// the post's single group-lane decision already ran in
    /// <c>GetGroupPostAsync</c>. A display gap, not an error: when the group
    /// cannot be resolved the view falls back to the raw id (the page still
    /// renders). The link's <b>target</b> is unaffected.
    /// </summary>
    public string GroupDisplayName { get; set; } = string.Empty;

    public Kumunita.Core.Posts.Post Post { get; set; } = null!;

    public string AuthorDisplayName { get; set; } = string.Empty;

    /// <summary>The author's subject id (the <see cref="Kumunita.Core.Posts.Post"/>'s
    /// <c>AuthorId</c>) — a display convenience: the avatar links the audited
    /// serving lane <c>GET /profile/avatar/{subjectId}</c> (the same "a read,
    /// not a decision" pin as <see cref="AuthorDisplayName"/>).</summary>
    public string AuthorSubjectId { get; set; } = string.Empty;

    /// <summary>The acting-as owner's subject id (ADR 0308 D4 — the
    /// <see cref="Kumunita.Core.Posts.Post"/>'s additive <c>ActedById</c>
    /// field; <c>null</c> on the common path, the author is themself). The
    /// "· via {helper}" label (I47) renders off this pair — the display
    /// convenience read the <see cref="AuthorDisplayName"/> rides alongside;
    /// never a gate.</summary>
    public string? AuthorActedById { get; set; }

    /// <summary>The already-authorized one-level replies (G·7 — as-is under
    /// the parent's single group-lane decision; the M3
    /// <see cref="ReplyItem"/> shape reused verbatim).</summary>
    public IReadOnlyList<ReplyItem> Replies { get; set; } = [];

    /// <summary>Whether the signed-in actor authored the post (a display
    /// pin, not a gate — the M3 <see cref="PostDetailViewModel.IsAuthor"/>
    /// analog).</summary>
    public bool IsAuthor { get; set; }

    // ── ADR 0022 — user-added post translations (group lane) ──

    /// <summary>The post's user-added translations, keyed by their target
    /// language code (a "a read, not a decision" surface; visibility already
    /// inherited the post's single group-lane decision).</summary>
    public IReadOnlyList<Kumunita.Core.Posts.PostTranslation> PostTranslations { get; set; } = [];

    /// <summary>Every enabled <see cref="Kumunita.Core.Localization.LanguageCatalog"/>
    /// language (in <c>SortOrder</c>) with its
    /// <see cref="LanguageOption.HasTranslation"/> flag — the set the
    /// "available translations" chips and the "add a translation" candidate
    /// list render from.</summary>
    public IReadOnlyList<LanguageOption> Languages { get; set; } = [];

    /// <summary>Whether the signed-in actor holds standing to
    /// <b>add</b> a translation of this group post (ADR 0022 — on the group
    /// lane that is the author or a GlobalAdmin only; the component-moderator
    /// standing does not reach a group lane, ADR 0007). A display pin, not a
    /// gate.</summary>
    public bool CanTranslate { get; set; }

    // ── TD lane (ADR 0027) — the authored-in language as a first-class variant ──

    /// <summary>The language the group post was **authored in** (ADR 0018,
    /// <see cref="Post"/>'s <c>LanguageCode</c>) — carried **additively** on
    /// this model (TD·6: the shared <see cref="LanguageOption"/> record is
    /// untouched). TD·1: the detail surface renders this code as the
    /// **first, default-visible** variant chip, and TD·4: the "Add a …"
    /// candidate list excludes it. Populated by the detail controller from
    /// <c>Post.LanguageCode</c> — a read, never a write (TD·7: no Core or
    /// schema change).</summary>
    public string OriginalLanguageCode { get; set; } = string.Empty;
}

/// <summary>
/// The <b>group-post composer</b> form-bound model (ADR 0013, U7) —
/// <c>POST /groups/{id}/posts</c>. Mirrors the M3
/// <see cref="PostComposeViewModel"/> **minus** the
/// <see cref="PostComposeViewModel.Audience"/> / audience-picker slot (the
/// U7 pin): the group's membership is the audience proxy — there is no
/// audience to choose, and the service writes the post's <c>Audience</c>
/// non-null and <b>empty</b> (G·8) regardless of anything on this form.
/// Title is optional (a group post's <c>Title ?</c> is the M3
/// <see cref="Kumunita.Core.Posts.Post"/> shape); the body is required.
/// The group's identity is the route's <c>{id}</c> — never form-bound
/// (a form-bound <c>GroupId</c> would be a lane-bypass hole; the
/// controller mints <see cref="Kumunita.Core.Posts.GroupPostDraft.GroupId"/>
/// from the route, and the create gate's membership decision is the
/// authoritative deny — G·3).
/// </summary>
public sealed class GroupPostComposeViewModel
{
    public string? Title { get; set; }

    public string Body { get; set; } = string.Empty;

    /// <summary>
    /// The composer's <b>authored-in language</b> picker (ADR 0018, ADR 0005 B)
    /// — the BCP-47 code the author is writing this group post in. A form-bound
    /// <c>&lt;select&gt;</c> posting <see cref="LanguageCode"/>; empty/unset is
    /// materialized from the instance default server-side at write time
    /// (<see cref="Kumunita.Core.Posts.PostService.CreateGroupPostAsync"/>).
    /// </summary>
    public string? LanguageCode { get; set; }

    /// <summary>
    /// The composer's language *picker* options — the instance's **enabled**
    /// language catalog (<see cref="Kumunita.Core.Localization.LanguageCatalog"/>),
    /// ordered by <see cref="Kumunita.Core.Localization.LanguageCatalog.SortOrder"/>.
    /// <b>[BindNever]</b> — the form POSTs a <see cref="LanguageCode"/>, not a
    /// catalog-list shape (the <see cref="PostComposeViewModel.Components"/>
    /// single-source pin at the language layer).
    /// </summary>
    [BindNever]
    public IReadOnlyList<(string Code, string NativeName)> Languages { get; set; } = [];

    /// <summary>
    /// The composer's <b>save-as-draft</b> toggle (ADR 0037) — a form-bound
    /// checkbox. When checked, the group post is written with
    /// <see cref="Kumunita.Core.Posts.Post.IsDraft"/> true: it is saved but
    /// visible to <b>no one except its author</b> (not even a group member, a
    /// moderator, or a <see cref="Kumunita.Core.Identity.Roles.GlobalAdmin"/>)
    /// until the author publishes it
    /// (<see cref="Kumunita.Core.Posts.PostService.PublishPostAsync"/>). The
    /// draft gate runs before the group-lane membership decision
    /// (<see cref="Kumunita.Core.Posts.PostService.GetGroupPostAsync"/>), so
    /// the membership proxy is moot until publish.
    /// </summary>
    public bool SaveAsDraft { get; set; } = false;

    /// <summary>The composer's shape is well-formed for a <c>POST</c>:
    /// <see cref="Body"/> must be non-empty (a bodyless post is a dead row;
    /// the M3 <see cref="PostComposeViewModel.IsValid"/> body pin, minus the
    /// component/audience slots that do not exist on this lane).</summary>
    public bool IsValid => !string.IsNullOrWhiteSpace(Body);
}

// ── Group events (ADR 0089) — the ADR 0013 membership lane applied to the M4
//    event surface. Three view types: a feed row (on the group's Detail page,
//    the group-post <see cref="PostListItem"/> analog), a composer/edit form
//    model (the M4 <c>EventEditorModel</c> minus the audience + component slots
//    — the group's membership is the audience proxy, the service pins a non-null
//    empty <c>Audience</c> + <c>ComponentId = string.Empty</c>, GE·8), and a
//    detail surface (the M4 <c>EventDetailViewModel</c> analog: the event +
//    author + the viewer's RSVP + the author-only RSVP list). The group's
//    identity is the route's <c>{id}</c> — never a form field. ──

/// <summary>
/// One <b>group-event feed row</b> on the group's detail page (ADR 0089, the
/// <see cref="PostListItem"/> group-post feed analog). The low-entropy
/// projection: the event's <c>Id</c> (the detail link), <c>Title</c>, a
/// <see cref="BodyPreview"/> (truncated body), the <see cref="Start"/> instant
/// (the feed's ordering key — the event idiom, contrast the group-post feed's
/// <c>Created</c>), and the author's <see cref="AuthorDisplayName"/> (a
/// <c>GetProfileAsync</c> read, not a decision). No <c>Audience</c> /
/// <c>ComponentId</c> (the lane is already group-scoped, GE·2 — the group is
/// the feed's *label*, not a per-row gate).
/// </summary>
/// <param name="Id">The <see cref="Kumunita.Core.Events.Event.Id"/> (the detail
/// link's target).</param>
/// <param name="Title">The event's <see cref="Kumunita.Core.Events.Event.Title"/>.</param>
/// <param name="BodyPreview">A truncated <see cref="Kumunita.Core.Events.Event.Body"/> (the
/// row's one-line "what's it about").</param>
/// <param name="Start">The event's <see cref="Kumunita.Core.Events.Event.Start"/> (rendered
/// by the one <c>kw-dt</c> tag helper).</param>
/// <param name="AuthorDisplayName">The author's display name (a read convenience,
/// the avatar's audited serving lane, never a gate).</param>
/// <param name="AuthorSubjectId">The author's subject id (the avatar link's target).</param>
public sealed record GroupEventListItem(
    string Id,
    string Title,
    string BodyPreview,
    DateTimeOffset Start,
    string AuthorDisplayName,
    string AuthorSubjectId,
    /// <summary>The acting-as owner's subject id (ADR 0308 D4 — the event's
    /// additive <c>ActedById</c> field; <c>null</c> on the common path). The
    /// "· via {helper}" label (I47) renders off this pair — a display
    /// convenience, never a gate.</summary>
    string? AuthorActedById = null);

/// <summary>
/// The <b>group-event composer / editor</b> form-bound model (ADR 0089, GE·2/GE·8)
/// — <c>POST /groups/{id}/events</c> (create) and
/// <c>POST /groups/{id}/events/{eventId}/edit</c> (edit). The M4
/// <see cref="EventEditorModel"/> **minus** the audience editor and the
/// component picker: the group's membership is the audience proxy (there is no
/// audience to choose — the service writes a non-null <b>empty</b>
/// <c>Audience</c>, GE·8), and the lane is group-exclusive (the service pins
/// <c>ComponentId = string.Empty</c>, GE·2). The group's identity is the route's
/// <c>{id}</c> — never form-bound (a form-bound group id would be a lane-bypass
/// hole; the create gate's membership decision is the authoritative deny, GE·3).
/// The time fields are wall-clock <see cref="DateTime"/>s in the author's
/// effective time zone (ADR 0019) — the M4
/// <see cref="EventEditorModel.Start"/> shape (a <c>datetime-local</c> posts a
/// local string with no offset; the server resolves the actor's zone and
/// converts to a UTC instant at write time).
/// </summary>
public sealed class GroupEventComposeViewModel
{
    public string? Title { get; set; }

    public string Body { get; set; } = string.Empty;

    /// <summary>The event's start wall-clock time (the form's
    /// <c>datetime-local</c> <c>Start</c> field; the M4
    /// <see cref="EventEditorModel.Start"/> shape — a <c>DateTime</c> in the
    /// author's effective time zone, converted to a UTC instant by the
    /// controller before it reaches the service).</summary>
    [Required(ErrorMessage = "A start time is required.")]
    public DateTime Start { get; set; }

    /// <summary>The event's end wall-clock time (the M4
    /// <see cref="EventEditorModel.End"/> shape; the same zone + conversion
    /// contract as <see cref="Start"/>).</summary>
    [Required(ErrorMessage = "An end time is required.")]
    public DateTime End { get; set; }

    public string? Location { get; set; }

    /// <summary>The (display-only) capacity — **not** a gate (the M4
    /// <see cref="Kumunita.Core.Events.Event.Capacity"/> pin).</summary>
    public int? Capacity { get; set; }

    /// <summary>The author's picked chip color (display metadata, <c>null</c> = the
    /// theme default; the M4 <see cref="Kumunita.Core.Events.Event.Color"/> pin).</summary>
    public string? Color { get; set; }

    /// <summary>
    /// The composer's <b>authored-in language</b> picker (ADR 0018, ADR 0005 B) —
    /// the BCP-47 code the author is writing this group event in. A form-bound
    /// <c>&lt;select&gt;</c> posting <see cref="LanguageCode"/>; empty/unset is
    /// materialized from the instance default server-side at write time (the M4
    /// <c>EventService</c> language-resolution precedent).
    /// </summary>
    public string? LanguageCode { get; set; }

    /// <summary>
    /// The composer's language *picker* options — the instance's **enabled**
    /// language catalog (<see cref="Kumunita.Core.Localization.LanguageCatalog"/>),
    /// ordered by <see cref="Kumunita.Core.Localization.LanguageCatalog.SortOrder"/>.
    /// <b>[BindNever]</b> — the form POSTs a <see cref="LanguageCode"/>, not a
    /// catalog-list shape.
    /// </summary>
    [BindNever]
    public IReadOnlyList<(string Code, string NativeName)> Languages { get; set; } = [];

    /// <summary>
    /// The composer's <b>save-as-draft</b> toggle (ADR 0037). A group event is
    /// always written as a <b>draft</b> by <see cref="Kumunita.Core.Events.IEventService.CreateGroupEventAsync"/>
    /// (the ADR 0037 pin — <c>IsDraft = true</c> regardless of this toggle: the
    /// create seam has no published shortcut, and publish is the author's explicit
    /// lane). Carried for the form's checkbox shape; the create seam's draft pin
    /// is authoritative.
    /// </summary>
    public bool SaveAsDraft { get; set; } = true;

    /// <summary>The composer's shape is well-formed for a <c>POST</c>:
    /// <see cref="Body"/> must be non-empty (a bodyless event is a dead row) and
    /// <see cref="End"/> after <see cref="Start"/> (an event is a content-
    /// <i>with-time</i> document — a missing or inverted time is a dead row).
    /// The M4 <see cref="EventEditorModel"/> Start/End required + ordered pin,
    /// minus the audience slot that does not exist on this lane.</summary>
    public bool IsValid =>
        !string.IsNullOrWhiteSpace(Body)
        && End > Start;
}

/// <summary>
/// The <b>group-event detail</b> surface (ADR 0089, the M4
/// <see cref="EventDetailViewModel"/> analog) —
/// <c>GET /groups/{id}/events/{eventId}</c>. A *projection* of
/// <see cref="Kumunita.Core.Events.IEventService.GetGroupEventAsync"/>'s
/// <see cref="Kumunita.Core.Events.Event"/>: the single detail decision row
/// (GE·5, TargetId = the event id) is already written at the Core layer, and a
/// denied/missing event is mapped by the controller to a 404 (the group lane's
/// fail-closed shape — GE·3/GE·4, the GroupsController "a non-visible group 404s"
/// precedent). The <b>RSVP surface</b> is the M4 lane reused as-is (GE·7: RSVP +
/// reminders inherit the event's single group-lane decision — the author sees
/// the full RSVP list, every member sees their own RSVP; the lane is keyed by
/// <c>EventId</c>, no group branch). The author's standing gates the Edit /
/// Publish affordances (GE·4, author-only — <b>no</b> GlobalAdmin override).
/// </summary>
public sealed class GroupEventDetailViewModel
{
    public string GroupId { get; set; } = string.Empty;

    /// <summary>The group's <b>display name</b> (the <see cref="GroupId"/>'s
    /// stored <c>Group.Name</c>, resolved into the viewer's language when a
    /// user-added name translation exists — the ADR 0026 floor, exactly the
    /// community-name idiom the group-post detail uses), feeding the "back to
    /// the group" link's label. A display pin, not a gate: the event's single
    /// group-lane decision already ran in <c>GetGroupEventAsync</c>.</summary>
    public string GroupDisplayName { get; set; } = string.Empty;

    public Kumunita.Core.Events.Event Event { get; set; } = null!;

    public string AuthorDisplayName { get; set; } = string.Empty;

    /// <summary>The author's subject id (the <see cref="Kumunita.Core.Events.Event.AuthorId"/>)
    /// — a display convenience: the avatar links the audited serving lane
    /// <c>GET /profile/avatar/{subjectId}</c>.</summary>
    public string AuthorSubjectId { get; set; } = string.Empty;

    /// <summary>The acting-as owner's subject id (ADR 0308 D4 — the
    /// <see cref="Kumunita.Core.Events.Event"/>'s additive <c>ActedById</c>
    /// field; <c>null</c> on the common path, the author is themself). The
    /// "· via {helper}" label (I47) renders off this pair — the display
    /// convenience read the <see cref="AuthorDisplayName"/> rides alongside;
    /// never a gate.</summary>
    public string? AuthorActedById { get; set; }

    /// <summary>Whether the signed-in actor authored the event (a display pin,
    /// not a gate — the GE·4 author-only edit/publish affordances).</summary>
    public bool IsAuthor { get; set; }

    /// <summary>The viewer's own RSVP (the M4 <c>GetMyRsvpAsync</c> read; null
    /// when the actor has not RSVP'd yet).</summary>
    public Kumunita.Core.Events.EventRsvp? MyRsvp { get; set; }

    /// <summary>The author-only RSVP list (the M4 <c>GetRsvpsAsync</c> read,
    /// populated only for the author — a non-author sees an empty list; GE·7).</summary>
    public IReadOnlyList<EventRsvpEntry> Rsvps { get; set; } = [];
}
/// <summary>
/// The Members tab of the group detail page (the C11 extracted partial
/// <c>_GroupMembers.cshtml</c>): the member list (the self-row /
/// owner-row lane, ADR 0008), the pending invitations, the pending
/// join-request review (ADR 0094), the owner's invite lane (m2b), and the
/// owner ∪ GlobalAdmin's add-member lane (C-M2·3 / ADR 0007). The
/// presentation is unchanged — the model threads the parent view-model
/// plus the view-locals the tab uses (the owner ∪ GlobalAdmin gate,
/// the actor's own subject, the invite/add filter placeholder, and the
/// add-member form's action).
/// </summary>
public sealed record GroupMembersModel(
    GroupDetailViewModel Model,
    bool CanManage,
    string? Subject,
    string FilterNamePlaceholder,
    string AddHref);

/// <summary>
/// The translation Edit/Add modals of the group detail page (the C11
/// extracted partial <c>_GroupTranslationModals.cshtml</c>): one Bootstrap
/// modal per language the standing-holder may edit or add (the ADR 0071
/// shape; the group's translation fields are name + description, plain
/// text — the ADR 0026 group translation surface). The markup is
/// unchanged — the partial threads the parent view-model plus the
/// view-locals the modals use (the code→native-name resolver and the
/// close-button accessible name).
/// </summary>
public sealed record GroupTranslationModalsModel(
    GroupDetailViewModel Model,
    Func<string, string> LangName,
    string AriaClose);

/// <summary>
/// The Replies section of the group-post detail page (the C11 extracted
/// partial <c>_GroupPostReplies.cshtml</c>): the per-reply card (the
/// ADR 0027 / ADR 0049 chip-swap variant, the ADR 0048 edit/remove
/// translation lane, the ADR 0016 author edit + ADR 0024 soft-delete
/// lane). The markup is unchanged — the replies' view-locals are
/// threaded via the model.
/// </summary>
public sealed record GroupPostRepliesModel(
    GroupPostDetailViewModel Model,
    string PostId,
    string DefaultVariant,
    Func<string, string> LangName,
    string ConfirmRemoveTrans,
    string ConfirmDeleteReply);

/// <summary>
/// The Reply composer of the group-post detail page (the C11 extracted
/// partial <c>_GroupPostComposer.cshtml</c>): the one-field body POST
/// form (M3 shape, G·7: no per-reply audience) with the language picker
/// and the rich-editor toolbar. The markup is unchanged — the composer's
/// view-locals are threaded via the model.
/// </summary>
public sealed record GroupPostComposerModel(
    GroupPostDetailViewModel Model,
    string PostId,
    string DefaultVariant);