using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Kumunita.Web.Models;

/// <summary>
/// One <see cref="TodoItem"/> as a <b>list row</b> (the <c>GET
/// /projects/todos</c> feed + the subtask rows on the detail page — the
/// M4 <c>EventRow</c> shape, design doc §2.3 / lane plan U07).
/// <para>
/// **<see cref="GroupNames"/>** (ADR 0073) is the to-do's **addressed-to**
/// group metadata — the group grants in its <see cref="TodoItem.Audience"/>
/// (resolved to display names). **<see cref="CanClaim"/>** (ADR 0073) is the
/// row-level **claim affordance** — whether this actor may claim this to-do
/// now (it is unassigned **and** the actor is a member of an addressed group
/// or community), computed server-side over the *same* standing the service
/// enforces (a convenience mirror for rendering the button, never a gate —
/// the authoritative decision is the service's <c>ClaimTodoAsync</c> lane).
/// The **community** addressed-to hint is already carried by
/// <see cref="ComponentDisplayName"/> (the to-do's
/// <see cref="TodoItem.ComponentId"/> — the community it is scoped to).
/// </para>
/// <para>
/// The audience gate is the service's (the feed's single
/// <c>CanSeeAsync(Read)</c>, the detail's single <c>CanAsync(Read)</c> —
/// C3, C6); every display name here is a **read** lookup via
/// <c>IUserInfoService.GetProfileAsync</c> / <c>GetComponentsAsync</c>
/// (never an access decision — the M4 feed action's idiom), falling back
/// to the raw id (null-safe: no null-coalescing exception).
/// </para>
/// <para>
/// **<see cref="Status"/>** is the to-do's nullable state label (C-M5·4 —
/// a string, **not** an enum; the status *icon* is a client-side display
/// mapping, C-M5·9). **<see cref="AssigneeId"/> /
/// <see cref="AssigneeDisplayName"/>** are display + standing metadata
/// (C-M5·6), never a gate (read is the <c>Audience</c> decision, C-M5·3).
/// **<see cref="ParentId"/> / <see cref="ParentTitle"/>** mark a subtask
/// under its parent (the sole hierarchy mechanism — C-M5·7); a
/// top-level to-do has both null.
/// </para>
/// </summary>
public sealed record TodoRow(
    string Id,
    string Title,
    string? Body,
    string? Status,
    string? AssigneeId,
    string? AssigneeDisplayName,
    string? ParentId,
    string? ParentTitle,
    string AuthorId,
    string AuthorDisplayName,
    string? ComponentId,
    string? ComponentDisplayName,
    string LanguageCode,
    DateTimeOffset Created,
    DateTimeOffset? Modified,
    // ADR 0079 — the optional dates (the Event Start/End shape, but
    // OPTIONAL): `null` = no date. Display metadata only (the <kw-dt>
    // TagHelper renders them in the effective timezone; null renders
    // empty — the views gate the label on non-null).
    DateTimeOffset? StartAt,
    DateTimeOffset? DueAt,
    IReadOnlyList<string> GroupNames,
    bool CanClaim,
    // The to-do's board-placement board ids (a read lookup — the feed's
    // copy-to / move-to pickers exclude the boards a to-do already sits on;
    // a board never offers itself as its own target). Empty when the row
    // was not read with its placements (the detail lane resolves them
    // itself, in Placements).
    IReadOnlyList<string> PlacementBoardIds);

