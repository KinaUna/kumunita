using Kumunita.Core.Identity;
using Kumunita.Core.UserInfo;
using Kumunita.Web.Models;
using Kumunita.Web.Security;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kumunita.Web.Controllers;

/// <summary>
/// The <b>guardian controls</b> surface (GU, ADR 0028) — a <b>parent</b>'s
/// account-level supervision of a <b>child</b> they created: list the children,
/// suspend / un-suspend, curate group + community memberships, approve a group
/// invitation sent to a child, dissolve the link (independence), and add a child
/// account (the usual confirm-email lane + the guardian link, one commit).
/// <para>
/// <b>Thin controller (ADR 0006-D / the M2 ADR 0012 / ADR 0013 precedent):</b>
/// every write + standing decision is delegated to the Core seams (U04–U06).
/// This layer resolves the actor's <see cref="KumunitaPrincipal.SubjectId"/>(the
/// cookie principal, the single identity source — never a form field) and passes
/// it as the <c>guardianId</c>/<c>actorId</c> argument; it does <b>no</b> standing
/// logic itself. The <b>failure shape</b> is the existing lane's:
/// <see cref="UnauthorizedAccessException"/> from a Core seam → <c>404</c> (a
/// non-guardian learns nothing — the ADR 0008/0012 precedent);
/// <see cref="InvalidOperationException"/> → the page's error surface
/// (<c>TempData["error"]</c>), never a 500.
/// </para>
/// <para>
/// <b>G·1 in the Web (load-bearing):</b> no route reads or links to a child's
/// <em>content</em> — the reads are the <c>GuardianLink</c> row + the child's
/// membership rows + the child's pending group invitations (curation data,
/// ids/names only), never the child's posts or profile body.
/// </para>
/// <para>
/// <b>G·4 (one commit):</b> the add-a-child POST does
/// <see cref="IIdentityService.RegisterAsync"/> then
/// <see cref="IUserInfoService.CreateGuardianLinkAsync"/> in the <b>same
/// request</b> — a created-but-unlinked account can never exist. The
/// verification email is M1's usual lane (<c>RegisterAsync</c> stages the
/// <c>OutboxEmail</c>); this surface does not verify.
/// </para>
/// </summary>
[Authorize]
[Route("me/children")]
public partial class GuardianController(IUserInfoService userInfo, IGroupService groupService, IGuardianService guardian, IProfileSettingsService profileSettings, IIdentityService identity, IDocumentStore store, Kumunita.Core.Events.IEventService? events = null, Kumunita.Core.Events.IEventRsvpGuardian? rsvpGuardian = null, IManagedAccountService? managedAccounts = null) : Controller
{
    private static string? SubjectId(System.Security.Claims.ClaimsPrincipal user) =>
        KumunitaPrincipal.SubjectId(user);

    /// <summary>The lane's event-attendance seams (nullable — the five pre-lane
    /// constructor call sites that pass no events still compile; the DI
    /// registration passes the live <c>EventService</c>). Null-safe: the four
    /// lane actions 404 when it is absent (the <see cref="SetChildMessaging"/>
    /// idiom).</summary>
    private readonly Kumunita.Core.Events.IEventService? _events = events;

    /// <summary>The guardian event-attendance RSVP seam (C3-00, ADR 0290 named
    /// seam — the 6-method RSVP cluster extracted from <c>EventService</c>).
    /// Nullable — the pre-seam constructor call sites that pass no rsvp guard
    /// still compile; the DI registration passes the live
    /// <c>EventRsvpGuardianService</c>. Null-safe: the lane actions 404 when it
    /// is absent (the <see cref="_events"/> idiom).</summary>
    private readonly Kumunita.Core.Events.IEventRsvpGuardian? _rsvpGuardian = rsvpGuardian;

    /// <summary>The managed-account seam for the no-email child lane
    /// (ADR 0308 D2). Nullable — the pre-lane constructor call sites that pass
    /// no managed-account service still compile; the DI registration passes
    /// the live <c>ManagedAccountService</c>. Null-safe: <see
    /// cref="AddManagedChild"/> 404s when it is absent (the <see
    /// cref="_events"/> idiom).</summary>
    private readonly IManagedAccountService? _managedAccounts = managedAccounts;

    /// <summary>
    /// The guardian's <b>own</b> active child list (G·2 — the active
    /// <see cref="GuardianLink"/> rows where <c>GuardianId == SubjectId</c>, joined
    /// to each child's <see cref="Kumunita.Core.UserInfo.Profile.DisplayName"/> +
    /// <c>Blocked</c> flag), plus the ADR 0038 §F acceptance lane's
    /// <b>pending guardian-assignment requests</b> (the
    /// <see cref="GuardianLink"/> rows where <c>GuardianId == SubjectId</c>
    /// AND <c>Status == Pending</c> — the assignee's own inbox of
    /// unacted-upon assignments, the ADR 0038 §F supersession of the
    /// "no acceptance step" deferral). A read, not a decision: the list's
    /// shape is the standing itself (a non-guardian sees an empty list — the
    /// same as the ADR 0013 owner ∪ member projection, a non-member sees
    /// nothing).
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var subject = SubjectId(User);
        if (string.IsNullOrEmpty(subject))
            return Unauthorized();

        // The pinned <see cref="ChildAccountItem"/> list (the GU 4-VM pin —
        // the U08 Index view binds <c>Model.Children</c> to this projection).
        var children = await ActiveChildrenAsync(subject);

        // The ADR 0038 §F pending requests (the assignee's inbox of
        // unacted-upon assignments; the <see cref="PendingGuardianRequestItem"/>
        // shape: child display name + conferrer display name + requested-at,
        // ids/names only — G·1 held). A non-assignee gets an empty list.
        var pendingRows = await guardian.GetPendingGuardianRequestsForAssigneeAsync(subject);
        var pendingRequests = new List<PendingGuardianRequestItem>(pendingRows.Count);
        foreach (var link in pendingRows)
        {
            var childProfile = await userInfo.GetProfileAsync(link.ChildId);
            var conferrerProfile = link.AssignedById is null
                ? null
                : await userInfo.GetProfileAsync(link.AssignedById);
            pendingRequests.Add(new PendingGuardianRequestItem(
                link.ChildId,
                childProfile?.DisplayName ?? link.ChildId,
                conferrerProfile?.DisplayName ?? link.AssignedById ?? string.Empty,
                link.CreatedAt.ToString("O")));
        }

