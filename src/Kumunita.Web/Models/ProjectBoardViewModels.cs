using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Kumunita.Web.Models;

/// <summary>
/// One <see cref="KanbanBoard"/> as a <b>list row</b> (the <c>GET
/// /projects/boards</c> feed + the board's own row on the detail page — the
/// M4 <c>EventRow</c> shape, design doc §2.3 / lane plan U08).
/// <para>
/// The audience gate is the service's (the feed's single
/// <c>CanSeeAsync(Read)</c>, the detail's single <c>CanAsync(Read)</c> —
/// C3, C6); the author + component display names here are **read** lookups
/// via <c>IUserInfoService.GetProfileAsync</c> / <c>GetComponentsAsync</c>
/// (never an access decision — the M4 feed action's idiom), falling back to
/// the raw id (null-safe: no null-coalescing exception).
/// </para>
/// <para>
/// **<see cref="Description"/>** is optional Markdown (the ADR 0025 shape —
/// the one <c>MarkdownRenderer</c> / <c>bindRichEditor</c>); a board is
/// usable title-only. **<see cref="ComponentId"/> /
/// <see cref="ComponentDisplayName"/>** are a feed filter (C-M3·2: a filter,
/// never a gate).
/// </para>
/// </summary>
public sealed record BoardRow(
    string Id,
    string Title,
    string? Description,
    string AuthorId,
    string AuthorDisplayName,
    string? ComponentId,
    string? ComponentDisplayName,
    string LanguageCode,
    DateTimeOffset Created,
    DateTimeOffset? Modified,
    // ADR 0086 D9 — the board's **project association** as stored (may
    // dangle — the row is a display surface, never a gate, C-PL·3). The
    // "Add to Project…" dropdown item preselects the current choice so the
    // modal's picker opens on it (the BoardEdit set-project card idiom).
    string? ProjectId = null,
    // ADR 0115 (M14 interlock carried to the board surface) — the board's
    // **event association** as stored (may dangle — the row is a display
    // surface, never a gate, C-M14·1). The "Link to event…" picker preselects
    // the current choice so it opens on it (the set-event card idiom).
    string? EventId = null,
    // IMPROVE-SOCIETY I47 (ADR 0308 D4) — the acting-as owner's subject id
    // (the `KanbanBoard.ActedById` additive field; null on the common path,
    // the author is themself). The "· via {helper}" label render keys off
    // this pair. Additive display field, default null — never a gate.
    string? AuthorActedById = null);

/// <summary>
/// The <b>board feed</b> view model (the <c>GET /projects/boards</c> read
/// surface — the caller-visible boards, ordered by
/// <see cref="KanbanBoard.Created"/> descending, paged; the M4
/// <c>EventIndexViewModel</c> / U07 <c>TodoIndexViewModel</c> shape).
/// <para>
/// **<see cref="Components"/>** (the filter picker's options) is the
/// enabled <c>Component</c> set (a *filter, never a gate* — C-M3·2);
/// <see cref="CurrentComponentId"/> is the selected filter (null ⇒
/// unfiltered). <see cref="CurrentPage"/> is the current page number
/// (1-based).
/// </para>
/// </summary>
public sealed record BoardIndexViewModel(
    IReadOnlyList<BoardRow> Boards,
    IReadOnlyList<(string Id, string Name)> Components,
    string? CurrentComponentId,
    int CurrentPage,
    // ADR 0086 D9 — the row dropdown's **project picker** options (the
    // <c>SeedProjectPickerAsync</c> seed) for the "Add to Project…" modal —
    // a **display** surface, never a gate (C-PL·3). Empty ⇒ the item and
    // the modal hide (a picker with no options is a noise surface, not a
    // control — the BoardEdit F10 rule).
    IReadOnlyList<(string Id, string Name)>? Projects = null,
    // M7 (ADR 0090 D5) — the pager (the F2 one-page no-render pin: null on a
    // single page). Carries the <c>componentId</c> filter (D7) as
    // <see cref="PagedViewModel.FilterParams"/>.
    PagedViewModel? Pager = null,
    // M26 U12 (D-SORT·5) — the one shared sort control (the U10 _Sort
    // reference, reused verbatim — C-SORT·1). The boards surface's closed
    // allowlist (row 8: created/modified/title); <c>null</c> (a no-sort
    // surface) renders nothing (the C-SORT·2 pin).
    SortViewModel? Sort = null);