/// <summary>
/// The <b>to-do feed</b> view model (the <c>GET /projects/todos</c> read
/// surface — the caller-visible to-dos, ordered by <see
/// cref="TodoItem.Created"/> descending, paged; the M4
/// <c>EventIndexViewModel</c> shape).
/// <para>
/// **<see cref="Components"/>** (the filter picker's options) is the
/// enabled <c>Component</c> set (a *filter, never a gate* — C-M3·2);
/// <see cref="CurrentComponentId"/> is the selected filter (null ⇒
/// unfiltered). **<see cref="AssigneeId"/>** is the optional assignee
/// filter (a filter, never a gate — C-M5·6); <see
/// cref="CurrentAssigneeId"/> is the selected value (null ⇒ unfiltered).
/// **<see cref="UnassignedOnly"/>** (ADR 0073) is the **unassigned pool**
/// filter (a filter, never a gate) — when set, the feed shows only the
/// unassigned to-dos a group / community member can pick up and claim.
/// <see cref="CurrentPage"/> is the current page number (1-based).
/// </para>
/// </summary>
public sealed record TodoIndexViewModel(
    IReadOnlyList<TodoRow> Todos,
    IReadOnlyList<(string Id, string Name)> Components,
    string? CurrentComponentId,
    string? CurrentAssigneeId,
    bool UnassignedOnly,
    int CurrentPage,
    // ADR 0087 D6 — the "blocked only" feed filter (a filter, never a gate —
    // C-TBD·2); the toggle link toggles this.
    bool BlockedOnly = false,
    // The "assigned to me" feed filter (a filter, never a gate — C-M5·6):
    // when set, the feed shows only the to-dos assigned to the viewing
    // actor (the controller resolves it to the actor's own subject id, the
    // <c>ClaimTodoAsync</c> shape). The toggle checkbox reflects this.
    bool AssignedToMe = false,
    // M7 (ADR 0090 D5) — the pager (the F2 one-page no-render pin: null on a
    // single page). Carries the <c>componentId</c> / <c>assigneeId</c> /
    // <c>unassignedOnly</c> / <c>blockedOnly</c> filters (D7) as
    // <see cref="PagedViewModel.FilterParams"/>.
    PagedViewModel? Pager = null,
    // M26 U12 (D-SORT·5) — the one shared sort control (the U10 _Sort
    // reference, reused verbatim — C-SORT·1). The todos surface's closed
    // allowlist (row 7: created/modified/title + its own due/status keys);
    // <c>null</c> (a no-sort surface) renders nothing (the C-SORT·2 pin —
    // the _Pager null ⇒ no partial precedent).
    SortViewModel? Sort = null);

/// <summary>
/// One <see cref="BoardItemPlacement"/> of the to-do, enriched with the
/// board + lane titles it resolves to (the <c>GET
/// /projects/todos/{id}</c> detail's **board placements** surface — the
/// F2 cross-reference the board view (U10) renders from). The placement's
/// visibility is the to-do's + the board's (C-M5·3 — a denied board is a
/// 404 / 403 at its own read lane, not a hidden row here; this surface is
/// read *after* the to-do's single <c>CanAsync(Read)</c> already ran).
/// The board / lane titles are **read** lookups over the frozen document
/// store (a display convenience — the M4 <c>EventController</c>
/// <c>IDocumentStore</c> idiom), null-safe: a missing row renders the raw
/// id.
/// </summary>
public sealed record TodoPlacementRow(
    string PlacementId,
    string BoardId,
    string? BoardTitle,
    string LaneId,
    string? LaneTitle,
    int Order);