        return View(new GuardianIndexModel(children, pendingRequests));
    }

    /// <summary>
    /// One <b>child</b>'s curation view: the child's <b>group</b> memberships,
    /// <b>community</b> memberships, and <b>pending</b> group invitations — ids/names
    /// only (G·1: no posts, no profile body). The actor must have an <b>active</b>
    /// link over this child (a non-guardian → 404; the ADR 0012/0013 "a non-guardian
    /// learns nothing" shape).
    /// </summary>
    [HttpGet("{childId}")]
    public async Task<IActionResult> Detail(string childId)
    {
        var subject = SubjectId(User);
        if (string.IsNullOrEmpty(subject) || string.IsNullOrEmpty(childId))
            return NotFound();

        // Standing gate: the actor must hold an active link over this child. A
        // non-guardian (or a dissolved link) sees a 404 — they learn nothing.
        var link = await ActiveLinkAsync(subject, childId);
        if (link is null)
            return NotFound();

        var groupIds = (await userInfo.GetGroupIdsAsync(childId)).ToHashSet(StringComparer.Ordinal);
        var communityIds = (await userInfo.GetCommunityIdsAsync(childId)).ToList();
        var pending = await groupService.GetPendingInvitationsForUserAsync(childId);

        var invitations = new List<PendingInvitationItem>(pending.Count);
        foreach (var inv in pending)
        {
            var group = await groupService.GetGroupAsync(inv.GroupId);
            invitations.Add(new PendingInvitationItem(
                inv.GroupId,
                group?.Name ?? inv.GroupId,
                inv.InvitedAt.ToString("O")));
        }

        // The GU community-approval lane — the child's pending
        // CommunityMembershipRequest rows (the supervised-child branch of the
        // admin / moderator add-community lanes; the resolve buttons POST to
        // ApproveCommunityMembership / RejectCommunityMembership). The
        // component name is resolved through the single-component read
        // (a curation fact, not content — the PendingInvitationItem's
        // GroupName precedent).
        // The GU community-approval lane — the child's pending
        // CommunityMembershipRequest rows (the supervised-child branch of the
        // admin / moderator add-community lanes; the resolve buttons POST to
        // ApproveCommunityMembership / RejectCommunityMembership). The
        // component name is resolved against the component list (a curation
        // fact, not content — the PendingInvitationItem's GroupName
        // precedent; the GetComponentsAsync read is a single candidate read).
        var communityRequests = await guardian
            .GetPendingCommunityMembershipRequestsForChildAsync(childId);
        var componentNames = (await profileSettings.GetComponentsAsync(enabledOnly: false))
            .ToDictionary(c => c.Id, c => c.Name, StringComparer.Ordinal);
        var pendingCommunityRequests = new List<PendingCommunityRequestItem>(
            communityRequests.Count);
        foreach (var req in communityRequests)
        {
            var name = componentNames.TryGetValue(req.ComponentId, out var n)
                ? n
                : req.ComponentId;
            pendingCommunityRequests.Add(new PendingCommunityRequestItem(
                req.ComponentId, name, req.RequestedAt.ToString("O")));
        }

        var guardianItems = await ActiveGuardiansAsync(childId);

        // Count-aware steering (ADR 0028 §G·6 amendment): a <b>co-guardian</b>
        // (this child has ≥2 active guardians) is steered to "Remove myself as
        // guardian" — their standing over the child ends, the child keeps the
        // account, and the other guardian(s) keep their standing. A
        // <b>sole</b> guardian (this child has exactly 1 active guardian — this
        // one) cannot simply step down, because doing so would leave the child
        // with no guardian at all; they are steered to the two existing
        // terminal lanes instead: <b>hand the account over</b> to the child
        // (the dissolve lane — the child keeps the account and comes of age) or
        // <b>delete the account</b> entirely (the ADR 0143 lane). The signal
        // rides ViewData (the M9 MessagingRestricted precedent — the
        // MembershipEditorModel is a pinned record; adding a field would break
        // the U07 exact-projection pin).
        ViewData["IsSoleGuardian"] = (await ActiveGuardianCountAsync(childId)) == 1;

        // The child-profile-derived ViewData seeding (messaging ceiling,
        // community blocks, header identity, the managed-account upgrade flag,
        // event attendance, time limits, the week anchor) — extracted into
        // SeedChildProfileViewDataAsync so Detail stays within its ratchet max
        // lines / CC (the code-ratchet baseline pins Detail at 88 lines / CC
        // 25; the managed-account upgrade lane's flag would have pushed it
        // over).
        await SeedChildProfileViewDataAsync(childId, subject);

        return View(new MembershipEditorModel(
            childId,
            groupIds.OrderBy(g => g, StringComparer.OrdinalIgnoreCase).ToList(),
            communityIds.OrderBy(c => c, StringComparer.OrdinalIgnoreCase).ToList(),
            invitations,
            guardianItems,
            pendingCommunityRequests));
    }

    /// <summary>
    /// Seeds the <see cref="Detail"/> action's ViewData surface from the
    /// child's profile (extracted verbatim from <see cref="Detail"/> — the
    /// ratchet's per-method line / CC ceilings): the M9 messaging-restriction
    /// ceiling (<c>MessagingRestricted</c> + <c>ChildMessagingOptIn</c>), the
    /// guardian's block-and-hide set (<c>BlockedCommunityIds</c>), the header
    /// identity (<c>ChildDisplayName</c> / <c>ChildEmail</c>), the ADR 0308 D8
    /// managed-account upgrade flag (<c>ChildIsManaged</c> — the upgrade form
    /// renders only while the account IS managed), the event-attendance lane
    /// (<c>EventRsvpMode</c> + the pending / veto lists), the M28 time-limits
    /// section (<c>TimeLimitsSection</c>), and the ADR 0169 week anchor
    /// (<c>ChildFirstDayOfWeek</c>). Every entry is null-safe (a missing
    /// profile degrades to the floor — "not restricted", "not managed", the
    /// most-protective RSVP posture). The MembershipEditorModel is a pinned
    /// record (the exact-projection pin forbids adding a field), so the
    /// view data rides ViewData (the _AudienceEditor /
    /// SeedGrantPickerOptionsAsync precedent).
    /// </summary>
    private async Task SeedChildProfileViewDataAsync(string childId, string subject)
    {
        // M9 amendment — the guardian's messaging-restriction ceiling
        // (the child's Profile.MessagingRestricted flag, read through the
        // existing GetProfileAsync; null-safe — a missing profile degrades
        // to "not restricted", the floor). Exposed on ViewData (the
        // MembershipEditorModel is a pinned 5-field record — the
        // GuardianViewModelsTests.MembershipEditorModel_Is_Exact_Five_Field_Projection
        // pin forbids adding a field; the repo's _AudienceEditor /
        // SeedGrantPickerOptionsAsync precedent for non-model view data).
        var childProfile = await userInfo.GetProfileAsync(childId);
        ViewData["MessagingRestricted"] = childProfile?.MessagingRestricted ?? false;
        ViewData["ChildMessagingOptIn"] = childProfile?.MessagingOptIn ?? false;

        // The child's per-community block set (the guardian's block-and-hide
        // ceiling, Profile.BlockedCommunityIds) — exposed on ViewData, the
        // MessagingRestricted precedent (the MembershipEditorModel is a pinned
        // 5-field record; the U07 pin forbids adding a field). The Detail view
        // renders a block/unblock toggle per community against this set. The
        // model's CommunityIds stays the RAW membership read (so a mandatory
        // community still appears here for the guardian to block) — only the
        // child's OWN access surfaces read through GetEffectiveCommunityIdsAsync.
        ViewData["BlockedCommunityIds"] = childProfile?.BlockedCommunityIds ?? [];

        // The Detail header's child identity (name + email) — the same
        // profile read; the MembershipEditorModel is a pinned 5-field
        // record (the U07 GuardianViewModelsTests pin forbids adding a
        // field), so the view data goes on ViewData (the M9
        // MessagingRestricted / _AudienceEditor precedent). Null-safe —
        // a missing profile degrades to the child id (the view's
        // fallback).
        ViewData["ChildDisplayName"] = string.IsNullOrWhiteSpace(childProfile?.DisplayName) ? null : childProfile!.DisplayName;
        ViewData["ChildEmail"] = string.IsNullOrWhiteSpace(childProfile?.Email) ? null : childProfile!.Email;

        // ADR 0308 D8 — the managed-account upgrade flag: whether the child's
        // account is a managed one (a synthetic managed+{id}@kumunita.invalid
        // address — never mailed, no sign-in). The Detail view renders the
        // upgrade form (the AttachEmailAsync lane's Web half) only when the
        // account IS managed; the flag rides ViewData (the
        // MessagingRestricted / ChildEmail precedent — the
        // MembershipEditorModel is a pinned record; the U07 exact-projection
        // pin forbids adding a field). Null-safe — a missing profile degrades
        // to "not managed" (the form stays hidden, the floor).
        ViewData["ChildIsManaged"] = childProfile?.IsManaged ?? false;

        // The lane — the guardian's event-attendance policy over this child
        // (Profile.EventRsvpMode, read through the same profile read as
        // MessagingRestricted above) + the child's <b>pending</b> event-
        // attendance requests (the GuardianApproves posture's approve/deny
        // list) + the child's <b>existing</b> RSVPs (the GuardianNotifies
        // posture's veto list). Exposed on ViewData — the
        // MessagingRestricted precedent (the MembershipEditorModel is a
        // pinned 5-field record; the U07 pin forbids adding a field).
        // Null-safe — a missing profile degrades to the default
        // GuardianApproves posture (the lane's most-protective default).
        ViewData["EventRsvpMode"] = childProfile?.EventRsvpMode ?? Kumunita.Core.UserInfo.EventRsvpMode.GuardianApproves;

        if (_rsvpGuardian is not null)
        {
            var childNameForEvents = string.IsNullOrWhiteSpace(childProfile?.DisplayName) ? childId : childProfile!.DisplayName;
            var pendingRequests = await _rsvpGuardian!.GetPendingEventRsvpRequestsAsync(childId);
            ViewData["PendingEventRsvpRequests"] = pendingRequests.Select(r => new EventRsvpRequestItem(
                r.EventId,
                childNameForEvents,
                r.DesiredStatus,
                r.RequestedAt.ToString("O")));

            var childRsvps = await _rsvpGuardian!.GetChildRsvpsAsync(childId);
            ViewData["ChildEventRsvps"] = childRsvps.Select(r => new EventRsvpVetoItem(
                r.EventId,
                r.Status,
                r.At.ToString("O")));
        }
        else
        {
            ViewData["PendingEventRsvpRequests"] = System.Array.Empty<EventRsvpRequestItem>();
            ViewData["ChildEventRsvps"] = System.Array.Empty<EventRsvpVetoItem>();
        }

        // M28 (ADR 0151 D6) — the "Time limits" section (the M20
        // LocaleController.SaveQuiet shape, the GU inverse): seed the form
        // with the current schedule (the GetChildTimeLimitAsync guardian-
        // gated read, §2.1). A missing/disabled schedule renders the floor
        // (C-M28·3): Enabled=false, Mode="blocked", Hours=[], DaysOfWeek=[].
        // Exposed on ViewData (the MessagingRestricted / EventRsvpMode
        // precedent — the MembershipEditorModel is a pinned record; the U07
        // exact-projection pin forbids adding a field).
        // The standing gate (ActiveLinkAsync) already ran in Detail (its 404
        // gate), so the GetChildTimeLimitAsync read's own gate passes here —
        // the catch is the defensive floor.
        try
        {
            var schedule = await guardian.GetChildTimeLimitAsync(subject, childId);
            ViewData["TimeLimitsSection"] = new TimeLimitsSection(
                schedule is { Enabled: true },
                schedule is not null && schedule.Enabled
                    ? (schedule.Mode == TimeLimitMode.Allowed ? "allowed" : "blocked")
                    : "blocked",
                schedule?.Hours ?? [],
                schedule?.DaysOfWeek ?? []);
        }
        catch (UnauthorizedAccessException)
        {
            // Defensive floor — Detail's ActiveLinkAsync gate should have
            // already 404'd; if the seam re-gates (the Core seam's own gate),
            // render the disabled state (the M28 floor).
            ViewData["TimeLimitsSection"] = new TimeLimitsSection(false, "blocked", [], []);
        }

        // ADR 0169 — the child's first-day-of-week preference (resolved to the
        // concrete ordinal, the Monday default when unset), so the Detail view
        // orders the time-limit days picker from the child's own week's start
        // (the time limit is applied in the child's time zone, so the child's
        // preference — not the guardian's — drives the order). The
        // TimeLimitsSection record is a pinned 4-field shape (the U07
        // exact-projection pin forbids adding a field), so this rides ViewData
        // (the MessagingRestricted / EventRsvpMode precedent).
        ViewData["ChildFirstDayOfWeek"] = Kumunita.Core.Query.WeekAnchor.Resolve(childProfile?.FirstDayOfWeek);
    }

    /// <summary>
    /// <b>Restrict / allow messaging</b> over a supervised child (POST
    /// <c>me/children/{childId}/messaging</c>) — the M9 amendment
    /// guardian-side control (the ADR 0028 G·2/G·3 guardian-standing shape,
    /// the <see cref="Suspend"/> / <see cref="Unsuspend"/> idiom
    /// verbatim): writes <c>Profile.MessagingRestricted</c> through the
    /// frozen <see cref="IUserInfoService.SetChildMessagingRestrictionAsync"/>
    /// seam. <c>true</c> = force messaging OFF for the child (a hard
    /// ceiling that wins over the child's own opt-in); <c>false</c> = allow
    /// messaging, deferring to the child's own opt-in.
    /// <para>
    /// <b>Standing gate:</b> the actor must hold an <b>active</b>
    /// <see cref="GuardianLink"/> over this child (the same
    /// <see cref="ActiveLinkAsync"/> standing the <see cref="Detail"/>
    /// GET / <see cref="Suspend"/> POST already use). A non-guardian (or a
    /// dissolved link) is a <c>404</c> — the ADR 0028 deny-by-default
    /// shape. A missing profile is a user-presentable
    /// <c>TempData["error"]</c>, never a 500.
    /// </para>
    /// </summary>
    [HttpPost("{childId}/messaging")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetChildMessaging(string childId, bool restricted)
    {
        var subject = SubjectId(User);
        if (string.IsNullOrEmpty(subject) || string.IsNullOrEmpty(childId))
            return NotFound();

        // Standing gate first (the Detail GET's ActiveLinkAsync check — a
        // non-guardian / dissolved link is a 404, the ADR 0028 shape).
        var link = await ActiveLinkAsync(subject, childId);
        if (link is null)
            return NotFound();

        try
        {
            await guardian.SetChildMessagingRestrictionAsync(childId, restricted, subject);
            TempData["info"] = restricted
                ? await this.FlashAsync("guardian.flash_messaging_restricted", "Messaging restricted for this child account.")
                : await this.FlashAsync("guardian.flash_messaging_allowed", "Messaging allowed for this child account.");
        }
        catch (UnauthorizedAccessException)
        {
            return NotFound();
        }
        catch (InvalidOperationException ex)
        {
            TempData["error"] = ex.Message;
        }

        return RedirectToAction(nameof(Detail), new { childId });
    }

    /// <summary>
    /// <b>Set the child's event-attendance policy</b> (POST
    /// <c>me/children/{childId}/eventrsvp</c>) — the lane's guardian-side
    /// control (the <see cref="SetChildMessaging"/> idiom verbatim, over a mode
    /// instead of a bool): writes <c>Profile.EventRsvpMode</c> through the
    /// frozen <see cref="IUserInfoService.SetChildEventRsvpModeAsync"/> seam.
    /// <see cref="Kumunita.Core.UserInfo.EventRsvpMode.GuardianApproves"/>
    /// (the default) = the child's own RSVP self-lane is refused (the
    /// guardian approves / denies each attendance);
    /// <see cref="Kumunita.Core.UserInfo.EventRsvpMode.GuardianNotifies"/> =
    /// the child RSVPs freely and the guardian is notified + may veto;
    /// <see cref="Kumunita.Core.UserInfo.EventRsvpMode.ChildDecides"/> = the
    /// child decides for themselves (no gate, no notification, no veto).
    /// <para>
    /// <b>Standing gate:</b> the actor must hold an <b>active</b>
    /// <see cref="Kumunita.Core.UserInfo.GuardianLink"/> over this child (the
    /// <see cref="SetChildMessaging"/> standing — a non-guardian → 404).
    /// </para>
    /// </summary>
    [HttpPost("{childId}/eventrsvp")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetEventRsvpMode(string childId, Kumunita.Core.UserInfo.EventRsvpMode mode)
    {
        var subject = SubjectId(User);
        if (string.IsNullOrEmpty(subject) || string.IsNullOrEmpty(childId))
            return NotFound();

        var link = await ActiveLinkAsync(subject, childId);
        if (link is null)
            return NotFound();

        try
        {
            await guardian.SetChildEventRsvpModeAsync(childId, mode, subject);
            TempData["info"] = mode switch
            {
                Kumunita.Core.UserInfo.EventRsvpMode.GuardianApproves => await this.FlashAsync("guardian.flash_rsvp_mode_approves", "You must approve or deny every event attendance for this child."),
                Kumunita.Core.UserInfo.EventRsvpMode.GuardianNotifies => await this.FlashAsync("guardian.flash_rsvp_mode_notifies", "This child RSVPs freely; you are notified and can veto each attendance."),
                _ => await this.FlashAsync("guardian.flash_rsvp_mode_child", "This child decides their own event attendance.")
            };
        }
        catch (UnauthorizedAccessException)
        {
            return NotFound();
        }
        catch (InvalidOperationException ex)
        {
            TempData["error"] = ex.Message;
        }

        return RedirectToAction(nameof(Detail), new { childId });
    }

    /// <summary>
    /// ADR 0308 D8 — the managed-account <b>upgrade</b> lane (the Web
    /// half): the guardian attaches the managed person's <b>own</b> email to
    /// their managed account (POST <c>me/children/{childId}/upgrade</c>).
    /// The only job of this layer is the caller identity — the acting
    /// guardian's <see cref="KumunitaPrincipal.SubjectId"/> (the cookie
    /// principal, never a form field) rides along as the seam's
    /// <c>actorId</c>; the <b>caller gate</b> (the managed account's
    /// guardian or a GlobalAdmin) is the <b>seam's</b>
    /// (<see cref="IIdentityService.AttachEmailAsync"/>), not this
    /// controller's — no new authorization policy is invented here (the
    /// ADR 0308 standing-check posture).
    /// <para>
    /// <b>The upgrade completes on verify, not on attach</b> (ADR 0308 D8):
    /// the success flash says so honestly — a verification email is staged
    /// (the standard verify machinery, no new channel); the account upgrades
    /// to a resident when the link is opened. The post-attach state is still
    /// managed (the sign-in guard still refuses it). Failure shapes are the
    /// lane's usual: <see cref="UnauthorizedAccessException"/> → 404 (the
    /// ADR 0012/0013 "a non-guardian learns nothing" shape);
    /// <see cref="DisallowedEmailDomainException"/> /
    /// <see cref="InvalidOperationException"/> → the Detail page's
    /// TempData error surface, never a 500.
    /// </para>
    /// </summary>
    [HttpPost("{childId}/upgrade")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpgradeAccount(string childId, [FromForm] string? email)
    {
        var subject = SubjectId(User);
        if (string.IsNullOrEmpty(subject) || string.IsNullOrEmpty(childId))
            return NotFound();

        var address = (email ?? string.Empty).Trim();
        if (address.Length == 0)
        {
            TempData["error"] = await this.FlashAsync("validation.email_required", "An email is required.");
            return RedirectToAction(nameof(Detail), new { childId });
        }

        try
        {
            // The caller gate is the seam's (the managed account's guardian or a
            // GlobalAdmin — ADR 0308 D8): the seam takes the actor id and
            // refuses anyone else. This layer contributes the actor identity
            // only (the cookie principal — never a form field).
            await identity.AttachEmailAsync(childId, address, subject);
            TempData["info"] = await this.FlashAsync("guardian.upgrade.flash_attached", "A verification email is on its way; the account upgrades when the link is opened.");
        }
        catch (DisallowedEmailDomainException ex)
        {
            // The upgrade lane runs the signup lane's disposable-email
            // validation (the same dedicated type must not be swallowed by the
            // InvalidOperationException catch below — the AddChild lane's
            // ordering precedent).
            TempData["error"] = await this.FlashAsync("validation.domain_not_accepted_permanent", "The email domain '{0}' is not accepted for new accounts. Please use a permanent email address.", ex.Domain);
        }
        catch (UnauthorizedAccessException)
        {
            // The Core seam refused the caller (not the managed account's
            // guardian, not a GlobalAdmin) — fail closed with the lane's 404
            // shape (the ADR 0012/0013 "a non-guardian learns nothing").
            return NotFound();
        }
        catch (InvalidOperationException ex)
        {
            // The account is not managed, or the email is already taken —
            // user-presentable on the Detail page's error surface (the
            // Suspend / Unsuspend / Dissolve precedent), never a 500.
            TempData["error"] = ex.Message;
        }

        return RedirectToAction(nameof(Detail), new { childId });
    }

    /// <summary>
    /// <b>Dissolve</b> the guardian link over a child (POST
    /// <c>me/children/{childId}/dissolve</c>) — the ADR 0028 lane: the
    /// guardian's standing over the child ends. A <b>co-guardian</b> removes
    /// themselves (the other guardian(s) continue; the child keeps their
    /// account); a <b>sole guardian</b> hands the account over to the child
    /// (the independence lane, ADR 0028 G·4/G·2). Writes through the frozen
    /// <see cref="Kumunita.Core.UserInfo.IGuardianService
    /// .DissolveGuardianLinkAsync"/> seam. <c>UnauthorizedAccessException</c>
    /// (no active link) → 404; <c>InvalidOperationException</c> (an invariant
    /// the dissolution cannot satisfy) → the page's error surface.
    /// <para>
    /// <b>Route note (CODE-HYGIENE CH02):</b> this action was previously pinned
    /// to <c>{childId}/eventrsvp/{eventId}/approve</c> — the exact route of
    /// <see cref="ApproveEventRsvp"/> — which made the two actions ambiguous
    /// (ASP0023). The route is now <c>{childId}/dissolve</c>;
    /// <see cref="ApproveEventRsvp"/> keeps
    /// <c>{childId}/eventrsvp/{eventId}/approve</c>.
    /// </para>
    /// </summary>
    [HttpPost("{childId}/dissolve")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Dissolve(string childId)
    {
        var subject = SubjectId(User);
        if (string.IsNullOrEmpty(subject) || string.IsNullOrEmpty(childId))
            return NotFound();

        var link = await ActiveLinkAsync(subject, childId);
        if (link is null)
            return NotFound();

        try
        {
            await guardian.DissolveGuardianLinkAsync(link.Id, subject, viaAdmin: false);
            // The count-aware success message (ADR 0028 §G·6): the Detail
            // view's steering already frames this correctly per case — a
            // co-guardian sees "You are no longer this child's guardian…"
            // (the other guardian(s) continue), a sole guardian sees "The
            // account is now the child's own…" (the hand-over lane). The
            // single message below covers both framings honestly: the
            // guardian's standing over the child has ended; what happens
            // next (the child keeps it, or it is deleted) is a separate act
            // the guardian has not yet performed.
            TempData["info"] = await this.FlashAsync("guardian.flash_guardianship_ended", "Your guardianship over this account has ended.");
        }
        catch (UnauthorizedAccessException)
        {
            return NotFound();
        }
        catch (InvalidOperationException ex)
        {
            TempData["error"] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    // ── ADR 0143 — delete a child account (the GU standing over the ADR 0142 core) ──

    /// <summary>
    /// ADR 0143 — <b>delete</b> a child account: the 6th GU supervisory
    /// action (ADR 0028's five + this), reusing the ADR 0142 deletion
    /// core. The child's audit rows are pseudonymized (the identity is
    /// replaced by a <c>deleted:{childId}</c> tombstone), their
    /// memberships + profile are removed, every
    /// <see cref="Kumunita.Core.UserInfo.GuardianLink"/> row for the child
    /// is dissolved (a co-guardian loses their standing on the next read,
    /// C·5), and the Identity account is deleted. The standing gate
    /// (an active link, else <see cref="NotFound()"/>) runs first — a
    /// non-guardian learns nothing (the ADR 0012/0013 shape). The
    /// dangerous-action guard is the <c>data-confirm</c> client dialog
    /// (the <see cref="Dissolve"/> form's precedent) + the server-side
    /// <see cref="GuardianDeleteChildForm.Confirmed"/> checkbox, which
    /// must be checked before the write. On success: redirect to
    /// <see cref="Index"/> (the child is no longer in the guardian's
    /// list) with a confirmation <c>TempData["info"]</c> (the
    /// <see cref="Dissolve"/> redirect precedent). The Core seam
    /// re-gates the standing (fail-closed — a crafted POST by a
    /// non-guardian is refused with a 404, the C·2 pin) and audits
    /// <c>account.delete</c> <see cref="Kumunita.Core.Authorization.AccessVia.Guardian"/>
    /// (the ADR 0028 "narrower standing" rule).
    /// </summary>
    [HttpPost("{childId}/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteChild(string childId, [FromForm] GuardianDeleteChildForm form)
    {
        var subject = SubjectId(User);
        if (string.IsNullOrEmpty(subject) || string.IsNullOrEmpty(childId))
            return NotFound();

        // The dangerous-action guard (the ADR 0142 DeleteAccountViewModel
        // .Confirmed precedent): the guardian must have checked the
        // acknowledgment box. A bare [Required] on a bool would accept
        // false (the bound value is non-null), so the check is explicit.
        // Surface the message on the Detail page's TempData error (the
        // Suspend / Unsuspend / Dissolve precedent — this action
        // redirects, it does not re-render the form).
        if (!form.Confirmed)
        {
            TempData["error"] = await this.FlashAsync("guardian.flash_delete_confirm_required", "You must confirm the deletion before it can proceed.");
            return RedirectToAction(nameof(Detail), new { childId });
        }

        // The standing gate (the Detail GET's ActiveLinkAsync check — a
        // non-guardian / a dissolved link → 404; the ADR 0012/0013
        // "a non-guardian learns nothing" shape). The Core seam re-gates
        // (fail-closed pin).
        var link = await ActiveLinkAsync(subject, childId);
        if (link is null)
            return NotFound();

        try
        {
            // The single audited write lane (via: Guardian — the ADR 0028
            // "narrower standing" rule; the ADR 0142 core's shared body does
            // the rest: the last-GlobalAdmin guard, the pseudonymization,
            // the membership + profile removal, the one summary audit row,
            // the Identity-account deletion, and — this lane only — the
            // GuardianLink dissolution, C·5).
            await identity.DeleteChildAccountAsync(childId, subject);
            TempData["info"] = await this.FlashAsync("guardian.flash_child_deleted", "Child account deleted. Their audit trail is preserved (pseudonymized); their account, profile, and memberships are removed.");
        }
        catch (UnauthorizedAccessException)
        {
            // The Core seam re-gated the standing (fail-closed pin) — a
            // non-guardian's crafted POST reached the seam directly. The
            // Web surfaces a 404 (they learn nothing).
            return NotFound();
        }
        catch (InvalidOperationException ex)
        {
            // The Core lane refused the write (the idempotency pin — a
            // second call for an already-deleted child — or the account no
            // longer exists). Surface the message on the Detail page's
            // error surface (the Suspend / Unsuspend / Dissolve precedent).
            TempData["error"] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// <b>Add a child account</b> (POST <c>me/children</c>) — the GU formation lane
    /// (G·4, one commit): <see cref="IIdentityService.RegisterChildAccountAsync"/>
    /// (the ADR 0146 child lane — unverified account **without a password** + profile
    /// + the verification email staged on the durable outbox that tells the child to
    /// set <b>their own</b> password when they click the link) then
    /// <see cref="IUserInfoService.CreateGuardianLinkAsync"/> in the <b>same
    /// request</b>. A created-but-unlinked account can never exist. The child's
    /// <see cref="Kumunita.Core.Identity.ThinPrincipal.SubjectId"/> is the
    /// <c>childId</c>; the actor's <c>SubjectId</c> is the <c>guardianId</c>. The
    /// add-a-child form is rendered inline on the <see cref="Index"/> page (U08);
    /// this POST is its one-commit write. **The guardian does not set the child's
    /// password** — the ADR 0028 "supervision rides the link, not the password"
    /// shape (ADR 0146).
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddChild(AddChildForm form)
    {
        if (!ModelState.IsValid)
            return View(form);

        var subject = SubjectId(User);
        if (string.IsNullOrEmpty(subject))
        {
            ModelState.AddModelError(string.Empty, await this.FlashAsync("validation.signin_child_add", "You must sign in to add a child account."));
            return View(form);
        }

        var displayName = (form.DisplayName ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(displayName))
        {
            ModelState.AddModelError(nameof(AddChildForm.DisplayName), await this.FlashAsync("validation.display_name_required", "A display name is required."));
            return View(form);
        }

        // The guardian consent checkbox: [Required] can't reject a non-nullable
        // bool of false, so the guard is explicit — creation is refused until
        // the guardian confirms the child-account terms.
        if (!form.GuardianConsent)
        {
            ModelState.AddModelError(nameof(AddChildForm.GuardianConsent), await this.FlashAsync("validation.guardian_consent", "You must consent to the child-account terms before adding the account."));
            return View(form);
        }

        try
        {
            // (1) the ADR 0146 child lane — unverified account WITHOUT a password +
            //     profile + the verification email staged on the durable outbox that
            //     tells the child to set their own password when they click the link
            //     (the guardian never holds the credential — ADR 0028 "supervision
            //     rides the link, not the password"). Returns the thin principal.
            var child = await identity.RegisterChildAccountAsync(displayName, form.Email!);

            // (2) the GU formation seam — the (guardian, child) Active row, in the
            //     same request (G·4, one commit; C3).
            await guardian.CreateGuardianLinkAsync(child.SubjectId, subject);
        }
        catch (DisallowedEmailDomainException ex)
        {
            // F9 (AUTH-15) — the child lane shares `RegisterCoreAsync`, so the
            // disposable-email blocklist rejection surfaces here too. Caught BEFORE
            // the `InvalidOperationException` catch (the dedicated type must not be
            // swallowed by it) and shown to the guardian on the add-a-child form
            // (pin §3b — mirrors this lane's existing error shape).
            ModelState.AddModelError(string.Empty, await this.FlashAsync("validation.domain_not_accepted_permanent", "The email domain '{0}' is not accepted for new accounts. Please use a permanent email address.", ex.Domain));
            return View(form);
        }
        catch (InvalidOperationException ex)
        {
            // A signup-lane failure (e.g. the email is already taken) or a formation
            // seam failure — both are user-presentable, never a 500.
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(form);
        }
        catch (UnauthorizedAccessException)
        {
            // Should not be reachable here (no standing gate on formation) — fail
            // closed anyway.
            return NotFound();
        }

        TempData["info"] = await this.FlashAsync("guardian.flash_child_created", "Child account created. Ask them to open the confirmation link in their email to set their password and sign in.");
        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// <b>Add a child without an email</b> (POST <c>me/children/managed</c>) —
    /// the child-shape guardian lane (ADR 0308 D2: "for a <b>child</b>, the
    /// guardian lane applies unchanged — no approval needed"). A child with
    /// no email of their own gets a <b>managed account</b> (no password,
    /// cannot sign in, never mailed) instead of the email-required
    /// <see cref="AddChild"/> lane. Delegates to the single Core seam
    /// <see cref="IManagedAccountService.CreateManagedChildAsync"/> (the
    /// account + the helper grant with the guardian as delegate + the
    /// <see cref="GuardianLink"/>, ADR 0308 D3) — this layer contributes the
    /// acting guardian's <see cref="KumunitaPrincipal.SubjectId"/> only, never
    /// a form field. The consent guard mirrors <see cref="AddChild"/> (a
    /// bare <c>[Required]</c> on a bool accepts <c>false</c>). The attach-email
    /// upgrade lane (<c>{childId}/upgrade</c>) works against the new account
    /// type unchanged (ADR 0308 D8). The failure shape is the lane's usual:
    /// <see cref="ArgumentException"/> / <see cref="InvalidOperationException"/>
    /// → the Index error surface, never a 500.
    /// </summary>
    [HttpPost("managed")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddManagedChild(AddManagedChildForm form)
    {
        if (_managedAccounts is null)
            return NotFound();

        if (!ModelState.IsValid)
            return View("AddManagedChild", form);

        var subject = SubjectId(User);
        if (string.IsNullOrEmpty(subject))
        {
            ModelState.AddModelError(string.Empty, await this.FlashAsync("validation.signin_child_add", "You must sign in to add a child account."));
            return View("AddManagedChild", form);
        }

        var displayName = (form.DisplayName ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(displayName))
        {
            ModelState.AddModelError(nameof(AddManagedChildForm.DisplayName), await this.FlashAsync("validation.display_name_required", "A display name is required."));
            return View("AddManagedChild", form);
        }

        if (!form.GuardianConsent)
        {
            ModelState.AddModelError(nameof(AddManagedChildForm.GuardianConsent), await this.FlashAsync("validation.guardian_consent", "You must consent to the child-account terms before adding the account."));
            return View("AddManagedChild", form);
        }

        try
        {
            await _managedAccounts.CreateManagedChildAsync(subject, displayName);
        }
        catch (ArgumentException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View("AddManagedChild", form);
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View("AddManagedChild", form);
        }

        TempData["info"] = await this.FlashAsync("guardian.flash_managed_child_created", "Child account created (no email). You can act for them with the acting-as switch.");
        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// GA (ADR 0038): assign a second guardian to this child. The
    /// standing gate (G-A·1 — the <c>ActiveLinkAsync</c> helper the
    /// <c>Dissolve</c> route already uses) runs first; a non-guardian
    /// → 404. The resolution (G-A·2 — the
    /// <c>FindSubjectByEmailAsync</c> seam) runs second; null → the
    /// form's error surface ("No account with that email.").
    /// Self-assignment (G-A·5) + duplicate-assignment (G-A·4) are the
    /// third step (both <see cref="InvalidOperationException"/> →
    /// the form's error surface). The
    /// <see cref="IUserInfoService.AssignGuardianLinkAsync"/> call (GA-AR,
    /// ADR 0038 §Amendment (2026-09-17, second)) is the fourth — one
    /// commit, <b>two</b> audit rows (C3): <c>guardian.create</c>
    /// (<c>ActorId</c> = the assigned guardian, the GU seam's shape) +
    /// <c>guardian.assign</c> (<c>ActorId</c> = the assigning guardian /
    /// conferrer).
    /// </summary>
    [HttpPost("{childId}/assign")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Assign(string childId, [FromForm] AssignGuardianForm form)
    {
        if (!ModelState.IsValid)
            return View("Detail", new AssignGuardianForm { Email = form.Email });

        var subject = SubjectId(User);
        if (string.IsNullOrEmpty(subject) || string.IsNullOrEmpty(childId))
            return NotFound();

        // G-A·1 — the standing gate: the actor must hold an active link
        // over this child (the ActiveLinkAsync helper the Dissolve route
        // already uses). A non-guardian → 404 (the ADR 0012/0013 "a
        // non-guardian learns nothing" shape).
        var link = await ActiveLinkAsync(subject, childId);
        if (link is null)
            return NotFound();

        var email = (form.Email ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(email))
        {
            ModelState.AddModelError(nameof(AssignGuardianForm.Email), await this.FlashAsync("validation.email_required", "An email is required."));
            return View("Detail", new AssignGuardianForm { Email = email });
        }

        // G-A·2 — the resolution: the email → subject id (the
        // FindSubjectByEmailAsync seam). Null → the form's error
        // surface (a user-presentable error, never a 500, never an
        // auto-create — the GU lane's G·4 "formation is creation-based"
        // precedent).
        var assignedId = await identity.FindSubjectByEmailAsync(email);
        if (assignedId is null)
        {
            ModelState.AddModelError(string.Empty, await this.FlashAsync("validation.no_account_email", "No account with that email."));
            return View("Detail", new AssignGuardianForm { Email = email });
        }

        // G-A·5 — self-assignment is refused (the (actorId, childId)
        // pair is the same as the (assignedId, childId) pair — the GU
        // formation lane's territory, and CreateGuardianLinkAsync is
        // already idempotent for it — a no-op, not a useful act).
        if (assignedId == subject)
        {
            ModelState.AddModelError(string.Empty, await this.FlashAsync("validation.already_guardian", "You are already this child's guardian."));
            return View("Detail", new AssignGuardianForm { Email = email });
        }

        try
        {
            // G-A·4 — the AssignGuardianLinkAsync seam is idempotent for
            // the (guardianId, childId) pair (the GU lane's G·4
            // precedent, inherited): a duplicate active row is a no-op —
            // the row is left as-is, no second pair of audit rows. The
            // happy path is one commit, two audit rows (C3 — the
            // guardian.create row [ActorId = the assigned guardian, S·5]
            // + the guardian.assign row [ActorId = the assigning
            // guardian / conferrer, S·5]). GA-AR (ADR 0038 amendment).
            // ADR 0038 §F — the seam now writes a PENDING row (the standing is
            // not minted until the assignee accepts with consent). The
            // guardian.assign audit row + the assignee's notification are the
            // commit's contents (C3). The conferrer's Detail page now shows a
            // "pending" badge next to the assigned guardian's name (the
            // ActiveGuardiansAsync helper now includes Pending rows).
            await guardian.AssignGuardianLinkAsync(childId, assignedId, subject);
            TempData["info"] = await this.FlashAsync("guardian.flash_guardian_assigned", "Guardian assigned — they will be asked to accept.");
        }
        catch (UnauthorizedAccessException)
        {
            return NotFound();
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View("Detail", new AssignGuardianForm { Email = email });
        }

        return RedirectToAction(nameof(Detail), new { childId });
    }

    /// <summary>
    /// GA (ADR 0038 §F): the assignee <b>accepts</b> a pending guardian-
    /// assignment request for a child. The <b>consent gate</b> is the
    /// <see cref="AcceptGuardianForm.GuardianConsent"/> checkbox — the
    /// assignee's confirmation of the child-account terms, the same
    /// obligations the creating guardian accepts on the
    /// <c>AddChildForm</c> before creation (the "like when a guardian creates
    /// a new child account" the ADR 0038 §F acceptance lane mirrors). The
    /// accept is refused until the box is checked (the
    /// <c>AddChildForm.GuardianConsent</c> precedent, verbatim).
    /// <para>
    /// <b>Standing gate:</b> none — the assignee holds no standing yet (that
    /// is exactly what the accept confers). The <b>identity gate</b> IS the
    /// seam's precondition: the <c>(guardianId, childId)</c> pair must match
    /// the assignee's <c>SubjectId</c> + the route's <c>{childId}</c>, and
    /// the row must be <see cref="Kumunita.Core.UserInfo.GuardianLinkStatus
    /// .Pending"/> — an <see cref="InvalidOperationException"/> from the
    /// seam maps to the form's error surface (the
    /// <c>Assign</c> action's <c>InvalidOperationException</c> catch, the
    /// "user-presentable, never a 500" precedent).
    /// </para>
    /// <para>
    /// <b>One commit (C3):</b> the row flips Pending → Active, the
    /// <c>ResolvedAt</c>/<c>ResolvedBy</c> stamps are written, and TWO audit
    /// rows land in the same <c>SaveChangesAsync</c> (the
    /// <c>guardian.create</c> row — the standing-holder's GU seam's shape,
    /// byte-identical to what <c>CreateGuardianLinkAsync</c> writes — plus
    /// the <c>guardian.accept</c> consent-event row). The assignee's
    /// standing is live on the very next lane read (G·2/C4).
    /// </para>
    /// </summary>
    [HttpPost("{childId}/accept")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Accept(string childId, [FromForm] AcceptGuardianForm form)
    {
        var subject = SubjectId(User);
        if (string.IsNullOrEmpty(subject) || string.IsNullOrEmpty(childId))
            return NotFound();

        // The consent gate (the ADR 0038 §F supersession of the "no
        // acceptance step" deferral): the assignee confirms the
        // child-account terms before their standing is minted. The same
        // [Required] guard the <c>AddChildForm.GuardianConsent</c> uses
        // (a non-nullable bool of false is not rejected by [Required] —
        // the explicit guard is the AddChild action's precedent). The
        // error lands on the Index page's TempData error surface (the
        // Suspend / Unsuspend / Dissolve precedent in this controller —
        // the "TempData['error'], never a 500" idiom) — the accept
        // action re-renders the Index page with the pending-requests
        // card still showing the consent block.
        if (!form.GuardianConsent)
        {
            TempData["error"] = await this.FlashAsync("guardian.flash_consent_required", "You must consent to the child-account terms before accepting.");
            return RedirectToAction(nameof(Index));
        }

        try
        {
            // The accept seam: the row flips Pending → Active, the
            // guardian.create + guardian.accept audit rows commit (C3). The
            // assignee's standing is live on the next read (G·2/C4).
            await guardian.AcceptGuardianLinkAsync(childId, subject);
            TempData["info"] = await this.FlashAsync("guardian.flash_now_guardian", "You are now this child’s guardian. Their account controls are available.");
        }
        catch (UnauthorizedAccessException)
        {
            // A non-assignee (the row's GuardianId != the subject) — the
            // seam's deny-by-default (G·3). The Web surfaces a 404 (the
            // ADR 0012/0013 "a non-guardian learns nothing" shape).
            return NotFound();
        }
        catch (InvalidOperationException ex)
        {
            // No Pending row for this (subject, childId) pair — the assignee
            // has already accepted, already declined, or was never assigned
            // to this child. User-presentable on the Index page's TempData
            // error surface (the Suspend / Unsuspend / Dissolve precedent),
            // never a 500.
            TempData["error"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }

        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// GA (ADR 0038 §F): the assignee <b>declines</b> a pending guardian-
    /// assignment request for a child. No consent gate — the decline is a
    /// refusal, not an acceptance; the assignee simply refuses the
    /// standing (the ADR 0038 §F "decline" half of the acceptance step).
    /// <para>
    /// <b>Standing gate:</b> none — the assignee holds no standing yet (the
    /// decline refuses the minting of standing, it does not exercise it).
    /// The <b>identity gate</b> IS the seam's precondition: the
    /// <c>(guardianId, childId)</c> pair must match the assignee's
    /// <c>SubjectId</c> + the route's <c>{childId}</c>, and the row must be
    /// <see cref="Kumunita.Core.UserInfo.GuardianLinkStatus.Pending"/>.
    /// </para>
    /// <para>
    /// <b>One commit (C3):</b> the row flips Pending → Declined, the
    /// <c>ResolvedAt</c>/<c>ResolvedBy</c> stamps are written, and ONE
    /// audit row lands in the same <c>SaveChangesAsync</c> (the
    /// <c>guardian.decline</c> row). No <c>guardian.create</c> row — the
    /// standing was never minted.
    /// </para>
    /// </summary>
    [HttpPost("{childId}/decline")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Decline(string childId)
    {
        var subject = SubjectId(User);
        if (string.IsNullOrEmpty(subject) || string.IsNullOrEmpty(childId))
            return NotFound();

        try
        {
            // The decline seam: the row flips Pending → Declined, the
            // guardian.decline audit row commits (C3). The assignee's
            // Index page no longer lists this request (the read seam
            // GetPendingGuardianRequestsForAssigneeAsync filters on
            // Pending).
            await guardian.DeclineGuardianLinkAsync(childId, subject);
            TempData["info"] = await this.FlashAsync("guardian.flash_declined", "You declined the guardian request.");
        }
        catch (UnauthorizedAccessException)
        {
            return NotFound();
        }
        catch (InvalidOperationException ex)
        {
            // No Pending row for this (subject, childId) pair — the assignee
            // has already accepted, already declined, or was never assigned
            // to this child. User-presentable on the Index page's TempData
            // error surface (the Suspend / Unsuspend / Dissolve precedent),
            // never a 500.
            TempData["error"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }

        return RedirectToAction(nameof(Index));
    }

    // ── Read helpers (the GuardianLink standing read + the per-child
    //    display-name join) — reads only, no standing logic, no writes. ────────

    /// <summary>The actor's <b>active</b> <see cref="GuardianLink"/> rows (a read,
    /// not a decision), joined to each child's display name + <c>Blocked</c> flag
    /// + <c>HasTimeLimits</c> badge (M28, ADR 0151 D6 — the <c>Blocked</c> flag
    /// precedent) (ids/names only — G·1).</summary>
    private async Task<IReadOnlyList<ChildAccountItem>> ActiveChildrenAsync(string guardianId)
    {
        await using var session = store.QuerySession();
        var links = await session
            .Query<GuardianLink>()
            .Where(l => l.GuardianId == guardianId && l.Status == GuardianLinkStatus.Active)
            .ToListAsync(System.Threading.CancellationToken.None);

        var rows = new List<ChildAccountItem>(links.Count);
        foreach (var link in links)
        {
            var profile = await userInfo.GetProfileAsync(link.ChildId);
            // M28 (ADR 0151 D6) — resolve the HasTimeLimits badge:
            // the child's active schedule (the GetActiveTimeLimitAsync read,
            // C-M28·3 floor: null / Enabled==false → false).
            var schedule = await guardian.GetActiveTimeLimitAsync(link.ChildId);
            rows.Add(new ChildAccountItem(
                link.ChildId,
                profile?.DisplayName ?? link.ChildId,
                profile?.Blocked ?? false,
                schedule is not null && schedule.Enabled));
        }

        return rows;
    }

    /// <summary>
    /// GA (ADR 0038 §F) — the child's <b>active or pending</b>
    /// <see cref="GuardianLink"/> rows (a read, not a decision), joined
    /// to each guardian's display name (ids/names only — G-A·3). The
    /// <c>ActiveChildrenAsync</c> helper inverted: the child's guardian rows
    /// (active <em>or</em> pending), not the guardian's child rows. The
    /// <see cref="GuardianItem.IsPending"/> field is the ADR 0038 §F
    /// acceptance-lane state: <c>true</c> for pending rows (the assignee has
    /// not yet accepted — the conferrer's Detail page shows a "pending"
    /// badge), <c>false</c> for active rows (the assignee accepted — the
    /// conferrer's Detail page shows the active guardian).
    /// </summary>
    private async Task<IReadOnlyList<GuardianItem>> ActiveGuardiansAsync(string childId)
    {
        await using var session = store.QuerySession();
        var links = await session
            .Query<GuardianLink>()
            .Where(l => l.ChildId == childId
                        && (l.Status == GuardianLinkStatus.Active
                            || l.Status == GuardianLinkStatus.Pending))
            .ToListAsync(System.Threading.CancellationToken.None);

        var rows = new List<GuardianItem>(links.Count);
        foreach (var link in links)
        {
            var profile = await userInfo.GetProfileAsync(link.GuardianId);
            rows.Add(new GuardianItem(
                link.GuardianId,
                profile?.DisplayName ?? link.GuardianId,
                link.Status == GuardianLinkStatus.Pending));
        }

        return rows;
    }

    /// <summary>
    /// The count of <b>active</b> <see cref="GuardianLink"/> rows for a child
    /// (a read, not a decision) — the standing count that drives the count-aware
    /// steering (ADR 0028 §G·6): <c>= 1</c> means the caller is the child's
    /// <b>sole</b> active guardian, <c>&gt;= 2</c> means at least one other
    /// active guardian remains. <b>Active</b> rows only (the standing the G·2
    /// rule confers) — <see cref="GuardianLinkStatus.Pending"/> rows are
    /// excluded, because a pending assignment confers no standing yet: a
    /// child with one active + one pending guardian is still sole for steering
    /// purposes, exactly as it is for the standing gates
    /// (<c>ActiveLinkAsync</c> / <c>ActiveGuardiansAsync</c> query Active
    /// exclusively).
    /// </summary>
    private async Task<int> ActiveGuardianCountAsync(string childId)
    {
        await using var session = store.QuerySession();
        return await session
            .Query<GuardianLink>()
            .Where(l => l.ChildId == childId && l.Status == GuardianLinkStatus.Active)
            .CountAsync(System.Threading.CancellationToken.None);
    }

    /// <summary>
    /// The active <see cref="GuardianLink"/> for a (guardian, child) pair, or
    /// null — the standing read the <see cref="Detail"/> / <see cref="Dissolve"/>
    /// routes gate on (a non-guardian / dissolved link → 404).
    /// </summary>
    private async Task<GuardianLink?> ActiveLinkAsync(string guardianId, string childId)
    {
        await using var session = store.QuerySession();
        return await session
            .Query<GuardianLink>()
            .Where(l => l.GuardianId == guardianId && l.ChildId == childId && l.Status == GuardianLinkStatus.Active)
            .FirstOrDefaultAsync(System.Threading.CancellationToken.None);
    }
}
