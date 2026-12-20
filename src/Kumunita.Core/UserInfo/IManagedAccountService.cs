using Kumunita.Core.Identity;

namespace Kumunita.Core.UserInfo;
// (The managed-account lanes: the adult-request shape + the child-shape
// guardian lane + the data-rights request seam, ADR 0308 D1/D2/D3/FD7.)

/// <summary>
/// The managed-account lanes (ADR 0308): the adult-request shape (D2 — a
/// resident requests, a GlobalAdmin approves) and the child-shape guardian lane
/// (D2 — the guardian creates the managed account and IS its helper, no approval
/// needed).
/// <para>
/// The adult-request lane: a resident requests a
/// managed account for an adult, attesting consent; a GlobalAdmin approves or
/// declines. <b>Approve</b> is the two-seam composition this lane exists for —
/// the managed account itself (<see cref="IIdentityService.RegisterManagedAccountAsync"/>,
/// ADR 0308 D1: no password, cannot sign in, never mailed) plus the helper grant
/// (<see cref="IUserInfoService.CreateGrantAsync"/>, ADR 0308 D3: owner = the
/// managed account, delegate = the <b>requester</b>, scope = the fixed preset
/// narrowed by the approver's narrowing lever). The two land in one operation
/// (the same cross-store sequencing the invitation-accept lane uses — the EF
/// account first, the Marten-side state second); the approve step's audit rows
/// ride the grant + managed-account seams, not a second session.
/// <para>
/// The <b>standing check</b> (who may approve) lives with the <b>caller</b>: the
/// Core seam takes the acting admin's subject id as a parameter and records it on
/// the audit rows — no authorization policy is invented here (the same posture as
/// the grant write seams). For a <b>child</b>, the guardian lane applies
/// unchanged (no approval needed) — this lane is the adult-request shape only.
/// </para>
/// </summary>
public interface IManagedAccountService
{
    /// <summary>
    /// A resident requests a managed account for an adult (ADR 0308 D2): one
    /// <see cref="ManagedAccountRequest"/> row lands in <see cref="ManagedAccountRequestStatus.Pending"/>
    /// with one <c>managed-account.request</c> audit row (the
    /// <c>community.membership.request</c> verb shape). <b>No account, no grant,
    /// no mail</b> — the request stages nothing outward (the "never mailed"
    /// contract, ADR 0308 D1; the resident notification is the notification
    /// lane's business). A re-request after any resolution reuses the row and
    /// resets it to the fresh <c>Pending</c> shape (the resolve stamps cleared
    /// with it).
    /// </summary>
    /// <exception cref="ArgumentException">A required argument is blank.</exception>
    Task RequestAsync(string requesterId, string displayName, DateTimeOffset consentAttested);

    /// <summary>
    /// The GlobalAdmin approves (ADR 0308 D2): creates the managed account and the
    /// helper grant (owner = the managed account, delegate = the requester, scope =
    /// <see cref="HelperScope.Preset"/> narrowed by <paramref name="scope"/> via
    /// <see cref="HelperScope.Narrow"/> — the narrowable-only rule, ADR 0308 D3)
    /// and flips the row to <see cref="ManagedAccountRequestStatus.Approved"/>
    /// (resolved-at/by). Both steps are audited on the seam's own audit rows.
    /// </summary>
    /// <exception cref="InvalidOperationException">The request row does not exist,
    /// or is already resolved (a resolved row is an invalid transition — the
    /// state-machine precedent the Web maps to an error message, never a 500).</exception>
    /// <exception cref="ArgumentException">A scope entry is not part of the closed
    /// helper vocabulary (the grant seam's own validation).</exception>
    Task ApproveAsync(string id, string adminId, IReadOnlyCollection<string>? scope = null);

    /// <summary>
    /// The GlobalAdmin declines: flips the row to
    /// <see cref="ManagedAccountRequestStatus.Declined"/> with resolved-at/by
    /// and one <c>managed-account.decline</c> audit row. <b>Creates no account,
    /// no grant</b> (the done-when: decline creates nothing).
    /// </summary>
    /// <exception cref="InvalidOperationException">The request row does not exist,
    /// or is already resolved.</exception>
    Task DeclineAsync(string id, string adminId);

