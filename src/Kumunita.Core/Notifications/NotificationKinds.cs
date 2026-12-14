namespace Kumunita.Core.Notifications;

/// <summary>
/// The closed, code-owned notification kind vocabulary (ADR 0076 D2).
/// The stored <see cref="Notification.Kind"/> remains a plain <c>string</c> —
/// these constants define the closed set the emitters and the settings page
/// use (the M5 <c>KanbanStatuses</c> shape; a resident cannot choose their own
/// kind string — only the code's emitters can).
/// </summary>
public static class NotificationKinds
{
    /// <summary>A reply was added to a post the resident authored (wired, U04).</summary>
    public const string PostReply = "post.reply";

    /// <summary>
    /// A reply mentions the resident (RESERVED — the constant + the <c>kw-l</c>
    /// keys exist; no M6 emitter calls it — mention detection is a follow-on
    /// lane, ADR 0076 D2).
    /// </summary>
    public const string PostMention = "post.mention";

    /// <summary>A new post was added to a group the resident is a member of (wired, U04).</summary>
    public const string GroupPost = "group.post";

    /// <summary>
    /// A group owner (or GlobalAdmin) added the resident directly to a group
    /// the resident was not already a member of (wired, ADR 0083 — the
    /// <c>UserInfoService.AddGroupMemberAsync</c> emitter; the recipient is the
    /// newly added resident).
    /// </summary>
    public const string GroupAdded = "group.added";

    /// <summary>
    /// A group owner (or GlobalAdmin) invited the resident to join a group
    /// (wired, ADR 0083 — the <c>UserInfoService.InviteGroupMemberAsync</c>
    /// emitter; the recipient is the invited resident).
    /// </summary>
    public const string GroupInvite = "group.invite";

    /// <summary>A resident RSVP'd to an event the resident authored (wired, U04).</summary>
    public const string EventRsvp = "event.rsvp";

    /// <summary>The M4 §6.4 day-before reminder (wired, U04 — M6 adds the inbox row; the email is M4's).</summary>
    public const string EventReminder = "event.reminder";

    /// <summary>A report was filed against content the resident authored (wired, U04).</summary>
    public const string ReportFiled = "report.filed";

    /// <summary>A report was assigned to the resident (a moderator) (wired, U04).</summary>
    public const string ReportAssigned = "report.assigned";

    /// <summary>A report the resident filed (or was assigned to) was resolved (wired, U04).</summary>
    public const string ReportResolved = "report.resolved";

    /// <summary>
    /// IMPROVE-UX A05 (ADR 0303) — a report was <b>filed</b> and routed to
    /// the component's standing moderators + the <c>GlobalAdmin</c>s (an
    /// <b>admin-lane</b> kind — the recipients are the standing moderators /
    /// GlobalAdmins, not the reporter; the ADR 0077 <c>account.signup</c> /
    /// <c>account.verified</c> admin-lane precedent, which also trail the
    /// resident-facing kinds in <see cref="Known"/>). One row per recipient
    /// (the standing moderators ∪ the GlobalAdmins, deduped), **no target
    /// content in the body** (the 2026-09-25 disclosure-fix shape — the
    /// localized template alone is the signal; the reporter's free-text
    /// reason is never forwarded), <c>linkPath = /moderation/{reportId}</c>
    /// (the scoped-read route — the receiving moderator's <c>Read</c>
    /// decision on open still applies; A05 routes a nudge, it does not grant
    /// standing). Emitter: the three
    /// <see cref="Kumunita.Core.Moderation.ModerationService"/> filing lanes
    /// (the per-recipient idempotency key
    /// <c>notification:report.queued:{reportId}:{recipientId}</c>, the ADR
    /// 0077 admin-fan-out shape — one row per recipient, a re-filing of the
    /// same report does not re-emit).
    /// </summary>
    public const string ReportQueued = "report.queued";

    /// <summary>
    /// IMPROVE-UX R08 (ADR 0300) — a platform-issue report
    /// (<see cref="ErrorReports.ErrorReport"/>) filed by a signed-in resident
    /// was resolved. The recipient is the filer
    /// (<see cref="ErrorReports.ErrorReport.SubjectId"/>). Resident-facing,
    /// opt-OUT default (not in <see cref="OptInKinds"/>). Emitter:
    /// <see cref="ErrorReports.ErrorReportService
    /// .MarkResolvedAsync"/> (the idempotency key
    /// <c>notification:issue.resolved:{reportId}</c>, <c>LinkPath =
    /// /reports/mine#i-{reportId}</c>, <c>targetId = reportId</c>).
    /// </summary>
    public const string IssueResolved = "issue.resolved";

