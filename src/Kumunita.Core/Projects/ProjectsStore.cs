using Kumunita.Core.Authorization;
using Kumunita.Core.Identity;
using Kumunita.Core.Localization;
using Kumunita.Core.Notifications;
using Kumunita.Core.Query;
using Kumunita.Core.Tags;
using Kumunita.Core.UserInfo;
using Marten;
using System.Linq.Expressions;

namespace Kumunita.Core.Projects;

/// <summary>
/// Shared base for the Projects module service cluster (C08, ADR 0287).
/// Holds the cross-aggregate helpers used by two or more of the sibling services
/// (<see cref="ProjectService"/>, <see cref="BoardService"/>, <see cref="TodoService"/>):
/// <c>PageSize</c>, <c>ProjectsTranslateContentOrBody</c>, <c>OrderByProjectSort</c>,
/// <c>ResolveLanguageCodeAsync</c>, and the four <c>Check*Standing</c> forwarders
/// (C04 *Policy delegates). Each helper satisfies the part-vs-whole test
/// (>= 2 callers across sibling impls). The service-specific helpers and the
/// translation lanes stay in each concrete class.
/// </summary>
public abstract class ProjectsStore
{
    protected readonly IDocumentStore _store;
    protected readonly IAuthorizationService _authorization;
    protected readonly IUserInfoService _userInfo;
    protected readonly INotificationEmitter? _notifications;
    protected readonly ITranslationProvider? _translator;
    protected readonly ILocalizationService? _localization;
    protected readonly ITagService? _tags;
    protected readonly Kumunita.Core.Mentions.IMentionService? _mentions;

    // ADR 0308 D4 / D9 — the request-scoped acting-as marker seam. **Optional**
    // (nullable default, the same CS1736 shape as `_mentions`) so the existing
    // test call sites that construct the Projects cluster services positionally
    // keep compiling unchanged — with no marker the helper is themself and
    // `ActedById` stays null (the thin-token default, ADR 0308 D9). The DI
    // registration passes the live `IActingAsContext`.
    private readonly IActingAsContext? _actingAs;

    // ADR 0308 D4 (the fix round) — the shared acting-as authorship seam.
    // The Projects-family write lanes resolve the acting-as author pair through
    // it instead of the deleted protected `ResolveActedById` copy: while acting
    // it stores the FD2 pair (`AuthorId` = the managed account, `ActedById` =
    // the helper) and re-checks the live grant's scope per call (invariant
    // C-4) — an action the grant does not carry refuses at the write seam.
    // **Optional** (nullable default, the same CS1736 shape as `_actingAs`) so
    // the existing test call sites that construct the Projects cluster services
    // positionally keep compiling unchanged; when absent the lanes fall back to
    // the marker seam's posture (no marker ⇒ `(actor, null)`). The DI
    // registration passes the live scoped instance.
    private readonly IActingAuthorship? _actingAuthorship;

    protected const int PageSize = 30;
    protected const string TargetKindTodo = "todo";
    protected const string TargetKindBoard = "board";
    protected const string TargetKindGoal = "goal";
    protected const string TargetKindProject = "project";

    protected ProjectsStore(
        IDocumentStore store, IAuthorizationService authorization, IUserInfoService userInfo,
        INotificationEmitter? notifications = null, ITranslationProvider? translator = null,
        ILocalizationService? localization = null, ITagService? tags = null,
        Kumunita.Core.Mentions.IMentionService? mentions = null,
        IActingAsContext? actingAs = null,
        IActingAuthorship? actingAuthorship = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
        _userInfo = userInfo ?? throw new ArgumentNullException(nameof(userInfo));
        _notifications = notifications;
        _translator = translator;
        _localization = localization;
        _tags = tags;
        _mentions = mentions;
        _actingAs = actingAs;
        _actingAuthorship = actingAuthorship;
    }