/// <summary>
/// One <see cref="KanbanLane"/> of a board, enriched with its visible
/// <see cref="TodoItem"/> cards (the <c>GET /projects/boards/{id}</c> detail
/// — the **two-level decision** (C-M5·3): the board's single
/// <c>CanAsync(Read)</c> entry gate already ran, and each card's
/// <see cref="TodoItem"/> is itself <c>CanAsync(Read)</c>-gated — a denied
/// card is **not returned**, not just hidden in the view; the service's
/// <c>BoardDetailResult.Lanes</c> is the source).
/// <para>
/// **<see cref="Status"/>** is the status the lane **imparts** on a to-do
/// moved into it (C-M5·4 — a string, **not** an enum; <c>null</c> = imparts
/// none). **<see cref="MaxItems"/>** is the lane's **advisory** capacity
/// (C-M5·5 — <c>null</c> = no limit; refused not dropped). Both are
/// **display** of the service's decision, never a gate. **<see
/// cref="Cards"/>** are the lane's visible cards (F2 — a to-do appears on
/// each board it is placed on; F4 / F5 / F6 — the lane's <c>Status</c> /
/// <c>MaxItems</c> are the input the service's reorder + move lanes read).
/// </para>
/// </summary>
public sealed record LaneDetailRow(
    string LaneId,
    string Title,
    string? Status,
    int? MaxItems,
    int Order,
    IReadOnlyList<TodoCardRow> Cards);

/// <summary>
/// One <see cref="TodoItem"/> card on a board lane (the <c>GET
/// /projects/boards/{id}</c> detail's card surface — the F2 / F3 cross-
/// reference the board view (U10) renders from). The card's visibility is
/// the to-do's **and** the board's (C-M5·3 — the service's two-level
/// decision already ran; a denied card is not returned, not hidden).
/// <para>
/// **<see cref="PlacementId"/>** is the <see cref="BoardItemPlacement.Id"/>
/// — the service's first arg to the reorder lanes
/// <c>MoveTodoWithinLaneAsync</c> / <c>MoveTodoToAdjacentLaneAsync</c> (the
/// U10 card dropdown's reorder URLs reference it). **<see
/// cref="TodoId"/>** is the to-do's id — the route's <c>{id}</c> for the
/// copy-to / move-to lanes (the service's
/// <c>CopyTodoToBoardAsync</c> / <c>MoveTodoToBoardAsync</c> first arg).
/// **<see cref="Status"/>** is the to-do's state label (C-M5·4 — a string,
/// not an enum; the status *icon* is a client-side display mapping,
/// C-M5·9). **<see cref="AssigneeId"/> /
/// <see cref="AssigneeDisplayName"/>** are display + standing metadata
/// (C-M5·6), never a gate (read is the <c>Audience</c> decision, C-M5·3).
/// </para>
/// </summary>
public sealed record TodoCardRow(
    string PlacementId,
    string TodoId,
    string Title,
    string? Status,
    string? AssigneeId,
    string? AssigneeDisplayName,
    int Order,
    // ADR 0079 — the optional dates (the Event Start/End shape, but OPTIONAL):
    // `null` = no date. Display metadata only — the board card renders the
    // due date so a kanban view shows the deadline at a glance (the <kw-dt>
    // TagHelper renders it in the effective timezone; null renders empty,
    // the card gates the line on non-null).
    DateTimeOffset? StartAt,
    DateTimeOffset? DueAt,
    // ADR 0087 D4 — the card's **waiting-on chip** (the D4 surface): the
    // access-scoped `BlockerChip` the service resolved for this card's
    // `BlockedByTodoId` (an unreadable / absent / soft-deleted blocker
    // degrades to `Generic`, no title / link — C-TBD·4). `null` = the card
    // has no blocker, so the chip is omitted entirely (the TodoDetail chip
    // idiom). A **hint** — it never gates the card (D2).
    Kumunita.Core.Projects.BlockerChip? Blocker = null,
    // ADR 0106 — the card's "Details" expander surface (reveals the body,
    // the Start / Due dates if set, the waiting-on if set, and the
    // community): the to-do's **body** (rendered as markdown in the view —
    // a title-only to-do leaves it empty → the "no body" hint), and its
    // **community display name** (the enabled-component name the controller
    // resolved from `ComponentId`; `null` when unscoped / unresolvable, in
    // which case the expander omits the community line). Display metadata
    // only — never a gate (the card's visibility already ran the two-level
    // read decision, C-M5·3).
    string? Body = null,
    string? CommunityDisplayName = null,
    // IMPROVE-SOCIETY I07 — the to-do's authored-in language code (ADR 0018,
    // the `TodoItem.LanguageCode` shape); the _BoardCard partial wraps the
    // card body in `lang`/`dir` from it (fail-safe: blank ⇒ no attributes).
    // Additive display field, default "" — never a gate.
    string LanguageCode = "");