    /// <summary>
    /// IMPROVE-UX A10 (ADR 0304) — an invitation's <see
    /// cref="Kumunita.Core.Identity.IInvitationService
    /// .AcceptAsync"/> lane completed (the invited person accepted the
    /// invitation link and their account was created). The recipient is the
    /// <b>inviter</b> (<see cref="Kumunita.Core.Identity.Invitation
    /// .InviterSubjectId"/>), not the accepted person. Resident-facing
    /// (the inviter is a resident — an admin in A09's admin-invite case, or
    /// a neighbour once A11/A12 ship the resident self-invite lane), so it is
    /// NOT gated by the instance <c>NotifyAdminsOnSignup</c> flag (unlike
    /// <see cref="AccountSignup"/>) and it is NOT a re-emit of the
    /// admin-lane <c>account.signup</c> row (that already fires on
    /// <see cref="Kumunita.Core.Identity.IIdentityService.RegisterAsync"/>,
    /// which <see cref="Kumunita.Core.Identity.InvitationService
    /// .AcceptAsync"/> runs in step 3 — an inviter who is also a
    /// GlobalAdmin gets two distinct rows, two distinct kinds, two distinct
    /// meanings). Best-effort (the <see cref="Kumunita.Core.Identity
    /// .IdentityService"/> <c>EmitAccountNotificationAsync</c> D5 posture —
    /// a missing emitter / an emit error is swallowed + logged; the
    /// <c>invitation.accept</c> audit row is the durable record). Emitter:
    /// <see cref="Kumunita.Core.Identity.InvitationService.AcceptAsync"/>
    /// step 4 (the <see cref="Kumunita.Core.Identity.InvitationService
    /// .AcceptPresentedAsync"/> path funnels into it, so one emission point
    /// covers both the hash-based and the presented-token seams). One row
    /// per (invitation, inviter) — the stable idempotency key
    /// <c>notification:invitation.accepted:{invitationId}</c>
    /// (the <c>EmitAccountNotificationAsync</c> F10 shape — a re-accept of
    /// the same invitation is impossible anyway, the single-use pin, but
    /// the key is content-derived regardless).
    /// </summary>
    public const string InvitationAccepted = "invitation.accepted";

    /// <summary>
    /// IMPROVE-UX A12 (ADR 0304 D6 c) — the resident's pending invitation
    /// was **approved** by a GlobalAdmin (the
    /// <see cref="ResidentInviteSetting.OnWithApproval"/> mode): the row
    /// transitioned <see cref
    /// "Kumunita.Core.Identity.EmailInvitationStatus.PendingApproval"/> →
    /// <see cref="Kumunita.Core.Identity.EmailInvitationStatus.Pending"/>
    /// (the <see cref
    /// "Kumunita.Core.Identity.IInvitationService.ApproveAsync"/> lane),
    /// and the resident inviter hears back that their invitation is now
    /// usable (the A08 <c>?invite=</c> sign-up gate accepts it). The
    /// <see cref="InvitationAccepted"/> precedent (A10) — the resident-
    /// facing nudge, the body carries the invited email (no PII beyond the
    /// already-invited address), the linkPath
    /// <c>/account/invite</c> (the A12 resident surface). Emitter:
    /// <see cref="Kumunita.Core.Identity.InvitationService.ApproveAsync"/>
    /// (best-effort, the D5 posture — the <c>invitation.approve</c> audit
    /// row is the durable record). One row per (invitation, inviter) — the
    /// stable idempotency key
    /// <c>notification:invitation.approved:{invitationId}</c>.
    /// </summary>
    public const string InvitationApproved = "invitation.approved";

    /// <summary>A to-do was assigned to the resident (person-only; wired, U04).</summary>
    public const string TodoAssign = "todo.assign";