    /// <summary>
    /// ADR 0308 D4 (the fix round) — resolves the acting-as author pair for a
    /// Projects-family write lane, through the shared
    /// <see cref="IActingAuthorship"/> seam when one is available: not acting
    /// ⇒ <c>(actor, null)</c>; acting + in scope ⇒ <c>(managed, helper)</c>
    /// (the FD2 shape — the managed account is the author, the helper is
    /// recorded as having acted); acting + out of scope ⇒ the seam throws
    /// <see cref="UnauthorizedAccessException"/> (+ writes the refusal audit
    /// row) — the lane never swallows it. The seam re-checks the live grant's
    /// scope per call (invariant C-4), it never trusts an earlier gate's
    /// decision. When no seam was supplied (the legacy positional construction),
    /// the pair falls back to the marker-only posture: <c>AuthorId</c> = the
    /// actor, <c>ActedById</c> = the managed account the marker names (the
    /// pre-fix shape, kept only for the no-seam call sites that compile
    /// unchanged).
    /// </summary>
    protected async Task<IActingAuthorship.AuthorPair> ResolveAuthorPairAsync(string actorId, string actionId, CancellationToken ct)
    {
        if (_actingAuthorship is not null)
            return await _actingAuthorship.ResolveAsync(actorId, actionId, ct).ConfigureAwait(false);

        return new IActingAuthorship.AuthorPair(actorId, ResolveActedByIdFallback(actorId));
    }

    /// <summary>
    /// The editor for an author-only edit/delete decision (G07e, GD1/GD2),
    /// resolved through the shared <see cref="IActingAuthorship"/> seam when
    /// one is available: not acting ⇒ the actor themself (no audit row);
    /// acting + in scope ⇒ the **managed account** (the seam writes the one
    /// <c>delegation.edit</c> Allow row); acting + out of scope ⇒ the seam
    /// throws (<see cref="UnauthorizedAccessException"/> + the refusal row).
    /// The lane keeps the author comparison **inline**
    /// (<c>string.Equals(doc.AuthorId, editor, Ordinal)</c>) so the
    /// decision-free-read gate still sees the decision in the method body.
    /// Replaces the deleted plain-identity <c>IsAuthorAsync</c> wrapper (G07a
    /// deleted the seam's copy; G07e deletes the base's).
    /// </summary>
    protected Task<string> ResolveEditorAsync(string actorId, string actionId, string targetId)
        => _actingAuthorship is not null
            ? _actingAuthorship.ResolveEditorAsync(actorId, actionId, targetId)
            : Task.FromResult(actorId);

    /// <summary>
    /// The no-seam fallback for the acting-as <c>ActedById</c> (legacy
    /// positional construction only — the DI registration always supplies the
    /// shared seam): the managed account the marker names, <c>null</c> when
    /// there is no marker or the marker names the actor itself (the thin-token
    /// default, ADR 0308 D9). This is the pre-fix shape kept only so the
    /// existing test call sites that construct the Projects cluster services
    /// positionally keep compiling and behaving; the seam owns the pair shape
    /// for every DI-wired lane.
    /// </summary>
    private string? ResolveActedByIdFallback(string actorId)
    {
        var actingAsOwnerId = _actingAs?.ActingAsOwnerId;
        if (string.IsNullOrWhiteSpace(actingAsOwnerId)
            || string.Equals(actingAsOwnerId, actorId, StringComparison.Ordinal))
            return null;
        return actingAsOwnerId;
    }

    protected static void ProjectsTranslateContentOrBody(string? title, string? body)
    {
        if (string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(body))
            throw new ArgumentException("A translation requires a title or a body.", nameof(title));
    }

    protected static IQueryable<T> OrderByProjectSort<T, TCreated, TModified>(
        IQueryable<T> q, SortSpec? sort,
        Expression<Func<T, TCreated>> created, Expression<Func<T, TModified>> modified,
        Expression<Func<T, string>> title, Expression<Func<T, string>> id)
    {
        if (sort is null)
            return q.OrderByDescending(created); // ← the pinned line, verbatim (C-SORT·2)

        // C-SORT·5 — the .ThenBy(x => x.Id) tie-breaker on every non-null sort
        // path (U2 §2.2 rows 8–10: created direct, modified nullable→bare —
        // the ?? MinValue sentinel is a Marten 9.31.2 drift, see the
        // doc-comment above —, title non-null with OrdinalIgnoreCase).
        return sort.Key switch
        {
            "created" => sort.Descending
                ? Queryable.ThenBy(q.OrderByDescending(created), id)
                : Queryable.ThenBy(q.OrderBy(created), id),
            "modified" => sort.Descending
                ? Queryable.ThenBy(q.OrderByDescending(modified), id)
                : Queryable.ThenBy(q.OrderBy(modified), id),
            "title" => sort.Descending
                ? Queryable.ThenBy(q.OrderByDescending(title, StringComparer.OrdinalIgnoreCase), id)
                : Queryable.ThenBy(q.OrderBy(title, StringComparer.OrdinalIgnoreCase), id),
            _ => Queryable.ThenBy(q.OrderByDescending(created), id), // C-SORT·1 — unreachable (Parse already fell back); the default is pinned anyway
        };
    }