/// <summary>
/// The <b>board detail</b> view model (the <c>GET /projects/boards/{id}</c>
/// read surface — the board + its lanes, each with its visible cards).
/// <para>
/// **<see cref="Board"/>** is the board's own row (title / description /
/// author display name — the F3 pin: a board is gated by its own
/// <c>Audience</c>, the service's single entry <c>CanAsync(Read)</c>).
/// **<see cref="Lanes"/>** are the board's lanes (ordered by <c>Order</c>
/// ascending), each with its visible cards — the two-level decision is the
/// service's (C-M5·3, the §2.3 pin). **<see cref="CanEdit"/>** (ADR 0070)
/// gates the board-head ⋮ menu's "Edit board" item (creator ∪ GlobalAdmin
/// — the same standing the service's <c>UpdateBoardAsync</c>
/// server-enforces; the view renders what the action knows, C3).
/// </para>
/// </summary>
public sealed record BoardDetailViewModel(
    BoardRow Board,
    IReadOnlyList<LaneDetailRow> Lanes,
    bool CanEdit = false,
    // ADR 0086 D9 — the **project link** on the board detail (the D6
    // dangling-association rule: both fields are `null` when the board has
    // no `ProjectId`, or the target project is soft-deleted / unreadable by
    // the actor — the link is then omitted entirely, never a 404/403 for the
    // board itself; the `pl.board.project_link` kw-l key labels it).
    string? ProjectId = null,
    string? ProjectTitle = null,
    // ADR 0115 D2 (M14 interlock carried to the board surface) — the
    // **event link** on the board detail (the D2 dangling-safe rule: all
    // three fields are `null` when the board has no `EventId`, or the target
    // event is soft-deleted / unreadable by the actor — the chip is then
    // omitted entirely, never a 404/403 for the board itself; the
    // `board.event_link` kw-l key labels it).
    string? EventId = null,
    string? EventTitle = null,
    string? EventLinkPath = null,
    // ADR 0115 D3 (M14 interlock carried to the board surface) — the
    // **event picker** on the board detail (the <c>set-event</c> lane's
    // affordance; the <c>POST /projects/boards/{id}/set-event</c> form).
    // <see cref="BoardEventPicker"/> carries the actor's visible events + the
    // board's current selection. `null` = the actor has no visible events —
    // the picker card hides (the ADR 0086 D9 <c>Projects.Count &gt; 0</c>
    // hide rule; the picker is a display surface, never a gate, C-M14·4).
    BoardEventPicker? EventPicker = null,
    // ADR 0086 D9 — the board-head ⋮ menu's **project picker** options
    // (the <c>SeedProjectPickerAsync</c> seed) for the "Add to Project…"
    // modal — a **display** surface, never a gate (C-PL·3). Empty ⇒ the
    // item and the modal hide (the BoardEdit F10 rule).
    IReadOnlyList<(string Id, string Name)>? Projects = null,
    // ADR 0088 — the board's user-added translations (the ADR 0027 chip-swap +
    // ADR 0049 default-visible-variant + ADR 0022 add-form shape; the
    // <see cref="Kumunita.Core.Projects.BoardTranslation"/> rows), the
    // enabled-catalog language set the chips / add-form render from, the
    // display pin (creator ∪ Translator ∪ GlobalAdmin — the real gate is the
    // server-side re-check in the write lanes), and the authored-in language
    // code.
    IReadOnlyList<Kumunita.Core.Projects.BoardTranslation>? Translations = null,
    IReadOnlyList<LanguageOption>? Languages = null,
    bool CanTranslate = false,
    string OriginalLanguageCode = "",
    // ADR 0044 / 0147 — the board's tags, resolved to display names in the
    // viewer's language (the <see cref="Posts.PostDetailViewModel.Tags"/>
    // shape). A "read, not a decision" surface: the board's single Read
    // decision already ran; a dangling TagId simply drops (renders as
    // nothing, not a 404). Empty = no chips.
    IReadOnlyList<(string Slug, string DisplayedName)>? Tags = null,
    // ADR 0195 — the card click / "Edit" modal surface: the per-card prefill
    // (each visible card's stored values, keyed by the card's TodoId) + the
    // board-level picker seed (the option lists shared by every card's
    // modal). A "read, not a decision" surface (C-M5·3 — the card's own
    // Read decision already ran in GetBoardAsync); the standing write gate
    // (creator ∪ assignee ∪ GlobalAdmin) is the service's on the
    // POST /projects/todos/{id} lane.
    IReadOnlyDictionary<string, CardEditPrefill>? CardEditPrefills = null,
    CardEditPicker? CardEditPicker = null,
    // ADR 0285 D6 — the list view (?view=list): the same lanes + cards
    // rendered as rows grouped under lane headings (read-only). A display
    // selector only, never an access input.
    bool ListView = false);