/// <summary>
/// The <b>to-do detail</b> view model (the <c>GET /projects/todos/{id}</c>
/// read surface — the full-body read; the feed shows the title + a
/// preview and links here).
/// <para>
/// **<see cref="Subtasks"/>** are the to-do's direct children (each a
/// full to-do — its own status / assignee / audience decision — the
/// F9 pin; the service's per-subtask <c>CanAsync(Read)</c> gate already
/// ran, a denied subtask is not returned). **<see
/// cref="Placements"/>** is the to-do's board + lane membership (F2 — a
/// to-do appears on each board it is placed on).
/// </para>
/// </summary>
public sealed record TodoDetailViewModel(
    TodoRow Todo,
    IReadOnlyList<TodoRow> Subtasks,
    IReadOnlyList<TodoPlacementRow> Placements,
    // ADR 0086 D9 — the **project link** on the to-do detail (the D6
    // dangling-association rule: both fields are `null` when the to-do has
    // no `ProjectId`, or the target project is soft-deleted / unreadable by
    // the actor — the link is then omitted entirely, never a 404/403 for the
    // to-do itself; the `pl.todo.project_link` kw-l key labels it).
    string? ProjectId = null,
    string? ProjectTitle = null,
    // ADR 0088 — the to-do's user-added translations (the ADR 0027 chip-swap +
    // ADR 0049 default-visible-variant + ADR 0022 add-form shape; the
    // <see cref="Kumunita.Core.Projects.TodoTranslation"/> rows), the
    // enabled-catalog language set the chips / add-form render from, the
    // display pin (creator ∪ assignee ∪ Translator ∪ GlobalAdmin — the real
    // gate is the server-side re-check in the write lanes), and the authored-in
    // language code.
    IReadOnlyList<Kumunita.Core.Projects.TodoTranslation>? Translations = null,
    IReadOnlyList<LanguageOption>? Languages = null,
    bool CanTranslate = false,
    string OriginalLanguageCode = "",
    // ADR 0087 D4 — the "waiting on" chip (the service's
    // <see cref="Kumunita.Core.Projects.TodoDetailResult.Blocker"/> —
    // access-scoped: an unreadable / absent / soft-deleted blocker degrades to
    // the generic label). `null` = the to-do is not blocked (no chip).
    Kumunita.Core.Projects.BlockerChip? Blocker = null,
    // ADR 0100 — the to-do's comments + replies (the service's
    // <see cref="Kumunita.Core.Projects.TodoDetailResult.Comments"/>; C-M3·1:
    // the to-do's single Read decision already ran, a comment inherits it — no
    // per-comment decision). Ordered by Created ascending. `null`/empty = no
    // comments yet (the view renders the empty-state label + composer).
    IReadOnlyList<CommentRow>? Comments = null,
    // The **status / assign** display pin on the to-do detail (the
    // <see cref="TodoRow.CanClaim"/> convenience-mirror shape — the real
    // gate is the server-side re-check in the <c>set-status</c> /
    // <c>assign</c> write lanes, C-M5·6): whether the actor holds
    // **creator ∪ assignee ∪ GlobalAdmin** standing over the to-do. The
    // view renders the status select + the assign picker only when this
    // is true (a read-allowed stranger sees the detail but not the
    // mutation controls — the dropdown's Claim / Assign-to-me items
    // remain their own, separately-gated affordances).
    bool CanUpdate = false,
    // ADR 0115 D2 (M14 interlock) — the **event link** on the to-do detail
    // (the D2 dangling-safe rule: all three fields are `null` when the to-do
    // has no `EventId`, or the target event is soft-deleted / unreadable by
    // the actor — the chip is then omitted entirely, never a 404/403 for the
    // to-do itself; the `todo.event_link` kw-l key labels it).
    string? EventId = null,
    string? EventTitle = null,
    string? EventLinkPath = null,
    // ADR 0115 D3 (M14 interlock) — the **event picker** on the to-do detail
    // (the <c>set-event</c> lane's affordance; the U04
    // <c>POST /projects/todos/{id}/set-event</c> form). <see
    // cref="TodoEventPicker"/> carries the actor's visible events + the
    // to-do's current selection. `null` = the actor has no visible events —
    // the picker card hides (the ADR 0086 D9 <c>Projects.Count &gt; 0</c>
    // hide rule; the picker is a display surface, never a gate, C-M14·4).
    TodoEventPicker? EventPicker = null,
    // ADR 0044 / 0147 — the to-do's tags, resolved to display names in the
    // viewer's language (the <see cref="Posts.PostDetailViewModel.Tags"/>
    // shape). A "read, not a decision" surface: the to-do's single Read
    // decision already ran; a dangling TagId simply drops (renders as
    // nothing, not a 404). Empty = no chips.
    IReadOnlyList<(string Slug, string DisplayedName)>? Tags = null);