    /// <summary>
    /// A new resident signed up (an <b>admin-lane</b> kind — the recipient is a
    /// <c>GlobalAdmin</c>, not the signing-up resident; wired by ADR 0077's
    /// <c>IdentityService.RegisterAsync</c> emitter, gated by the instance
    /// <c>NotifyAdminsOnSignup</c> flag). One of the thirteen kinds; the other
    /// twelve are the resident-facing wired kinds (including ADR 0083's
    /// <c>group.added</c> / <c>group.invite</c>) + the reserved
    /// <c>post.mention</c> + <c>account.verified</c>.
    /// </summary>
    public const string AccountSignup = "account.signup";

    /// <summary>
    /// A resident verified their account (an <b>admin-lane</b> kind — the
    /// recipient is a <c>GlobalAdmin</c>, not the verifying resident; wired by
    /// ADR 0077's <c>IdentityService.VerifyWithTokenAsync</c> emitter, gated by
    /// the instance <c>NotifyAdminsOnSignup</c> flag). One of the thirteen kinds.
    /// </summary>
    public const string AccountVerified = "account.verified";

    /// <summary>
    /// IMPROVE-UX A14 — a resident **requested** a higher per-user storage
    /// quota (the "My storage" page's "Request more space" button; the
    /// <c>account.storage_remaining_note</c> promise now has a seam). An
    /// <b>admin-lane</b> kind — the recipient is a <c>GlobalAdmin</c>, not
    /// the requesting resident (the <see cref="AccountSignup"/> /
    /// <see cref="AccountVerified"/> / <see cref="ReportQueued"/>
    /// admin-lane precedent, which also trail the resident-facing kinds in
    /// <see cref="Known"/>). Emitter:
    /// <see cref="Kumunita.Core.Identity.IIdentityService
    /// .RequestStorageQuotaIncreaseAsync"/> (best-effort, the ADR 0077 D5
    /// posture — the request being made is the durable fact; a notify-lane
    /// failure is swallowed + logged, and a fresh instance with no GlobalAdmin
    /// is a no-op). One row per GlobalAdmin (the per-recipient idempotency
    /// key <c>notification:storage.request:{subjectId}:{adminId}</c>, the
    /// ADR 0077 fan-out shape — a repeat request does not re-flood the same
    /// admin); the body carries the requesting resident (display name /
    /// email — the admin knows *who* is asking), <c>LinkPath =
    /// /admin/accounts/{subjectId}</c> (the account-detail surface the A15
    /// per-resident quota override will extend).
    /// </summary>
    public const string StorageRequest = "storage.request";

    /// <summary>
    /// IMPROVE-UX O04 (D8) — a T4 mail-alarm breach (<see
    /// cref="MailAlarmsService.EvaluateAsync"/>'s
    /// <see cref="MailAlarmThresholdPolicy.Build"/> returned a non-null
    /// <see cref="AlertEvent"/>) is announced to the <c>GlobalAdmin</c>s. An
    /// <b>admin-lane</b> kind — the recipients are the <c>GlobalAdmin</c>s,
    /// not a resident (the <see cref="StorageRequest"/> / <see
    /// cref="AccountSignup"/> / <see cref="AccountVerified"/> admin-lane
    /// precedent, which also trail the resident-facing kinds in
    /// <see cref="Known"/>). The D8 decision (E10): a mail-alarm breach
    /// reaches the operator over the existing e-mail channel
    /// (<see cref="Kumunita.Core.IAlertSink"/> → <c>SupportEmailAlertSink</c>)
    /// <b>and</b> a second, independent inbox channel — because the very SMTP
    /// relay that failed may be what tripped the alarm (the E10 / D8 concern:
    /// "SMTP may be what failed, so e-mail is unreliable"). Always-on
    /// (NOT in <see cref="OptInKinds"/> — the resident cannot toggle an
    /// admin-lane kind off). Emitter: the
    /// <c>Kumunita.Web.SideEffects.MailAlarmsHandler.Handle</c> Web layer
    /// (the best-effort A14 / ADR 0077 D5 posture — a missing emitter, a
    /// fresh instance with no GlobalAdmin, or an emit error is swallowed +
    /// logged; the e-mail leg is the existing channel, this is the additive
    /// inbox leg). One row per GlobalAdmin (the per-recipient idempotency key
    /// <c>notification:ops.alarm:{fireMinute}:{adminId}</c> — stable per
    /// fire-minute, the "still broken, still loud" re-fire semantics; the T4
    /// gate re-fires every tick while breached, and the key dedupes within the
    /// same minute so a persistent breach yields one row per 1-h tick); the
    /// body carries the <see cref="AlertEvent.Subject"/> (counts + threshold,
    /// **no PII** — the suppressed e-mails stay in the DB, the
    /// <see cref="Kumunita.Core.Identity.SuppressedAddress"/> document),
    /// <c>LinkPath = /admin/status</c> (the O02 page, where the full row set
    /// is rendered).
    /// </summary>
    public const string OpsAlarm = "ops.alarm";