/// <summary>
/// The model the <c>Views/Projects/_BoardTranslationModals</c> partial
/// renders (IMPROVE-CODE C11 — extracted from <c>BoardDetail.cshtml</c>).
/// Carries the view-local resolution the board's translation add / edit
/// modals needed (the <c>CanTranslate</c> gate, the board id + title, the
/// <c>LangName</c> resolver, the a11y <c>AriaClose</c>) so the partial is
/// self-contained and the parent view no longer inlines the ~118-line block.
/// Mirrors the to-do / project translation lanes (ADR 0082 / 0088) — the only
/// difference is the <c>BoardTranslation</c> row type + the board's own
/// translation routes.
/// </summary>
public sealed record BoardTranslationModalsModel(
    bool CanTranslate,
    string BoardId,
    string BoardTitle,
    IReadOnlyList<Kumunita.Core.Projects.BoardTranslation>? Translations,
    IReadOnlyList<LanguageOption>? Languages,
    string AriaClose,
    Func<string, string> LangName);

/// <summary>
/// The model the <c>Views/Projects/_BoardLinkModals</c> partial renders
/// (IMPROVE-CODE C11 — extracted from <c>BoardDetail.cshtml</c>). Carries the
/// board's <c>ProjectId</c> / <c>Projects</c> picker options (the ADR 0086 D9
/// "Add to Project…" modal) + the <see cref="BoardEventPicker"/> (the ADR
/// 0115 D3 "Link to event…" modal) + the a11y <c>AriaClose</c>, so the partial
/// is self-contained and the parent view no longer inlines the ~105-line
/// modal pair. Both are display surfaces (never gates); the service's write
/// re-check is the authority.
/// </summary>
public sealed record BoardLinkModalsModel(
    string BoardId,
    string? ProjectId,
    IReadOnlyList<(string Id, string Name)>? Projects,
    BoardEventPicker? EventPicker,
    string AriaClose);

/// <summary>
/// The model the <c>Views/Boards/_BoardLanes</c> partial renders
/// (IMPROVE-CODE C11 — extracted from <c>BoardDetail.cshtml</c>). Carries the
/// board's lanes + the view-local resolution the Kanban lane surface needed:
/// the <c>BoardId</c> the lane routes POST to, the <c>CanEdit</c> gate, the
/// *other* boards (the copy-to / move-to picker source, a read-only display
/// convenience — never a gate) projected to the <c>(Id, Title)</c> pairs the
/// picker renders (so the model carries no <c>KanbanBoard</c> domain type),
/// the ADR 0072 add-to-do / add-lane placeholders, and the a11y strings. The
/// status glyph / label-key mapping is the shared <c>BoardCardStatuses</c>
/// helper (available to the partial directly). The per-card prefill is
/// threaded through <c>BoardCardModel</c>.
/// </summary>
public sealed record BoardLanesModel(
    string BoardId,
    BoardRow Board,
    bool CanEdit,
    IReadOnlyList<LaneDetailRow> Lanes,
    IReadOnlyList<(string Id, string Title)> OtherBoards,
    string AddTodoPlaceholder,
    string AddLanePlaceholder,
    string AriaClose,
    string AriaActionsFor,
    string AriaSetLimit);

/// <summary>
/// The **event picker** affordance on the board detail (ADR 0115 D3, the M14
/// interlock carried to the board surface — the <c>set-event</c> lane's UI).
/// Carries the actor's visible events (<see cref="Options"/>) + the board's
/// current selection (<see cref="CurrentEventId"/>).
/// <para>
/// **<see cref="Options"/>** is the actor's visible events — the **frozen**
/// <see cref="Kumunita.Core.Events.IEventService.ListMineAsync"/> (the
/// actor's own events, authored ∪ RSVPed — the ADR 0065 posture), **capped
/// at 25** for the <c>&lt;select&gt;</c> (a display cap, never a gate —
/// C-M14·4). **<see cref="CurrentEventId"/>** is the board's stored
/// <see cref="Kumunita.Core.Projects.KanbanBoard.EventId"/> (the <c>&lt;
/// select&gt;</c> prefill — the association the lane is editing). An empty
/// <see cref="Options"/> list hides the picker card in the view (a picker
/// with no options is a noise surface, not a control — the ADR 0086 D9
/// hide rule).
/// </para>
/// </summary>
public sealed record BoardEventPicker(
    IReadOnlyList<(string Id, string Name)> Options,
    string? CurrentEventId = null);