/// <summary>
/// The model the <c>Views/Projects/_TodoTranslationModals</c> partial
/// renders (IMPROVE-CODE C11 — extracted from <c>TodoDetail.cshtml</c>).
/// Carries the view-local resolution the modal block needed (the
/// <c>LangName</c> resolver, the a11y <c>AriaClose</c>, the add/edit form
/// actions, the original title pre-fill) so the partial is self-contained
/// and the parent view no longer inlines the ~110-line block.
/// </summary>
public sealed record TodoTranslationModalsModel(
    bool CanTranslate,
    IReadOnlyList<Kumunita.Core.Projects.TodoTranslation>? Translations,
    IReadOnlyList<LanguageOption>? Languages,
    string OriginalTitle,
    string EditAction,
    string AddAction,
    string AriaClose,
    Func<string, string> LangName);

/// <summary>
/// The model the <c>Views/Projects/_TodoStatusAssignEvent</c> partial
/// renders (IMPROVE-CODE C11 — extracted from <c>TodoDetail.cshtml</c>).
/// Carries the view-local resolution the status / assign + event-picker
/// region needed (the <c>CanUpdate</c> gate, the to-do id + status /
/// assignee, the <see cref="TodoEventPicker"/>, the a11y <c>AriaClose</c>,
/// and the fixed-vocabulary <c>StatusLabelKey</c>) so the partial is
/// self-contained and the parent view no longer inlines the ~270-line
/// block. The seeded <c>Assign_Users</c> options stay in <c>ViewData</c>
/// (a partial inherits it), so they are not threaded here.
/// </summary>
public sealed record TodoStatusAssignEventModel(
    bool CanUpdate,
    string TodoId,
    string? Status,
    string? AssigneeId,
    string? AssigneeDisplayName,
    Func<string, string> StatusLabelKey,
    TodoEventPicker? EventPicker,
    string AriaClose);

/// <summary>
/// The model the <c>Views/Projects/_TodoComments</c> partial renders
/// (IMPROVE-CODE C11 — extracted from <c>TodoDetail.cshtml</c>). Carries the
/// to-do's comments + the <c>TodoId</c> the comment lanes POST to + the
/// <c>DefaultVariant</c> (the ADR 0049 language the resident is reading in —
/// the composer's language-picker default, resolved in the parent view). The
/// seeded <c>TodoComment_Languages</c> option list stays in <c>ViewData</c>
/// (a partial inherits it), so it is not threaded here.
/// </summary>
public sealed record TodoCommentsModel(
    IReadOnlyList<CommentRow>? Comments,
    string TodoId,
    string DefaultVariant);

/// <summary>
/// The **event picker** affordance on the to-do detail (ADR 0115 D3, the M14
/// interlock — the <c>set-event</c> lane's UI). Carries the actor's visible
/// events (<see cref="Options"/>) + the to-do's current selection
/// (<see cref="CurrentEventId"/>).
/// <para>
/// **<see cref="Options"/>** is the actor's visible events — the **frozen**
/// <see cref="Kumunita.Core.Events.IEventService.ListMineAsync"/> (the
/// actor's own events, authored ∪ RSVPed — the ADR 0065 posture), **capped
/// at 25** for the <c>&lt;select&gt;</c> (a display cap, never a gate —
/// C-M14·4). **<see cref="CurrentEventId"/>** is the to-do's stored
/// <see cref="Kumunita.Core.Projects.TodoItem.EventId"/> (the <c>&lt;
/// select&gt;</c> prefill — the association the lane is editing). An empty
/// <see cref="Options"/> list hides the picker card in the view (a picker
/// with no options is a noise surface, not a control — the ADR 0086 D9
/// hide rule).
/// </para>
/// </summary>
public sealed record TodoEventPicker(
    IReadOnlyList<(string Id, string Name)> Options,
    string? CurrentEventId = null,
    // The default start / end wall-clock instant (in the actor's effective
    // zone — ADR 0019) for the "create a new event" modal's two
    // <input type="datetime-local"> fields. The controller seeds both
    // (Start = now rounded to the whole minute, End = Start + 1 h — the
    // <see cref="EventController"/> CreateGet idiom); the form POSTs the
    // values verbatim as wall-clock strings and the server converts to UTC
    // at write time (the ADR 0019 wall-clock contract). Both are
    // **display defaults**, never a gate (C-M14·4) — the actor can edit
    // them in the modal before submitting.
    DateTime Start = default,
    DateTime End = default);