    // ── ADR 0084 — per-target subscription kinds ─────────────────────────

    /// <summary>
    /// ADR 0084 — a new announcement was published. Recipient universe: the
    /// target community's members (for a community-scoped announcement) or,
    /// for a flat/public announcement, every verified resident. The emitter
    /// consults <see cref="NotificationService.IsSubscriptionEnabledAsync"/>
    /// to resolve the recipient's effective choice (opt-IN default: the kind
    /// is disabled until the resident stores an explicit
    /// <c>NotificationSubscription.Enabled = true</c> row for the target).
    /// </summary>
    public const string Announcement = "announcement";

    /// <summary>
    /// ADR 0084 — a new post appeared in a community the resident is a member
    /// of. Recipient universe: the community's members, excluding the author.
    /// Opt-OUT default (same shape as <see cref="GroupPost"/>): enabled until
    /// the resident stores an explicit <c>Enabled = false</c> row for the
    /// target community id.
    /// </summary>
    public const string CommunityPost = "community.post";

    /// <summary>
    /// ADR 0084 — a new page was added under a parent page. Recipient universe:
    /// the parent page's subscribers (the subscription target is the parent
    /// page's id). Opt-IN default: disabled until the resident stores an
    /// explicit <c>Enabled = true</c> row for the target parent-page id.
    /// </summary>
    public const string PageChild = "page.child";

    /// <summary>
    /// ADR 0084 — the set of kinds that default to <b>disabled</b> (opt-IN):
    /// the kind's default is off until the resident explicitly enables it with
    /// an <c>Enabled = true</c> subscription row. The complement of this set
    /// (the kinds not in <c>OptInKinds</c>) default to <b>enabled</b> (opt-OUT):
    /// the kind is on until the resident explicitly disables it with an
    /// <c>Enabled = false</c> row. <see cref="NotificationService
    /// .IsSubscriptionEnabledAsync"/> consults this table to resolve the
    /// effective default for a given kind.
    /// </summary>
    // ── M9 — direct 1:1 messaging (ADR 0105) ─────────────────────────

    /// <summary>
    /// M9 (ADR 0105, U03) — the recipient of a direct 1:1 message gets a
    /// nudge through the M6 lane (D6). Opt-OUT default (not in
    /// <see cref="OptInKinds"/>): the kind is enabled until the resident
    /// stores an explicit <c>Enabled = false</c> row (the resident-facing
    /// posture — the same shape as <c>group.post</c> / <c>post.reply</c>).
    /// The emitter is <see cref="Messaging.MessagingService".SendAsync}/>
    /// (the ADR 0105 D6 shape: idempotency key
    /// <c>notification:message.new:{messageId}</c>, <c>LinkPath =
    /// /messages/{conversationId}</c>, <c>targetId = null</c>).
    /// </summary>
    public const string MessageNew = "message.new";

    // ── M36 (ADR 0165) — the cross-surface @mention kinds ──────────────────
    // ADR 0165 (M36·3) — the reserved <c>post.mention</c> kind (above) goes
    // live and six sibling kinds join the closed vocabulary, one per
    // additional in-scope surface (the Part 2.3 lane→kind→path table). All
    // seven mention kinds are **resident-facing, opt-OUT** (not in
    // <see cref="OptInKinds"/> — the ADR 0076 D2 posture, same as
    // <see cref="PostReply"/> / <see cref="GroupPost"/>): enabled until the
    // resident stores an explicit <c>Enabled = false</c> row. The emitter is
    // the per-surface mention-emitter step (the
    // <see cref="Mentions.IMentionService"/>-resolved recipient loop) in the
    // surface's publishing lane (the per-recipient idempotency key
    // <c>notification:{kind}:{contentId}:{recipientId}</c>, M36·4).