/// <summary>
/// The **board compose** form model (the <c>GET /projects/boards/new</c> +
/// <c>POST /projects/boards</c> lanes — the M4 <c>EventEditorModel</c> /
/// U07 <c>TodoEditorModel</c> shape, U08 deliverable 2).
/// <para>
/// **Field set** (each reuses an existing mechanism — the design doc
/// §2.3 provenance):
/// <list type="bullet">
/// <item><see cref="Title"/> — required (the board label — the adapter
/// <c>Name</c>).</item>
/// <item><see cref="Description"/> — optional Markdown (a board is usable
/// title-only; the one <c>MarkdownRenderer</c> / <c>bindRichEditor</c>,
/// ADR 0025 / 0031).</item>
/// <item><see cref="ComponentId"/> — a feed organizer (C-M3·2: a filter,
/// never a gate).</item>
/// <item><see cref="Audience"/> — the M2 reusable
/// <see cref="AudienceEditorModel"/> (the single-source pin;
/// <see cref="AudienceEditorModel.BuildAudience()"/> is the one
/// deserialization site; ADR 0001-B) — the **sole** access boundary on the
/// form.</item>
/// <item><see cref="LanguageCode"/> — the authored-in tag (ADR 0018); empty
/// is materialized from the instance default server-side at write time.</item>
/// <item><see cref="Lanes"/> — the board's initial lanes (the
/// <see cref="Kumunita.Core.Projects.CreateBoardRequest.Lanes"/> shape —
/// the §2.3 pin); each <see cref="LaneEditorModel"/> is the input to the
/// F4 / F5 / F6 FACES the service's reorder + move lanes read (the lane's
/// <c>Status</c> / <c>MaxItems</c>).</item>
/// </list>
/// </para>
/// </summary>
public sealed class BoardEditorModel
{
    /// <summary>The board's display label (the feed's title — the
    /// <see cref="KanbanBoard.Title"/> row). Required.</summary>
    [Required(ErrorMessage = "A title is required.")]
    public string? Title { get; set; }

    /// <summary>The board's optional rich description (Markdown — the one
    /// <see cref="Kumunita.Web.Security.MarkdownRenderer"/>, edited by the
    /// one <c>bindRichEditor</c>; a board is usable title-only).</summary>
    public string? Description { get; set; }

    /// <summary>The feed organizer (a <c>Component</c> id) — a
    /// <b>filter, never a gate</b> (C-M3·2).</summary>
    public string? ComponentId { get; set; }

    /// <summary>The board's **audience** editor — the M2 reusable
    /// <see cref="AudienceEditorModel"/> (the single-source pin; the
    /// **sole** access boundary on the form — the <see
    /// cref="ComponentId"/> is a filter, never a gate).</summary>
    public AudienceEditorModel Audience { get; set; } = new();

    /// <summary>The authored-in language (ADR 0018) — empty/unset is
    /// materialized from the instance default server-side at write time.</summary>
    public string? LanguageCode { get; set; }

    /// <summary>The board's initial **lanes** (the
    /// <see cref="Kumunita.Core.Projects.CreateBoardRequest.Lanes"/> shape —
    /// the §2.3 pin). Ordered by <see cref="LaneEditorModel.Order"/>
    /// ascending (0-based); a lane's <c>Status</c> / <c>MaxItems</c> are the
    /// input to the F4 / F5 / F6 FACES the service's reorder + move lanes
    /// read.</summary>
    public List<LaneEditorModel> Lanes { get; set; } = [];

    /// <summary>The composer's language *picker* options — the instance's
    /// **enabled** catalog, ordered by <c>SortOrder</c> (the
    /// <c>SeedLanguagePickerAsync</c> seed). <b>[BindNever]</b> — the form
    /// POSTs a <see cref="LanguageCode"/>, not a catalog-list shape.</summary>
    [BindNever]
    public IReadOnlyList<(string Code, string NativeName)> Languages { get; set; } = [];