/// <summary>
/// One <see cref="Kumunita.Core.Projects.TodoComment"/> as a **detail row**
/// (the <c>GET /projects/todos/{id}</c> comments surface — ADR 0100). The
/// comment inherits the to-do's single <c>Read</c> decision (C-M3·1); its
/// <see cref="AuthorDisplayName"/> is a **read** lookup (a display
/// convenience, never an access decision — the M4/M5 idiom).
/// <para>
/// **<see cref="ParentId"/>** marks a reply under its parent comment (the
/// sole hierarchy mechanism — C-M5·7); a top-level comment has it null.
/// **<see cref="IsAuthor"/>** is the row-level **delete affordance** —
/// whether this actor may delete this comment now (author-only, ADR 0016 — a
/// convenience mirror for rendering the button; the authoritative decision is
/// the service's <c>DeleteTodoCommentAsync</c> lane). **<see
/// cref="DeletedAt"/>** is the ADR 0024 soft-delete stamp (a non-null value
/// renders the deleted placeholder in place of the body).
/// </para>
/// </summary>
public sealed record CommentRow(
    string Id,
    string? ParentId,
    string AuthorId,
    string AuthorDisplayName,
    string Body,
    string LanguageCode,
    DateTimeOffset Created,
    DateTimeOffset? DeletedAt,
    bool IsAuthor,
    /// <summary>The ADR 0308 D4 acting-as marker (the <c>TodoComment.ActedById</c> half of the pair) — null on the common path; the comments surface renders "· via {helper}" via the shared _ViaHelper partial.</summary>
    string? ActedById = null);

/// <summary>
/// The **compose / edit** form model (the <c>GET /projects/todos/new</c>
/// + <c>POST /projects/todos</c> / <c>POST /projects/todos/{id}</c>
/// lanes — the M4 <c>EventEditorModel</c> shape, U07 deliverable 2).
/// <para>
/// **Field set** (each reuses an existing mechanism — the design doc
/// §2.2 / §2.3 provenance):
/// <list type="bullet">
/// <item><see cref="Title"/> — required (the card label + the adapter
/// <c>Name</c>); <see cref="Body"/> — optional Markdown (a to-do is
/// usable title-only — the common case; the one
/// <c>MarkdownRenderer</c> / <c>bindRichEditor</c>, ADR 0025 / 0031).</item>
/// <item><see cref="Status"/> — the nullable state label (a string, not
/// an enum — C-M5·4; display metadata, never a gate).</item>
/// <item><see cref="AssigneeId"/> — display + standing, **never a gate**
/// (C-M5·3 / C-M5·6) — the form's assignee picker (U09) posts a subject
/// id; empty = unassigned.</item>
/// <item><see cref="ParentId"/> — the parent to-do on the **create**
/// lane (a non-null value creates the to-do as a subtask — C-M5·7); on
/// the **edit** lane it is the new parent (a non-null value
/// **reparents**); <see cref="ClearParent"/> is the explicit unparent
/// (the <see cref="Kumunita.Core.Projects.UpdateTodoRequest"/> partial
/// shape — both null / false is a no-op on the hierarchy); the **cycle
/// guard** is the service's (U05's pin).</item>
/// <item><see cref="ComponentId"/> — a feed organizer (C-M3·2: a filter,
/// never a gate).</item>
/// <item><see cref="Audience"/> — the M2 reusable
/// <see cref="AudienceEditorModel"/> (the single-source pin;
/// <see cref="AudienceEditorModel.BuildAudience()"/> is the one
/// deserialization site; ADR 0001-B) — the **sole** access boundary on
/// the form.</item>
/// <item><see cref="LanguageCode"/> — the authored-in tag (ADR 0018);
/// empty is materialized from the instance default server-side at write
/// time (the service's <c>ResolveLanguageCodeAsync</c> shape).</item>
/// <item><see cref="TagIds"/> — a <see cref="string"/> form field (the
/// <c>tag-suggest.ts</c> JSON-array / CSV shape), parsed server-side by
/// <see cref="Kumunita.Web.Security.TagSlugParser.Parse"/> (the M4 body-parse
/// idiom — the client never posts a structured shape).</item>
/// </list>
/// </para>
/// </summary>
public sealed class TodoEditorModel
{
    /// <summary>The to-do's display label (the card label — the
    /// <see cref="Kumunita.Core.Projects.TodoItem.Title"/> row).
    /// Required on both lanes.</summary>
    [Required(ErrorMessage = "A title is required.")]
    public string? Title { get; set; }