    /// <summary>
    /// The child-shape guardian lane (ADR 0308 D2 — "for a <b>child</b>, the
    /// guardian lane applies unchanged — no approval needed"): the guardian
    /// creates a <b>managed account</b> for a child without an email of their
    /// own and becomes its <b>helper</b>. Three derivative rows land, in the
    /// order the lanes sequence (the account first, then the rows that reference
    /// it): (1) the managed account via
    /// <see cref="Kumunita.Core.Identity.IIdentityService.RegisterManagedAccountAsync"/>
    /// (ADR 0308 D1 — no password, cannot sign in, never mailed; the
    /// <c>managed-account.create</c> audit row rides that seam); (2) the helper
    /// grant via <see cref="IUserInfoService.CreateGrantAsync"/> (ADR 0308 D3
    /// — owner = the managed account, delegate = the <b>guardian</b>, scope =
    /// the fixed <see cref="HelperScope.Preset"/>); (3) the
    /// <see cref="GuardianLink"/> via
    /// <see cref="IGuardianService.CreateGuardianLinkAsync"/> (the existing
    /// guardian lane, ADR 0028 — <b>controls over</b>, the opposite direction of
    /// delegation: the guardian link does NOT confer the acting-as standing, the
    /// grant does). The guardian IS the helper through the grant — the child
    /// exists with no email, and the guardian can act for it (the done-when).
    /// <para>
    /// <b>No email, by construction:</b> the managed account carries the
    /// synthetic <c>managed+{id}@kumunita.invalid</c> address only to satisfy
    /// Identity's <c>RequireUniqueEmail</c> — it is never mailed and the
    /// account cannot sign in. There is no email field on this seam.
    /// </para>
    /// <para>
    /// The <b>standing check</b> lives with the caller (the guardian lane's own
    /// formation rule — creation is the standing basis, ADR 0028 G·4): the seam
    /// takes the guardian's subject id as a parameter and records it; no
    /// authorization policy is invented here (the same posture as the grant write
    /// seams and <see cref="RequestAsync"/>).
    /// </para>
    /// </summary>
    /// <param name="guardianId">The acting guardian's subject id (the helper —
    /// the grant's delegate + the <c>GuardianLink.GuardianId</c>).</param>
    /// <param name="displayName">The child's display name (the managed
    /// account's <see cref="Profile.DisplayName"/>).</param>
    /// <returns>The created managed account's thin principal (its
    /// <see cref="Kumunita.Core.Identity.ThinPrincipal.SubjectId"/> is the
    /// child's subject id — the <c>childId</c> the derivative rows key on).</returns>
    /// <exception cref="ArgumentException">A required argument is blank.</exception>
    Task<ThinPrincipal> CreateManagedChildAsync(string guardianId, string displayName);

    /// <summary>
    /// The <c>/admin/managed-accounts</c> queue's read (ADR 0308 D2): the
    /// <b>pending</b> <see cref="ManagedAccountRequest"/> rows, oldest first —
    /// the standing check lives with the caller (the Web gate is
    /// <c>[Authorize(Roles = GlobalAdmin)]</c>, the same posture as the grant
    /// write seams: the seam records, it does not verify). The resolved rows
    /// (approved / declined) are history, not queue — the queue is the pending
    /// set only. One row per requesting resident (the unique business key on
    /// <c>RequesterId</c>), so the list never carries two rows for one resident.
    /// </summary>
    /// <exception cref="ArgumentException">The actor id is blank.</exception>
    Task<IReadOnlyList<ManagedAccountRequest>> GetPendingRequestsAsync(string adminId);

    /// <summary>
    /// The <c>/admin/managed-accounts</c> queue's <b>data-requests</b> read
    /// (ADR 0308 FD7 part 1): the <b>pending</b> <see cref="ManagedDataRequest"/>
    /// rows, oldest first — the GlobalAdmin's completion queue. The standing
    /// check lives with the caller (the Web gate is
    /// <c>[Authorize(Roles = GlobalAdmin)]</c>, the same posture as
    /// <see cref="GetPendingRequestsAsync"/>: the seam records, it does not
    /// verify). Completed rows are history, not queue. One row per ask, so
    /// the list carries every outstanding data right.
    /// </summary>
    /// <exception cref="ArgumentException">The actor id is blank.</exception>
    Task<IReadOnlyList<ManagedDataRequest>> GetPendingDataRequestsAsync(string adminId);