    /// <summary>
    /// M36 (ADR 0165, M36·3) — a group post (or its reply) mentions the
    /// resident. Resident-facing, opt-OUT. Emitter: the
    /// <see cref="Posts.PostService"/> group-post + group-post-reply mention
    /// steps (the Part 2.3 lane 3 / lane 4).
    /// </summary>
    public const string GroupPostMention = "group.post.mention";

    /// <summary>
    /// M36 (ADR 0165, M36·3) — a page's body mentions the resident.
    /// Resident-facing, opt-OUT. Emitter: the
    /// <see cref="Pages.PageService"/> create-lane mention step (Part 2.3
    /// lane 5).
    /// </summary>
    public const string PageMention = "page.mention";

    /// <summary>
    /// M36 (ADR 0165, M36·3) — an event's body mentions the resident.
    /// Resident-facing, opt-OUT. Emitter: the
    /// <see cref="Events.EventService"/> create-lane mention step (Part 2.3
    /// lane 6).
    /// </summary>
    public const string EventMention = "event.mention";

    /// <summary>
    /// M36 (ADR 0165, M36·3) — a to-do comment's body mentions the resident.
    /// Resident-facing, opt-OUT. Emitter: the
    /// <see cref="Projects.ProjectService.CreateTodoCommentAsync"/> mention
    /// step (Part 2.3 lane 7).
    /// </summary>
    public const string TodoMention = "todo.mention";

    /// <summary>
    /// M36 (ADR 0165, M36·3) — an announcement's body mentions the resident.
    /// Resident-facing, opt-OUT. Emitter: the
    /// <see cref="Announcements.AnnouncementService"/> publish-lane mention
    /// step (Part 2.3 lane 8 — draft-gated, M36·8).
    /// </summary>
    public const string AnnouncementMention = "announcement.mention";

    /// <summary>
    /// M36 (ADR 0165, M36·3) — a direct 1:1 message's body mentions the
    /// resident. Resident-facing, opt-OUT. Emitter: the
    /// <see cref="Messaging.MessagingService.SendAsync"/> mention step (Part
    /// 2.3 lane 9).
    /// </summary>
    public const string MessageMention = "message.mention";

    // ── Group messaging lane — the N:1 generalization of the M9 1:1 kinds ──

    /// <summary>
    /// Group messaging lane — a participant of a group thread (other than the
    /// sender) gets a nudge through the M6 lane. Resident-facing, opt-OUT
    /// default (the same posture as <see cref="MessageNew"/> / <c>group.post</c>).
    /// The emitter is <see cref="Kumunita.Core.GroupMessaging
    /// .GroupMessagingService"/>.SendAsync/ (the idempotency key
    /// <c>notification:group.message.new:{messageId}</c>, <c>LinkPath =
    /// /group-messages/{conversationId}</c>, <c>targetId = null</c>).
    /// </summary>
    public const string GroupMessageNew = "group.message.new";

    /// <summary>
    /// Group messaging lane — a group thread's body mentions the resident.
    /// Resident-facing, opt-OUT (the M36 posture, generalized to the group
    /// surface). Emitter: the <see cref="Kumunita.Core.GroupMessaging
    /// .GroupMessagingService"/>.SendAsync/ mention step.
    /// </summary>
    public const string GroupMessageMention = "group.message.mention";

    /// <summary>
    /// Group messaging invitation lane — a resident has been invited to join
    /// a group-message thread (they must accept or decline before becoming
    /// a participant). Resident-facing, opt-OUT. The emitter is
    /// <see cref="Kumunita.Core.GroupMessaging
    /// .GroupMessagingService"/>.OpenGroupAsync / AddMembersAsync (the
    /// idempotency key
    /// <c>notification:group.message.invite:{conversationId}:{inviteeId}</c>,
    /// <c>LinkPath = /group-messages/{conversationId}</c>,
    /// <c>AcceptPath = /group-messages/{conversationId}/invitations/accept</c>,
    /// <c>DeclinePath = /group-messages/{conversationId}/invitations/decline</c>).
    /// </summary>
    public const string GroupMessageInvite = "group.message.invite";

    // ── GU community-approval lane — the guardian-facing pair ─────────────