    /// <summary>The optional rich body (Markdown — the one
    /// <see cref="Kumunita.Web.Security.MarkdownRenderer"/>, edited by
    /// the one <c>bindRichEditor</c>; a to-do is usable title-only).</summary>
    public string? Body { get; set; }

    /// <summary>The to-do's state label (a string, not an enum — C-M5·4;
    /// empty/unset = no status).</summary>
    public string? Status { get; set; }

    /// <summary>The assignee's subject id (display + standing, never a
    /// gate — C-M5·3 / C-M5·6); empty = unassigned.</summary>
    public string? AssigneeId { get; set; }

    /// <summary>The parent to-do's id — the **create** lane creates the
    /// to-do as a subtask (C-M5·7); the **edit** lane reparents to it.
    /// Picked from <see cref="ParentOptions"/> (the actor's visible
    /// top-level to-dos — the F9 pin: a subtask's own <c>ParentId</c> is
    /// unchanged by the child's existence).</summary>
    public string? ParentId { get; set; }

    /// <summary>Explicit unparent (the edit lane only — sets
    /// <c>ParentId = null</c>; <see cref="Kumunita.Core.Projects
    /// .UpdateTodoRequest.ClearParent"/>). A checkbox + hidden fallback
    /// (the <c>SaveAsDraft</c> round-trip shape) so the flag survives
    /// invalid-POST re-renders.</summary>
    public bool ClearParent { get; set; }

    /// <summary>The "waiting on" to-do's id (ADR 0087 D5) — a non-null value
    /// sets the <c>BlockedByTodoId</c> (a hint, never a gate — C-TBD·2);
    /// <c>null</c> = not blocked. Picked from <see cref="BlockerOptions"/>
    /// (the actor's readable, non-deleted to-dos — the C-TBD·4 display
    /// surface; the C-TBD·3 cycle guard is the service's).</summary>
    public string? BlockedByTodoId { get; set; }

    /// <summary>Explicit un-block (the edit lane only — sets
    /// <c>BlockedByTodoId = null</c>; <see cref="Kumunita.Core.Projects
    /// .UpdateTodoRequest.ClearBlockedBy"/>). <see cref="ClearParent"/>
    /// idiom — the flag survives invalid-POST re-renders.</summary>
    public bool ClearBlockedBy { get; set; }

    /// <summary>The feed organizer (a <c>Component</c> id) — a
    /// <b>filter, never a gate</b> (C-M3·2).</summary>
    public string? ComponentId { get; set; }

    /// <summary>The optional **start** wall-clock time (ADR 0079 — the Event
    /// Start/End shape, but optional; <c>null</c> = no date). A
    /// <see cref="DateTime"/> (no offset) because the browser's
    /// <c>datetime-local</c> posts a local wall-clock string with no offset,
    /// and the server is authoritative for the conversion to a stored UTC
    /// instant (ADR 0019 — the platform default, overridden per account).
    /// The controller resolves the actor's effective time zone via
    /// <c>EffectiveTimezoneResolver</c> and converts this wall-clock value to
    /// a UTC <see cref="DateTimeOffset"/> at write time; the edit lane
    /// re-converts the stored UTC instant back into the actor's zone for
    /// display. On the edit lane a blank field posts <c>null</c> (clears the
    /// stored value — the <c>UpdateTodoRequest</c> partial-update shape).
    /// </summary>
    public DateTime? StartAt { get; set; }