    /// <summary>The composer's component *picker* options — the enabled
    /// <c>Component</c> set (the <c>SeedComponentPickerAsync</c> seed).
    /// <b>[BindNever]</b> — the form POSTs a <see cref="ComponentId"/>.</summary>
    [BindNever]
    public IReadOnlyList<(string Id, string Name)> Components { get; set; } = [];

    /// <summary>The board's **project association** (ADR 0086 D4 / D9) —
    /// the <see cref="KanbanBoard.ProjectId"/>: a feed filter, never a gate
    /// (C-PL·3). Bound from the <c>name="ProjectId"</c> picker on the new-form
    /// lane; optional — a board is usable project-less. The U04
    /// <c>SetBoardProjectAsync</c> seam is the enforcement.</summary>
    public string? ProjectId { get; set; }

    /// <summary>The composer's **project picker** options — the actor's
    /// readable, non-deleted <see cref="Kumunita.Core.Projects.Project"/> set
    /// (the <c>SeedProjectPickerAsync</c> seed). A **display** surface, never
    /// a gate (C-PL·3). <b>[BindNever]</b> — the form POSTs a
    /// <see cref="ProjectId"/>.</summary>
    [BindNever]
    public IReadOnlyList<(string Id, string Name)> Projects { get; set; } = [];

    /// <summary>The composer's **tag** input (ADR 0044 / 0147) — a
    /// <see cref="string"/> form field (JSON array of labels or a CSV
    /// fallback), parsed server-side by <see
    /// cref="Kumunita.Web.Security.TagSlugParser.Parse"/> (the M4 idiom — the
    /// client never posts a structured shape).</summary>
    public string? TagIds { get; set; }

    /// <summary>The board's **current** tag slugs (the create/edit lane's
    /// <c>tag-suggest.ts</c> <c>data-tag-suggest-initial</c> prefill).
    /// <b>[BindNever]</b> — the form POSTs a <see cref="TagIds"/> string,
    /// not a slug list. Seeded server-side from the stored board's
    /// <c>TagIds</c> → <c>Tag</c> slugs (the
    /// <see cref="Posts.PostsController"/>
    /// <c>SeedExistingTagSlugsAsync</c> shape).</summary>
    [BindNever]
    public IReadOnlyList<string> ExistingTagSlugs { get; set; } = [];

    /// <summary>
    /// true when the model is well-formed for a round-trip. <see
    /// cref="Title"/> is required (a board with no title is a malformed
    /// shape, not a silent blank row); <see cref="Audience"/> is well-formed
    /// (the editor's <see cref="AudienceEditorModel.IsValid"/> — a missing
    /// mode is a malformed post, not a silent default — C1).
    /// </summary>
    public bool IsValid
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Title))
                return false;
            if (Audience is null || !Audience.IsValid)
                return false;
            return true;
        }
    }
}

/// <summary>
/// The **board edit** form model (the <c>GET /projects/boards/{id}/edit</c>
/// + <c>POST /projects/boards/{id}</c> lanes — ADR 0070, amended by ADR
/// 0098). A **full update** of the board's <see cref="Title"/> (required) +
/// optional <see cref="Description"/> Markdown (a blank description clears
/// it to <c>null</c>) + the board's <see cref="Audience"/> editor (ADR
/// 0098 — the stored audience prefills it; the posted editor is the
/// actor's complete choice, written verbatim). The board's standing,
/// component, and language remain creation-time choices — **not** editable
/// here (ADR 0070).
/// </summary>
public sealed class BoardUpdateModel
{
    /// <summary>The board's display label (the feed's title — the
    /// <see cref="KanbanBoard.Title"/> row). Required.</summary>
    [Required(ErrorMessage = "A title is required.")]
    public string? Title { get; set; }

    /// <summary>The board's optional rich description (Markdown — the one
    /// <see cref="Kumunita.Web.Security.MarkdownRenderer"/>, edited by the
    /// one <c>bindRichEditor</c>; a blank value clears it).</summary>
    public string? Description { get; set; }

    /// <summary>The board's **audience** editor (ADR 0098) — the M2
    /// reusable <see cref="AudienceEditorModel"/> (the single-source pin).
    /// Prefilled from the stored <see cref="KanbanBoard.Audience"/>; the
    /// posted editor is the actor's complete choice (a non-null value
    /// written verbatim, ADR 0001-B).</summary>
    public AudienceEditorModel Audience { get; set; } = new();