    /// <summary>
    /// GU community-approval lane — a group owner (or GlobalAdmin) invited a
    /// **supervised child** to join a group. The recipient is the child's
    /// <b>guardian</b> (one row per active <c>GuardianLink</c>), not the
    /// child. The notification's <see cref="Kumunita.Core.Notifications
    /// .Notification.LinkPath"/> points at the child's manage-child page
    /// (where the guardian sees the pending list + the approve/reject
    /// buttons); <c>AcceptPath</c> / <c>DeclinePath</c> point at the same
    /// page (the inbox button + the email link both deep-link there).
    /// Opt-OUT default (the resident-facing posture, like
    /// <see cref="GroupInvite"/>).
    /// </summary>
    public const string GuardianGroupInvite = "guardian.group_invite";

    /// <summary>
    /// GU community-approval lane — an admin (or community moderator) added
    /// a **supervised child** to a community. The recipient is the child's
    /// <b>guardian</b> (one row per active <c>GuardianLink</c>), not the
    /// child. The notification's <see cref="Kumunita.Core.Notifications
    /// .Notification.LinkPath"/> points at the child's manage-child page
    /// (where the guardian sees the pending community-membership request +
    /// the approve/reject buttons); <c>AcceptPath</c> / <c>DeclinePath</c>
    /// point at the same page (the inbox button + the email link both
    /// deep-link there). Opt-OUT default (the resident-facing posture, like
    /// <see cref="GroupInvite"/>).
    /// </summary>
    public const string GuardianCommunityInvite = "guardian.community_invite";

    /// <summary>
    /// GA (ADR 0038 §F) — the acceptance lane: an existing guardian has
    /// <b>assigned</b> the resident as a co-guardian for one of their
    /// supervised children. The recipient is the <b>assigned</b> guardian
    /// (the assignee), not the child. The notification's
    /// <see cref="Kumunita.Core.Notifications.Notification.LinkPath"/>
    /// points at the assignee's <c>/me/children</c> Index page (where the
    /// pending-requests card shows the Accept / Decline actions); no
    /// <c>AcceptPath</c> / <c>DeclinePath</c> (the actions are form-POST
    /// with a consent block, not link-clickable — the ADR 0038 §F
    /// acceptance step is deliberate, not a one-click). Opt-OUT default
    /// (the resident-facing posture, like <see cref="GroupInvite"/>).
    /// Emitter: <see cref="Kumunita.Core.UserInfo.UserInfoService"/> via
    /// <see cref="Kumunita.Core.UserInfo.IUserInfoService
    /// .AssignGuardianLinkAsync"/> (the ADR 0038 §F supersession of the
    /// "no email notification" deferral).
    /// </summary>
    public const string GuardianAssign = "guardian.assign";

    // ── The lane — the guardian's event-attendance lanes ────────────────────

    /// <summary>
    /// The lane (<see cref="Kumunita.Core.UserInfo.EventRsvpMode
    /// .GuardianApproves"/> posture) — a supervised child asked to attend an
    /// event (their own RSVP self-lane was refused and a
    /// <see cref="Kumunita.Core.Events.GuardianEventRequest"/> row was stored
    /// instead). The recipient is the child's <b>guardian</b> (one row per
    /// active <c>GuardianLink</c>), not the child. The notification's
    /// <see cref="Kumunita.Core.Notifications.Notification.LinkPath"/> points
    /// at the child's manage-child page (where the pending event-attendance
    /// list + the approve/deny buttons live); <c>AcceptPath</c> /
    /// <c>DeclinePath</c> point at the same page (the inbox button + the email
    /// link both deep-link there, the <see cref="GuardianGroupInvite"/>
    /// shape). Opt-OUT default (the resident-facing posture, like
    /// <see cref="GuardianGroupInvite"/>).
    /// </summary>
    public const string GuardianEventRequest = "guardian.event_request";