    /// <summary>
    /// The helper list for the <c>/admin/managed-accounts</c> queue (ADR 0308
    /// D3/D9): every live, unexpired, unrevoked <see cref="DelegationGrant"/>
    /// the platform holds, with the owner's display name resolved — the
    /// "list helpers + renewal dates" column. Read-only: no write, no audit
    /// row (a queue read, the same posture as the grant reads the account-menu
    /// "Act as …" list uses). Sorted by expiry ascending — the grant whose
    /// <see cref="DelegationGrant.To"/> is soonest (the renewal window opening)
    /// first; a null <c>To</c> (valid until revoked) sorts last.
    /// </summary>
    /// <exception cref="ArgumentException">The actor id is blank.</exception>
    Task<IReadOnlyList<HelperGrantSummary>> ListHelperGrantsAsync(string adminId);

    /// <summary>
    /// A helper or guardian asks a GlobalAdmin to export or delete a managed
    /// account's data (ADR 0308 FD7 part 1): one
    /// <see cref="ManagedDataRequest"/> row lands in
    /// <see cref="ManagedDataRequestStatus.Pending"/> with one
    /// <c>managed-account.data-action.request</c> audit row, in one commit
    /// (invariant C-3). <b>No export, no deletion, no mail</b> — the ask
    /// stages nothing outward; a GlobalAdmin carries it out with
    /// <see cref="CompleteDataActionAsync"/> (D3 stays intact: a helper
    /// never exports or deletes — <c>export</c> / <c>delete</c> are
    /// <c>Never</c> actions, so no grant scope can carry them).
    /// <para>
    /// The standing gate: the caller must be an <b>active helper</b> — a
    /// live grant owned by the managed account whose scope carries
    /// <see cref="HelperActionId.Read"/> (the acting-as resolution,
    /// <see cref="IUserInfoService.CanActForAsync"/>) — or the
    /// <b>guardian</b> — an active <see cref="GuardianLink"/> for the
    /// (guardian, managed account) pair (the GU formation standing, ADR
    /// 0028). Either standing asks; neither acts. A caller with neither is
    /// refused before any row lands (the refusal's record is the
    /// <c>delegation.resolve</c> row <see cref="IUserInfoService.CanActForAsync"/>
    /// writes for the failed helper probe).
    /// </para>
    /// </summary>
    /// <returns>The new request row's <see cref="ManagedDataRequest.Id"/>.</returns>
    /// <exception cref="UnauthorizedAccessException">The caller is neither an
    /// active helper of the managed account nor its guardian.</exception>
    /// <exception cref="ArgumentException">A required argument is blank.</exception>
    Task<string> RequestDataActionAsync(string requesterId, string managedAccountId, ManagedDataRequestKind kind);

    /// <summary>
    /// A GlobalAdmin carries out a <see cref="ManagedDataRequest"/> (ADR
    /// 0308 FD7 part 1): completes a Pending request by running the kind's
    /// resident seam — <c>Export</c> via
    /// <see cref="Kumunita.Core.Portability.IUserPortabilityService.ExportAsync"/>
    /// (the archive is returned to the admin), <c>Delete</c> via
    /// <see cref="Kumunita.Core.Identity.IIdentityService.DeleteAccountAsync"/>
    /// — then flips the row to <see cref="ManagedDataRequestStatus.Completed"/>
    /// (decided-at/by) with one <c>managed-account.data-action.complete</c>
    /// audit row. <b>The GlobalAdmin gate runs first</b> — a helper calling
    /// it is refused even if they requested it. A non-Pending request is an
    /// invalid transition.
    /// </summary>
    /// <returns>The completion record: the kind, and the export
    /// <see cref="Stream"/> for an <c>Export</c> (null for a <c>Delete</c>).</returns>
    /// <exception cref="UnauthorizedAccessException"><paramref name="adminId"/>
    /// is not a GlobalAdmin.</exception>
    /// <exception cref="InvalidOperationException">The request row does not
    /// exist, or is already resolved (a resolved row is an invalid
    /// transition).</exception>
    /// <exception cref="ArgumentException">A required argument is blank.</exception>
    Task<ManagedDataRequestCompletion> CompleteDataActionAsync(string id, string adminId);
}

/// <summary>
/// The outcome of <see cref="IManagedAccountService.CompleteDataActionAsync"/>
/// (ADR 0308 FD7 part 1): the kind that ran, and — for an
/// <c>Export</c> — the managed account's archive stream for the admin to
/// serve; a <c>Delete</c> completion carries no stream.
/// </summary>
public sealed record ManagedDataRequestCompletion(
    ManagedDataRequestKind Kind,
    Stream? Archive);