    /// <summary>The optional **due** wall-clock time (ADR 0079). Same
    /// binding + clearing shape as <see cref="StartAt"/>; <see
    /// cref="IsValid"/> requires it to not precede the start when both are
    /// set (the Event "the end time must be after the start" precedent).
    /// </summary>
    public DateTime? DueAt { get; set; }

    /// <summary>The to-do's **audience** editor — the M2 reusable
    /// <see cref="AudienceEditorModel"/> (the single-source pin; the
    /// **sole** access boundary on the form — the
    /// <see cref="ComponentId"/> is a filter, never a gate).</summary>
    public AudienceEditorModel Audience { get; set; } = new();

    /// <summary>The authored-in language (ADR 0018) — empty/unset is
    /// materialized from the instance default server-side at write time.</summary>
    public string? LanguageCode { get; set; }

    /// <summary>The composer's language *picker* options — the
    /// instance's **enabled** catalog, ordered by <c>SortOrder</c> (the
    /// <c>SeedLanguagePickerAsync</c> seed). <b>[BindNever]</b> — the
    /// form POSTs a <see cref="LanguageCode"/>, not a catalog-list shape.</summary>
    [BindNever]
    public IReadOnlyList<(string Code, string NativeName)> Languages { get; set; } = [];

    /// <summary>The composer's component *picker* options — the enabled
    /// <c>Component</c> set (the <c>SeedComponentPickerAsync</c> seed).
    /// <b>[BindNever]</b> — the form POSTs a <see cref="ComponentId"/>.</summary>
    [BindNever]
    public IReadOnlyList<(string Id, string Name)> Components { get; set; } = [];

    /// <summary>The **parent picker** options — the actor's **visible**
    /// top-level to-dos (<see cref="Kumunita.Core.Projects.TodoItem
    /// .ParentId"/> null, non-deleted, audience-filtered by the service's
    /// <c>CanSeeAsync(Read)</c> — the F9 pin: a subtask is a full to-do,
    /// and picking a parent never mutates the parent). <b>[BindNever]</b>
    /// — the form POSTs a <see cref="ParentId"/>.</summary>
    [BindNever]
    public IReadOnlyList<(string Id, string Title)> ParentOptions { get; set; } = [];

    /// <summary>The **blocker picker** options — the actor's **readable,
    /// non-deleted** to-dos (<see cref="Kumunita.Core.Projects.IProjectService
    /// .ListPickerTodosAsync"/>, audience-filtered by the service's
    /// <c>CanSeeAsync(Read)</c>). A **display** surface, never a gate
    /// (C-TBD·4). <b>[BindNever]</b> — the form POSTs a
    /// <see cref="BlockedByTodoId"/>.</summary>
    [BindNever]
    public IReadOnlyList<(string Id, string Title)> BlockerOptions { get; set; } = [];

    /// <summary>The to-do's **project association** (ADR 0086 D4 / D9) —
    /// the <see cref="Kumunita.Core.Projects.TodoItem.ProjectId"/>: a feed
    /// filter, never a gate (C-PL·3). Bound from the <c>name="ProjectId"</c>
    /// picker on the new-form lane; on the **edit** lane it is the current
    /// association the standalone set-project form prefills (the U04
    /// <c>SetTodoProjectAsync</c> seam is the enforcement — a blank choice is
    /// <c>null</c> = clear). Optional — a to-do is usable project-less.</summary>
    public string? ProjectId { get; set; }