    /// <summary>
    /// The lane (<see cref="Kumunita.Core.UserInfo.EventRsvpMode
    /// .GuardianNotifies"/> posture) — a supervised child attended / changed
    /// their attendance on an event through their own (allowed) RSVP
    /// self-lane, and every active guardian is told (the auto-approve + veto
    /// posture: the child's attendance already stands; the notification is
    /// the guardian's window to <see
    /// cref="Kumunita.Core.Events.IEventService.GuardianVetoEventRsvpAsync" />
    /// it). The recipient is the child's <b>guardian</b> (one row per active
    /// <c>GuardianLink</c>), not the child. The notification's
    /// <see cref="Kumunita.Core.Notifications.Notification.LinkPath"/> points
    /// at the event detail page (where the child's current RSVP is shown);
    /// no <c>AcceptPath</c> / <c>DeclinePath</c> (the veto is a form-POST on
    /// the manage-child page, not a one-click — the ADR 0038 §F shape).
    /// Opt-OUT default (the resident-facing posture, like
    /// <see cref="GuardianGroupInvite"/>).
    /// </summary>
    public const string GuardianEventRsvp = "guardian.event_rsvp";

    // ── The managed-account notification lane (ADR 0308 D2/D3) ────────────

    /// <summary>
    /// IMPROVE-SOCIETY (ADR 0308 D2) — a resident <b>requested</b> a managed
    /// account for an adult (<see
    /// cref="Kumunita.Core.UserInfo.IManagedAccountService.RequestAsync"/>).
    /// An <b>admin-lane</b> kind — the recipient is a <c>GlobalAdmin</c>, not
    /// the requesting resident (the <see cref="StorageRequest"/> / <see
    /// cref="AccountSignup"/> admin-lane precedent, which also trail the
    /// resident-facing kinds in <see cref="Known"/>). Best-effort (the ADR
    /// 0077 D5 posture — the request being made is the durable fact; a notify
    /// failure is swallowed + logged). Emitter:
    /// <see cref="Kumunita.Core.UserInfo.ManagedAccountService.RequestAsync"/>
    /// (one row per GlobalAdmin — the per-recipient idempotency key
    /// <c>notification:managed.request:{requestId}:{adminId}</c>, the ADR
    /// 0077 fan-out shape; the body carries the requested person's display
    /// name — the admin knows *who* is being requested; <c>LinkPath =
    /// /admin/managed-accounts</c>, the approve queue).
    /// </summary>
    public const string ManagedRequest = "managed.request";

    /// <summary>
    /// IMPROVE-SOCIETY (ADR 0308 D2) — the managed-account request the
    /// requesting resident made was <b>decided</b> (approved or declined by a
    /// GlobalAdmin; <see
    /// cref="Kumunita.Core.UserInfo.IManagedAccountService.ApproveAsync"/> /
    /// <see cref="Kumunita.Core.UserInfo.IManagedAccountService.DeclineAsync"/>).
    /// Resident-facing (the requester is a resident), opt-OUT default (not in
    /// <see cref="OptInKinds"/> — the same posture as <see
    /// cref="GuardianGroupInvite"/>). Best-effort (the ADR 0077 D5 posture —
    /// the resolved request row is the durable fact). Emitter: the same two
    /// seams above (one row to the requester — the idempotency key
    /// <c>notification:managed.decided:{requestId}</c>; the body carries the
    /// requested person's display name; <c>LinkPath =
    /// /managed-accounts/request</c>, the resident's request form — there is
    /// no resident-facing "my requests" page yet, so the link points at the
    /// form that exists).
    /// </summary>
    public const string ManagedDecided = "managed.decided";

    /// <summary>
    /// IMPROVE-SOCIETY (ADR 0308 D3) — a helper grant's 30-days-before-<c>To</c>
    /// renewal window opened (the scheduled <c>HelperRenewalTick</c> read —
    /// "renewal is deliberate, not silent"). The recipients are the grant's
    /// <b>helper</b> (the delegate) + the <c>GlobalAdmin</c>s, one row per
    /// recipient (the per-recipient idempotency key
    /// <c>notification:helper.renewal:{grantId}:{recipientId}</c> — the key
    /// carries the grant id and the renewal date, so a renewed grant opens a
    /// fresh window and re-emits; a deduped re-run is a no-op). The body
    /// carries the managed account's display name + the renewal date;
    /// <c>LinkPath = /admin/managed-accounts</c> (the queue's helper list —
    /// the renewal column). Opt-OUT default (not in <see cref="OptInKinds"/>).
    /// </summary>
    public const string HelperRenewal = "helper.renewal";

    // ── IS29 (ADR 0299 §4, D10) — the operator-lane transparency kind ──────

