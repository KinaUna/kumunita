using Kumunita.Core.Identity;

namespace Kumunita.Core.UserInfo;

/// <summary>
/// The managed-account request lane (ADR 0308 D2): a resident requests a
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
}