    /// <summary>The composer's **project picker** options — the actor's
    /// readable, non-deleted <see cref="Kumunita.Core.Projects.Project"/> set
    /// (the <c>SeedProjectPickerAsync</c> seed, the
    /// <see cref="SeedGoalPickerAsync"/> shape). A **display** surface, never
    /// a gate (C-PL·3). <b>[BindNever]</b> — the form POSTs a
    /// <see cref="ProjectId"/>.</summary>
    [BindNever]
    public IReadOnlyList<(string Id, string Name)> Projects { get; set; } = [];

    /// <summary>The composer's **tag** input — a <see cref="string"/>
    /// form field (JSON array of labels or a CSV fallback), parsed
    /// server-side by <see cref="Kumunita.Web.Security.TagSlugParser.Parse"/>
    /// (the M4 idiom — the client never posts a structured shape).</summary>
    public string? TagIds { get; set; }

    /// <summary>The to-do's **current** tag slugs (the edit lane's
    /// <c>tag-suggest.ts</c> <c>data-tag-suggest-initial</c> prefill).
    /// <b>[BindNever]</b> — the form POSTs a <see cref="TagIds"/> string,
    /// not a slug list. Seeded server-side from the stored to-do's
    /// <c>TagIds</c> → <c>Tag</c> slugs (the
    /// <see cref="Posts.PostsController"/>
    /// <c>SeedExistingTagSlugsAsync</c> shape).</summary>
    [BindNever]
    public IReadOnlyList<string> ExistingTagSlugs { get; set; } = [];

    /// <summary>
    /// true when the model is well-formed for a round-trip. <see
    /// cref="Title"/> is required (the card label — a to-do with no title
    /// is a malformed shape, not a silent blank card); <see
    /// cref="Audience"/> is well-formed (the editor's
    /// <see cref="AudienceEditorModel.IsValid"/> — a missing mode is a
    /// malformed post, not a silent default — C1); and the optional dates
    /// (ADR 0079) are coherent — when both <see cref="StartAt"/> and
    /// <see cref="DueAt"/> are set, the due date must not precede the
    /// start (the Event Start ≤ End shape; the controller adds the
    /// localized error message).
    /// </summary>
    public bool IsValid
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Title))
                return false;
            if (Audience is null || !Audience.IsValid)
                return false;
            // ADR 0079 — the due date must not precede the start (the
            // EventController `End < Start` shape refusal).
            if (StartAt is not null && DueAt is not null && DueAt < StartAt)
                return false;
            return true;
        }
    }
}

/// <summary>
/// The **add-subtask** form model (the <c>POST
/// /projects/todos/{id}/subtasks</c> lane — U07's bind shape: <c>Title /
/// Body / Status / AssigneeId</c>). The <see cref="ParentId"/> is the
/// route's to-do — it is **not** a form field (a posted parent would be
/// a parallel hierarchy shape next to the route; the lane's pin is the
/// parent's own <c>ParentId</c> staying unchanged — C-M5·7). No
/// <see cref="AudienceEditorModel"/> on this form — the subtask inherits
/// the detail page's grant surface (its <c>Audience</c> is written from
/// the create-lane default — a public to-do, the ADR 0001-B
/// <c>null</c> shape); the FACES this lane exercises (F7 / F8 / F9) are
/// the service's standing + cascade gates.
/// </summary>
public sealed class AddSubtaskModel
{
    /// <summary>The subtask's display label (required — a subtask is a
    /// full to-do, the F9 pin).</summary>
    [Required(ErrorMessage = "A title is required.")]
    public string? Title { get; set; }

    /// <summary>The subtask's optional rich body (Markdown).</summary>
    public string? Body { get; set; }

    /// <summary>The subtask's state label (a string, not an enum —
    /// C-M5·4).</summary>
    public string? Status { get; set; }

    /// <summary>The subtask's assignee (a subject id; empty = unassigned
    /// — display + standing, never a gate — C-M5·3 / C-M5·6).</summary>
    public string? AssigneeId { get; set; }

    /// <summary>true when the model is well-formed (a subtask needs a
    /// title; the rest is optional — a subtask is usable title-only, the
    /// same floor as the create lane).</summary>
    public bool IsValid => !string.IsNullOrWhiteSpace(Title);
}
