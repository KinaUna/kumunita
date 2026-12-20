using Kumunita.Core.Authorization;
using Kumunita.Core.Notifications;
using Kumunita.Core.Pages;
using Kumunita.Core.Projects;
using Kumunita.Core.UserInfo;
using Kumunita.Web.Models;
using Kumunita.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kumunita.Web.Controllers;

/// <summary>
/// The <c>/notifications</c> surface (M6 — the **shared awareness** arrow,
/// ADR 0076): the resident's **inbox** (the durable record — D5), the
/// **unread-count** poller endpoint (the layout bell's 30-second target,
/// D10), the **mark-all-read** state lane (D8), and the **preferences**
/// editor (D9). A *thin* HTTP layer (ADR 0006-D): routes + the auth-gate +
/// shape; the frozen <see cref="NotificationService"/> (U03 — the
/// **frozen** six-method surface, unit-series rule 4) is the single
/// decision path.
/// <list type="bullet">
/// <item><c>GET /notifications</c> — the inbox: the caller's most recent
/// <see cref="NotificationService.InboxCap"/> (50) rows, newest-first
/// (C-M6·8); a **personal read** (C-M6·3) — no
/// <c>IAuthorizationService</c> call, no audit row (F11).</item>
/// <item><c>GET /notifications/unread-count</c> — the poller endpoint:
/// <c>200</c> + JSON <c>{ "count": N }</c> (the 30-second bell poller's
/// call target, C-M6·10).</item>
/// <item><c>POST /notifications/mark-all-read</c> — the state lane: sets
/// <c>ReadAt = now</c> on **all** the caller's unread rows (one commit,
/// C-M6·8), then back to the inbox.</item>
/// <item><c>GET /notifications/preferences</c> — the preference read:
/// the thirteen <see cref="NotificationKinds.Known"/> toggles (ADR 0077
/// added the two admin-lane kinds; ADR 0083 added <c>group.added</c> /
/// <c>group.invite</c>), the lean-default (C-M6·9 — no
/// preference yet = all enabled).</item>
/// <item><c>POST /notifications/preferences</c> — the preference write
/// (the resident's own choice is the authority at emit time, C-M6·7),
/// then back to the inbox.</item>
/// </list>
/// <para>
/// **The auth-gate is the <c>[Authorize]</c> attribute** (the M4 / M5
/// controller precedent — the *identity* check); the actor id is minted
/// from the signed-in cookie via <see cref="KumunitaPrincipal.SubjectId"/>
/// (the thin-token rule). There is **no audience to evaluate** on any of
/// these lanes — the <c>RecipientId</c> *is* the whole access story
/// (C-M6·3), so no <c>IAuthorizationService</c> seam appears here at all
/// (C-M6·11 — no new seam, no re-derivation).
/// </para>
/// </summary>
[Authorize]
public sealed class NotificationsController(
    NotificationService notifications,
    IProjectService? projects = null,
    // C08 (ADR 0287) — the Projects split: the todo.assign enrichment reads the
    // to-do (ITodoService.GetTodoAsync) + its boards (IBoardService.
    // ListBoardsForTodoAsync). Added as optional ctor params (the CS1736 idiom);
    // DI supplies them, existing test sites keep compiling.
    ITodoService? todos = null,
    IBoardService? boards = null,
    // ADR 0084 — the subscriptions settings surface (the per-target list)
    // resolves display names for the resident's communities / groups / pages
    // through these seams. Optional so existing test-construction sites keep
    // compiling (the CS1736 idiom this repo uses for additive ctor params);
    // the subscriptions routes degrade to nameless rows when a seam is absent
    // (the name is a display gap, never a decision).
    IUserInfoService? userInfo = null,
    IProfileSettingsService? profileSettings = null,
    IGroupService? groupService = null,
    IPageService? pages = null,
    // ADR 0308 D9 — the per-request acting-as marker: while a helper acts
    // for a managed account, the inbox + mark-read lanes read the managed
    // account's rows (the signed-in subject is the fallback when no switch
    // is set). Optional (trailing, the CS1736 idiom) so existing
    // test-construction sites keep compiling; DI always supplies the live
    // scoped instance.
    IActingAsContext? actingAs = null) : Controller
{
    /// <summary>
    /// The subject the inbox / mark-read lanes read for: the managed
    /// account the acting-as marker names, or the signed-in subject when no
    /// switch is set (ADR 0308 D9 — the marker is per-request and validated
    /// against a live grant on every request; the cookie is never trusted
    /// as standing).
    /// </summary>
    private string? ReadSubjectId()
    {
        var ownerId = actingAs?.ActingAsOwnerId;
        return string.IsNullOrWhiteSpace(ownerId)
            ? KumunitaPrincipal.SubjectId(User)
            : ownerId;
    }

    /// <summary>
    /// <c>GET /notifications</c> — the inbox (design doc §6.4 route 1,
    /// F11): the caller's most recent 50 rows, newest-first (C-M6·8). A
    /// personal read — the <c>[Authorize]</c> gate + the actor being the
    /// recipient is the whole decision (C-M6·3); no audit row.
    /// </summary>
    [HttpGet("/notifications")]
    public async Task<IActionResult> Index()
    {
        var actorId = ReadSubjectId();
        if (string.IsNullOrEmpty(actorId))
            return NotFound();

        var rows = await notifications.ListInboxAsync(actorId);

        // todo.assign rows (the kind whose SourceId is a TodoItem.Id) are
        // enriched at **read time** with a structured card: the to-do's title
        // / body / status / start / due, the subtasks the actor may read
        // (via the existing access-filtered GetTodoAsync), and the boards the
        // actor may read on which the to-do sits (the new
        // ListBoardsForTodoAsync read lane — the "link(s) to the boards it
        // is associated with, *if the user has access to them*" surface,
        // ADR 0006-D: the access decision happens in Core, not here). A row
        // that cannot be enriched (the to-do was later deleted, or the actor
        // may not read it) degrades to the plain subject + body — the inbox
        // never 404s on an old notification (C-M6·3, personal read).
        var todoCards = new Dictionary<string, TodoCard>(StringComparer.Ordinal);
        if (projects is not null)
        {
            foreach (var row in rows)
            {
                if (row.Kind != NotificationKinds.TodoAssign || row.SourceId is null)
                    continue;

                try
                {
                    var detail = await todos!.GetTodoAsync(row.SourceId, actorId);
                    var linkedBoards = await boards!.ListBoardsForTodoAsync(row.SourceId, actorId);
                    todoCards[row.SourceId] = new TodoCard(detail.Todo, linkedBoards, detail.Subtasks);
                }
                catch (Exception ex) when (
                    ex is KeyNotFoundException or UnauthorizedAccessException)
                {
                    // The to-do no longer exists or the actor may no longer
                    // read it — leave the row to render as its plain subject
                    // + body rather than failing the whole inbox.
                }
            }
        }

        // Helper-copy rows (ADR 0308 — a row written for a helper of a
        // managed account's inbound notification carries OnBehalfOfId = the
        // managed account) are enriched at read time with that account's
        // display name, so the inbox can label them "for {name}" and offer
        // to switch to {name} (the read-time name-map precedent of the
        // todo.assign enrichment above). One profile read per distinct
        // managed account; a missing / blank profile contributes no entry
        // (the row renders without the label — never the subject id). A
        // read only — the switch itself re-validates the live grant.
        Dictionary<string, string>? onBehalfOfDisplayNames = null;
        if (userInfo is not null)
        {
            onBehalfOfDisplayNames = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var ownerId in rows.Select(r => r.OnBehalfOfId)
                         .Where(id => !string.IsNullOrWhiteSpace(id))
                         .Select(id => id!)
                         .Distinct())
            {
                var profile = await userInfo.GetProfileAsync(ownerId);
                if (!string.IsNullOrWhiteSpace(profile?.DisplayName))
                    onBehalfOfDisplayNames[ownerId] = profile.DisplayName.Trim();
            }
        }

        return View(new NotificationsInboxViewModel(rows, rows.Count, todoCards, onBehalfOfDisplayNames));
    }

    /// <summary>
    /// <c>GET /notifications/unread-count</c> — the layout bell's poller
    /// endpoint (design doc §6.4 route 2, C-M6·10): <c>200</c> +
    /// <c>application/json</c> <c>{ "count": N }</c> at the 30-second
    /// poll interval. A personal read — no audit row (C-M6·3, F11).
    /// </summary>
    [HttpGet("/notifications/unread-count")]
    public async Task<IActionResult> UnreadCount()
    {
        var actorId = ReadSubjectId();
        if (string.IsNullOrEmpty(actorId))
            return NotFound();

        var count = await notifications.CountUnreadAsync(actorId);
        return Json(new { count });
    }

    /// <summary>
    /// <c>POST /notifications/mark-all-read</c> — the state lane
    /// (design doc §6.4 route 3, C-M6·8): sets <c>ReadAt = now</c> on
    /// **all** the caller's unread rows in one commit (the frozen service
    /// owns the write — C-M6·11), then back to the inbox. A state lane,
    /// not a read — no audit row (C-M6·3).
    /// </summary>
    [HttpPost("/notifications/mark-all-read")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead()
    {
        var actorId = ReadSubjectId();
        if (string.IsNullOrEmpty(actorId))
            return NotFound();

        await notifications.MarkAllReadAsync(actorId);
        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// <c>POST /notifications/{id}/mark-read</c> (ADR 0096 — the
    /// single-row read lane): sets <c>ReadAt = now</c> on the **one**
    /// notification the caller owns (the frozen
    /// <see cref="NotificationService.MarkReadAsync"/> owns the write —
    /// the recipient-gated single row, C-M6·3; no audit row), then back to
    /// the inbox. A state lane, not a read — no audit row (C-M6·3, F11).
    /// </summary>
    [HttpPost("/notifications/{id}/mark-read")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(string id)
    {
        var actorId = ReadSubjectId();
        if (string.IsNullOrEmpty(actorId))
            return NotFound();

        await notifications.MarkReadAsync(actorId, id);
        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// <c>POST /notifications/{id}/mark-unread</c> (ADR 0096 — the
    /// single-row unread lane): clears <c>ReadAt</c> on the **one**
    /// notification the caller owns (the frozen
    /// <see cref="NotificationService.MarkUnreadAsync"/> owns the write —
    /// the recipient-gated single row, C-M6·3; no audit row), then back to
    /// the inbox. A state lane, not a read — no audit row (C-M6·3, F11).
    /// </summary>
    [HttpPost("/notifications/{id}/mark-unread")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkUnread(string id)
    {
        var actorId = ReadSubjectId();
        if (string.IsNullOrEmpty(actorId))
            return NotFound();

        await notifications.MarkUnreadAsync(actorId, id);
        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// <c>GET /notifications/preferences</c> — the preference read
    /// (design doc §6.4 route 4, C-M6·9): the eleven
    /// <see cref="NotificationKinds.Known"/> toggles (ADR 0077 adds the
    /// two admin-lane kinds); the lean-default — no stored preference yet
    /// = <c>KindsEnabled</c>
    /// <c>null</c> = all enabled (the service never throws for a missing
    /// preference row). A personal read — no audit row (C-M6·3).
    /// </summary>
    [HttpGet("/notifications/preferences")]
    public async Task<IActionResult> Preferences()
    {
        var actorId = KumunitaPrincipal.SubjectId(User);
        if (string.IsNullOrEmpty(actorId))
            return NotFound();

        var preference = await notifications.GetPreferencesAsync(actorId);
        return View(new NotificationPreferencesViewModel(
            preference.KindsEnabled,
            NotificationKinds.Known));
    }

    /// <summary>
    /// <c>POST /notifications/preferences</c> — the preference write
    /// (design doc §6.4 route 5, C-M6·9): upserts the caller's
    /// <see cref="NotificationPreference"/> with the bound toggle set
    /// (the resident's own choice is the authority at emit time, C-M6·7),
    /// then back to the inbox. A state lane — no audit row (C-M6·3).
    /// </summary>
    [HttpPost("/notifications/preferences")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SavePreferences(NotificationPreferencesViewModel model)
    {
        var actorId = KumunitaPrincipal.SubjectId(User);
        if (string.IsNullOrEmpty(actorId))
            return NotFound();

        // C-M6·2 (the closed kind vocabulary): a bound list containing a
        // kind outside <see cref="NotificationKinds.Known"/> is not a
        // legitimate toggle set — store the intersection (a client cannot
        // mint a kind string the code's emitters don't use). An empty or
        // absent list passes through as-is (empty = all disabled; the
        // lean-default <c>null</c> is what the *reader* synthesizes, not a
        // writable value).
        var submitted = model.KindsEnabled;
        var enabled = submitted is null
            ? null
            : submitted.Where(k => NotificationKinds.Known.Contains(k, StringComparer.Ordinal)).ToList();

        await notifications.SetPreferencesAsync(actorId, enabled);
        return RedirectToAction(nameof(Index));
    }

    // ── ADR 0084 — the per-target subscriptions settings surface ────────────

    /// <summary>
    /// The <c>"announcements"</c> target sentinel shared with the Core
    /// emitters (<see cref="Kumunita.Core.Announcements.AnnouncementService"/>'s
    /// flat/public announcement lane): a flat/public announcement has no
    /// community to key the subscription by, so its (recipient, kind, target)
    /// triple uses this constant instead of a community id.
    /// </summary>
    internal const string AnnouncementsTargetSentinel = "announcements";

    /// <summary>
    /// ADR 0084 — the kinds that have a per-target scope (the four ADR 0084
    /// lanes; every other kind is either not target-scoped or a
    /// directed kind whose recipient is fixed by the event, not by a
    /// subscription). A hand-crafted POST naming any other kind is rejected
    /// (a client cannot mint a (kind, target) the emitters don't consult).
    /// </summary>
    private static readonly HashSet<string> SubscriptionKinds = new(StringComparer.Ordinal)
    {
        NotificationKinds.Announcement,
        NotificationKinds.CommunityPost,
        NotificationKinds.GroupPost,
        NotificationKinds.PageChild,
    };

    /// <summary>
    /// <c>GET /notifications/subscriptions</c> — ADR 0084's settings list:
    /// every (kind, target) pair the resident can subscribe to, with its
    /// effective state (the stored row's <c>Enabled</c> when one exists,
    /// else the kind's default from
    /// <see cref="NotificationKinds.OptInKinds"/> — opt-IN kinds default to
    /// disabled, opt-OUT kinds to enabled; the same rule the emit gate uses,
    /// so the toggle the resident sees is exactly what the emitters
    /// consult). A personal read — the <c>[Authorize]</c> gate + the actor
    /// being the recipient is the whole decision; no audit row (D3 / F11).
    /// </summary>
    [HttpGet("/notifications/subscriptions")]
    public async Task<IActionResult> Subscriptions()
    {
        var actorId = KumunitaPrincipal.SubjectId(User);
        if (string.IsNullOrEmpty(actorId))
            return NotFound();

        var rows = await notifications.GetSubscriptionsAsync(actorId).ConfigureAwait(false);
        // The (kind, targetId) pair as a single composite key string — the
        // row's business key (a '/' separator cannot appear in a kind or a
        // target id, so the composite is unambiguous).
        static string Key(string kind, string targetId) => kind + "\u0000" + targetId;
        var byKey = rows
            .GroupBy(r => Key(r.Kind, r.TargetId))
            .ToDictionary(g => g.Key, g => g.First().Enabled);

        bool Effective(string kind, string targetId) =>
            byKey.TryGetValue(Key(kind, targetId), out var enabled)
                ? enabled
                : !NotificationKinds.OptInKinds.Contains(kind, StringComparer.Ordinal);

        // The communities the resident is a member of — the targets of the
        // announcement / community.post lanes (a candidate read, C-M2·2:
        // membership is the single source; no audit row).
        var communityIds = userInfo is null
            ? new List<string>()
            : (await userInfo.GetCommunityIdsAsync(actorId).ConfigureAwait(false)).ToList();
        var components = profileSettings is null
            ? new List<Kumunita.Core.UserInfo.Component>()
            : await profileSettings.GetComponentsAsync(true).ConfigureAwait(false);
        var communityNames = components.ToDictionary(c => c.Id, c => c.Name, StringComparer.Ordinal);
        string CommunityName(string id) => communityNames.TryGetValue(id, out var n) ? n : id;

        var list = new List<SubscriptionRow>();

        // Announcements: one toggle per member community (the emitter's
        // community-scoped target) + the flat/public sentinel.
        foreach (var communityId in communityIds)
            list.Add(new SubscriptionRow(NotificationKinds.Announcement, communityId, CommunityName(communityId),
                Effective(NotificationKinds.Announcement, communityId)));
        list.Add(new SubscriptionRow(NotificationKinds.Announcement, AnnouncementsTargetSentinel,
            "platform", Effective(NotificationKinds.Announcement, AnnouncementsTargetSentinel)));

        // Community posts: one toggle per member community.
        foreach (var communityId in communityIds)
            list.Add(new SubscriptionRow(NotificationKinds.CommunityPost, communityId, CommunityName(communityId),
                Effective(NotificationKinds.CommunityPost, communityId)));

        // Group posts: one toggle per group the resident owns ∪ is a member of
        // (the GetGroupsForUserAsync projection, the single "my groups" read).
        var groups = groupService is null
            ? new List<Kumunita.Core.UserInfo.Group>()
            : await groupService.GetGroupsForUserAsync(actorId).ConfigureAwait(false);
        foreach (var group in groups)
            list.Add(new SubscriptionRow(NotificationKinds.GroupPost, group.Id, group.Name,
                Effective(NotificationKinds.GroupPost, group.Id)));

        // New sub-pages: one toggle per parent page the resident has a
        // page.child subscription row for (an opt-IN kind — no default-on
        // rows to surface), named from the live page forest (a page later
        // deleted degrades to its id — a display gap, not an error).
        var parentPageIds = rows
            .Where(r => r.Kind == NotificationKinds.PageChild)
            .Select(r => r.TargetId)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var pageTitleById = pages is null || parentPageIds.Count == 0
            ? new Dictionary<string, string>(StringComparer.Ordinal)
            : (await pages.GetTreeAsync().ConfigureAwait(false)).ToDictionary(p => p.Id, p => p.Title, StringComparer.Ordinal);
        foreach (var parentId in parentPageIds)
            list.Add(new SubscriptionRow(NotificationKinds.PageChild, parentId,
                pageTitleById.TryGetValue(parentId, out var title) ? title : parentId,
                Effective(NotificationKinds.PageChild, parentId)));

        return View(new NotificationSubscriptionsViewModel(list));
    }

    /// <summary>
    /// <c>POST /notifications/subscriptions</c> — ADR 0084's toggle write:
    /// upserts the caller's <see cref="NotificationSubscription"/> row for
    /// the named (kind, target) (the <see cref="NotificationService
    /// .SetSubscriptionAsync"/> lane — the row is the record of the
    /// resident's last explicit choice, never deleted). A hand-crafted POST
    /// naming a kind outside the four per-target kinds, or an empty target,
    /// is rejected (400 — a client cannot mint a subscription the emitters
    /// don't consult). A state lane — no audit row (D3).
    /// </summary>
    [HttpPost("/notifications/subscriptions")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveSubscription([FromForm] string? kind, [FromForm] string? targetId, [FromForm] bool enabled)
    {
        var actorId = KumunitaPrincipal.SubjectId(User);
        if (string.IsNullOrEmpty(actorId))
            return NotFound();

        if (string.IsNullOrWhiteSpace(kind) || !SubscriptionKinds.Contains(kind!)
            || string.IsNullOrWhiteSpace(targetId))
            return BadRequest();

        await notifications.SetSubscriptionAsync(actorId, kind!, targetId!, enabled).ConfigureAwait(false);
        return RedirectToAction(nameof(Subscriptions));
    }
}