    /// <summary>The board's **project association** (ADR 0086 D4 / D9) —
    /// the <see cref="KanbanBoard.ProjectId"/>: a feed filter, never a gate
    /// (C-PL·3). Prefills the standalone set-project form's select; the U04
    /// <c>SetBoardProjectAsync</c> seam is the enforcement.</summary>
    public string? ProjectId { get; set; }

    /// <summary>The edit form's **project picker** options — the actor's
    /// readable, non-deleted <see cref="Kumunita.Core.Projects.Project"/> set
    /// (the <c>SeedProjectPickerAsync</c> seed). A **display** surface, never
    /// a gate (C-PL·3). <b>[BindNever]</b> — the form POSTs a
    /// <see cref="ProjectId"/>.</summary>
    [BindNever]
    public IReadOnlyList<(string Id, string Name)> Projects { get; set; } = [];

    /// <summary>The edit form's **tag** input (ADR 0044 / 0147) — a
    /// <see cref="string"/> form field (JSON array of labels or a CSV
    /// fallback), parsed server-side by <see
    /// cref="Kumunita.Web.Security.TagSlugParser.Parse"/> (the M4 idiom — the
    /// client never posts a structured shape).</summary>
    public string? TagIds { get; set; }

    /// <summary>The board's **current** tag slugs (the edit lane's
    /// <c>tag-suggest.ts</c> <c>data-tag-suggest-initial</c> prefill).
    /// <b>[BindNever]</b> — the form POSTs a <see cref="TagIds"/> string,
    /// not a slug list. Seeded server-side from the stored board's
    /// <c>TagIds</c> → <c>Tag</c> slugs (the
    /// <see cref="Posts.PostsController"/>
    /// <c>SeedExistingTagSlugsAsync</c> shape).</summary>
    [BindNever]
    public IReadOnlyList<string> ExistingTagSlugs { get; set; } = [];

    /// <summary>true when the model is well-formed for a round-trip.
    /// <see cref="Title"/> is required (a board with no title is a
    /// malformed shape, not a silent blank row); <see cref="Audience"/> is
    /// well-formed (the editor's <see cref="AudienceEditorModel.IsValid"/>
    /// — a missing mode is a malformed post, not a silent default — C1).</summary>
    public bool IsValid
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Title))
                return false;
            if (Audience is null || !Audience.IsValid)
                return false;
            return true;
        }
    }
}

/// <summary>
/// The **lane editor** form model (the <c>POST
/// /projects/boards/{id}/lanes/{laneId}</c> lane-update lane + the
/// <see cref="BoardEditorModel.Lanes"/> entries on the create lane — the
/// <see cref="Kumunita.Core.Projects.UpdateLaneRequest"/> /
/// <see cref="Kumunita.Core.Projects.CreateLaneRequest"/> shape, the §2.3
/// pin). The lane's <c>Status</c> / <c>MaxItems</c> are the **input** to the
/// F4 / F5 / F6 FACES the service's reorder + move lanes read — a string
/// state label (C-M5·4, not an enum) + an advisory capacity (C-M5·5,
/// <c>null</c> = no limit).
/// </summary>
public sealed class LaneEditorModel
{
    /// <summary>The lane's display label (the lane's title — the
    /// <see cref="KanbanLane.Title"/> row). Required on the create lane.</summary>
    [Required(ErrorMessage = "A lane title is required.")]
    public string? Title { get; set; }

    /// <summary>The status the lane **imparts** on a to-do moved into it
    /// (C-M5·4 — a string, not an enum; empty/unset = imparts none).</summary>
    public string? Status { get; set; }

    /// <summary>The lane's **advisory** capacity (C-M5·5 — the number of
    /// cards a lane may hold; empty/unset = no limit; refused not dropped
    /// by the service's move + copy lanes).</summary>
    public int? MaxItems { get; set; }

    /// <summary>The lane's 0-based position within the board (the column
    /// order — the <see cref="KanbanLane.Order"/> row).</summary>
    public int? Order { get; set; }
}