    /// <summary>
    /// IS29 (ADR 0299 §4, D10 — owner decision 2026-11-06) — a **full**
    /// instance export (the operator-gated <c>Full</c> scope of the
    /// <see cref="Kumunita.Core.Portability.PortabilityService"/> export) was
    /// authorised by the operator. Every non-guest resident receives one inbox
    /// row; the body carries the date + the operator authorisation and **no
    /// actor name / id** (the kind label
    /// <c>notifications.kind.instance.full-export</c> is the resident-facing
    /// text).
    /// <para>
    /// Deliberately **not** in <see cref="Known"/>: the closed <c>Known</c>
    /// set is the resident's preference-toggle vocabulary (the 31-kind
    /// settings page; ADR 0076 D2), and this is a one-time system
    /// transparency notice, not a toggleable lane.
    /// </para>
    /// </summary>
    public const string InstanceFullExport = "instance.full-export";

    public static readonly IReadOnlySet<string> OptInKinds = new HashSet<string>(StringComparer.Ordinal)
    {
        Announcement, PageChild,
    };

    /// <summary>
    /// The ordered, closed kind set (for the settings toggles + the <c>kw-l</c>
    /// key table). Order is the settings page's canonical display order.
    /// The admin-lane kinds (<c>account.signup</c> / <c>account.verified</c>,
    /// ADR 0077, and <c>storage.request</c>, IMPROVE-UX A14) are appended
    /// last — they are a separate lane (the recipient is a GlobalAdmin, not
    /// the resident whose inbox the resident-facing kinds serve), so they
    /// trail the resident-facing kinds.
    /// </summary>
    public static IReadOnlyList<string> Known { get; } =
    [
        PostReply, PostMention, GroupPost, GroupAdded, GroupInvite,
        EventRsvp, EventReminder,
        ReportFiled, ReportAssigned, ReportResolved, ReportQueued,
        IssueResolved, InvitationAccepted, InvitationApproved, TodoAssign,
        // The two admin-lane kinds (account.signup / account.verified, ADR
        // 0077) are appended last — they are a separate lane (the recipient is a
        // GlobalAdmin, not the resident whose inbox the resident-facing kinds
        // serve), so they trail the resident-facing kinds. ReportQueued
        // (ADR 0303) is also an admin-lane kind (its recipients are the standing
        // moderators / GlobalAdmins, not the reporter) but it sits with the
        // report cluster (report.filed / report.assigned / report.resolved) it
        // belongs to semantically — the report cluster is the moderator-facing
        // loop A05 closes, distinct from the signup-lane pair. StorageRequest
        // (IMPROVE-UX A14) joins the signup-lane pair as a third admin-lane
        // kind (the resident's storage-quota request, recipient a GlobalAdmin).
        // OpsAlarm (IMPROVE-UX O04) is the fourth admin-lane kind: the T4
        // mail-alarm breach announcement to the GlobalAdmins (the D8 second
        // channel — the E10 "SMTP may be what failed, so email is unreliable"
        // fix).
        AccountSignup, AccountVerified, StorageRequest, OpsAlarm,
        Announcement, CommunityPost, PageChild, MessageNew,
        // M36 (ADR 0165, M36·3) — the six sibling mention kinds (the reserved
        // post.mention is already at the top of this set). Resident-facing,
        // opt-OUT; grouped with the other core resident-facing kinds, ahead
        // of the guardian / admin-adjacent lane that trails them.
        GroupPostMention, PageMention, EventMention,
        TodoMention, AnnouncementMention, MessageMention,
        // Group messaging lane — the N:1 generalization of the M9 1:1 kinds
        // (MessageNew / MessageMention). Resident-facing, opt-OUT; grouped
        // with the M9 pair they generalize. GroupMessageInvite is the
        // invitation lane (the N:1 analogue of GroupInvite for chat threads).
        GroupMessageNew, GroupMessageMention, GroupMessageInvite,
        GuardianGroupInvite, GuardianCommunityInvite, GuardianAssign,
        GuardianEventRequest, GuardianEventRsvp,
        // The managed-account notification lane (ADR 0308 D2/D3): managed.request
        // is an admin-lane kind (the recipient is a GlobalAdmin, so it trails the
        // resident-facing kinds with the other admin-lane kinds); managed.decided
        // and helper.renewal are resident-facing (the requester / the helper).
        ManagedRequest, ManagedDecided, HelperRenewal,
    ];
}