    protected async Task<string> ResolveLanguageCodeAsync(string? languageCode, IDocumentSession session, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(languageCode))
            return languageCode;

        var settings = await session.LoadAsync<LocaleSettings>(LocaleSettings.SingletonId, ct).ConfigureAwait(false);
        if (settings is not null && !string.IsNullOrWhiteSpace(settings.DefaultLanguageCode))
            return settings.DefaultLanguageCode;

        return "en";
    }

    /// <summary>
    /// The **to-do** mutation standing (design doc §2.5, C-M5·6) — a thin
    /// forwarder to <see cref="TodoStandingPolicy.CheckTodo"/> (C04):
    /// creator (<c>Owner</c>) ∪ assignee (ADR 0067) ∪ GlobalAdmin (ADR 0017).
    /// A null to-do is a <see cref="KeyNotFoundException"/> (the Web 404); a
    /// denied actor is an <see cref="UnauthorizedAccessException"/> (the Web
    /// 403). The rule and throws live on the policy — byte-identical.
    /// </summary>
    public static void CheckTodoStanding(string actorId, IReadOnlySet<string> actorRoles, TodoItem? todo)
        => TodoStandingPolicy.CheckTodo(actorId, actorRoles, todo);

    /// <summary>
    /// The **board / lane** mutation standing (design doc §2.5, C-M5·6) — a
    /// thin forwarder to <see cref="BoardStandingPolicy.CheckBoard"/> (C04):
    /// creator (<c>Owner</c>) ∪ GlobalAdmin (ADR 0017); the assignee branch
    /// does not apply to a board or a lane. A null board is a
    /// <see cref="KeyNotFoundException"/> (the Web 404); a denied actor is an
    /// <see cref="UnauthorizedAccessException"/> (the Web 403). The rule and
    /// throws live on the policy — byte-identical.
    /// </summary>
    public static void CheckBoardStanding(string actorId, IReadOnlySet<string> actorRoles, KanbanBoard? board)
        => BoardStandingPolicy.CheckBoard(actorId, actorRoles, board);

    /// <summary>
    /// The **goal** mutation standing (ADR 0086 / design doc §9.3, C-PL·2) —
    /// a thin forwarder to <see cref="GoalStandingPolicy.CheckGoal"/>
    /// (C04): creator (<c>Owner</c>) ∪ GlobalAdmin (ADR 0017); the assignee
    /// branch does not apply to a goal. A null goal is a
    /// <see cref="KeyNotFoundException"/> (the Web 404); a denied actor is an
    /// <see cref="UnauthorizedAccessException"/> (the Web 403). The rule and
    /// throws live on the policy — byte-identical.
    /// </summary>
    public static void CheckGoalStanding(string actorId, IReadOnlySet<string> actorRoles, ProjectGoal? goal)
        => GoalStandingPolicy.CheckGoal(actorId, actorRoles, goal);

    /// <summary>
    /// The **project** mutation standing (ADR 0086 / design doc §9.3, C-PL·2)
    /// — a thin forwarder to <see cref="ProjectStandingPolicy.CheckProject"/>
    /// (C04): creator (<c>Owner</c>) ∪ GlobalAdmin (ADR 0017); the assignee
    /// branch does not apply to a project. A null project is a
    /// <see cref="KeyNotFoundException"/> (the Web 404); a denied actor is an
    /// <see cref="UnauthorizedAccessException"/> (the Web 403). The rule and
    /// throws live on the policy — byte-identical.
    /// </summary>
    public static void CheckProjectStanding(string actorId, IReadOnlySet<string> actorRoles, Project? project)
        => ProjectStandingPolicy.CheckProject(actorId, actorRoles, project);

}