/// <summary>
/// The per-card prefill for the board card's <b>edit modal</b> (ADR 0195 —
/// the card click / "Edit" dropdown item opens the to-do's full edit form
/// as a Bootstrap modal on the board page, instead of navigating to
/// <c>GET /projects/todos/{id}/edit</c>).
/// <para>
/// One instance per visible card, keyed by the card's <see cref="TodoCardRow.TodoId"/>
/// in <see cref="BoardDetailViewModel.CardEditPrefills"/>. It carries only the
/// **values** the modal's form fields prefill with — the to-do's stored Title /
/// Body / Status / AssigneeId / ParentId / BlockedByTodoId / StartAt / DueAt
/// (converted to the actor's effective wall-clock zone, the
/// <see cref="Kumunita.Web.Controllers.ProjectsController"/>
/// <c>TodoEditGet</c> idiom) / ComponentId / LanguageCode + the current tag
/// **slugs** (the <c>data-tag-suggest-initial</c> prefill shape).
/// </para>
/// <para>
/// The **picker option lists** (parent / blocker / community / language /
/// grant-picker users+groups) are the same for every card on a board — they
/// are the board-level <see cref="BoardDetailViewModel.CardEditPicker"/> seed
/// (seeded once, not per card). The standing decision (creator ∪ assignee ∪
/// GlobalAdmin) is the service's on the <c>POST /projects/todos/{id}</c>
/// write lane — the prefill is a read surface, never a gate (C3: the read
/// already ran in <c>GetBoardAsync</c>'s two-level decision, C-M5·3).
/// </para>
/// </summary>
public sealed record CardEditPrefill(
    string TodoId,
    string Title,
    string? Body,
    string? Status,
    string? AssigneeId,
    string? ParentId,
    string? BlockedByTodoId,
    // ADR 0079 / ADR 0019 — the optional dates as wall-clock instants in the
    // actor's effective zone (the <c>TodoEditGet</c> idiom: the browser's
    // <c>datetime-local</c> posts a wall-clock string with no offset; a blank
    // field on POST is the clear intent — the <c>UpdateTodoRequest</c>
    // partial-update shape). `null` = no date.
    DateTimeOffset? StartAt,
    DateTimeOffset? DueAt,
    string? ComponentId,
    string LanguageCode,
    // ADR 0044 / 0147 — the to-do's **current** tag slugs (the
    // <c>tag-suggest.ts</c> <c>data-tag-suggest-initial</c> prefill — each
    // removable; re-saving with fewer chips detaches). A display affordance,
    // never a gate.
    IReadOnlyList<string> TagSlugs);

/// <summary>
/// The board card edit modal's **shared** picker seed (ADR 0195) — the option
/// lists every card's edit modal reads (the same options for every card on a
/// board, seeded once on the <c>GET /projects/boards/{id}</c> action).
/// <para>
/// **<see cref="ParentOptions"/>** — the actor's **visible** top-level to-dos
/// (the <see cref="Kumunita.Web.Controllers.ProjectsController"/>
/// <c>ReSeedParentOptionsAsync</c> shape: a subtask is a full to-do, and
/// picking a parent never mutates the parent — C-M5·7).
/// **<see cref="BlockerOptions"/>** — the actor's **readable, non-deleted**
/// to-dos (the ADR 0087 C-TBD·4 display surface; the cycle guard is the
/// service's, C-TBD·3).
/// **<see cref="Components"/>** — the instance's enabled components (the
/// feed-organizer picker, C-M3·2: a filter, never a gate).
/// **<see cref="Languages"/>** — the instance's enabled language catalog
/// (ADR 0018).
/// **<see cref="GrantUsers"/> / <see cref="GrantGroups"/>** — the
/// grant-picker option lists for the modal's audience editor (the
/// <c>_GrantPickers</c> shape; the hidden <c>Audience.Grants</c> textarea is
/// the only form-bound grant field — the single-source pin).
/// </para>
/// All display surfaces, never a gate (C3 — the standing decision is the
/// service's on the write lane).
/// </summary>
public sealed record CardEditPicker(
    IReadOnlyList<(string Id, string Title)> ParentOptions,
    IReadOnlyList<(string Id, string Title)> BlockerOptions,
    IReadOnlyList<(string Id, string Name)> Components,
    IReadOnlyList<(string Code, string NativeName)> Languages,
    IReadOnlyList<GrantOption> GrantUsers,
    IReadOnlyList<GrantOption> GrantGroups);

/// <summary>
/// The <c>_BoardCardEditModal</c> partial's model (ADR 0195): the shared
/// picker seed every card's edit modal reads (the <see cref="CardEditPicker"/>
/// — parent / blocker / community / language / grant-picker option lists).
/// <para>
/// Rendered ONCE per board page (not per card): the partial's audience
/// editor (the <c>_GrantPickers</c> partial, a single-instance editor keyed
/// on <c>EditorName</c>) + the rich editor + the tag-suggest input are
/// single-instance surfaces that the client populates per card from the
/// <c>card-edit-prefills</c> JSON data block before opening the modal.
/// </para>
/// </summary>
public sealed record BoardCardEditModalModel(
    CardEditPicker Picker);
