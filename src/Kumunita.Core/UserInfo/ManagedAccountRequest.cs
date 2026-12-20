using Kumunita.Core.Privacy;

namespace Kumunita.Core.UserInfo;

/// <summary>
/// The lifecycle state of a <see cref="ManagedAccountRequest"/> row (the
/// managed-account request lane, ADR 0308 D2).
/// <para>
/// <c>Pending → { Approved, Declined }</c>; a re-request after any resolution
/// resets the row back to <c>Pending</c> (the <see cref="CommunityMembershipRequestStatus"/>
/// state-machine shape). Any other transition is invalid and the service throws
/// <see cref="InvalidOperationException"/> (the Web maps that to an error
/// message, never a 500). For a <b>child</b>, the guardian lane applies
/// unchanged — no approval needed (this lane is the adult-request shape).
/// </para>
/// </summary>
public enum ManagedAccountRequestStatus
{
    Pending,
    Approved,
    Declined
}

/// <summary>
/// One row per <b>managed-account request</b> — the pending-approval state for
/// a resident requesting a managed account for an adult (ADR 0308 D2; the
/// <see cref="CommunityMembershipRequest"/> lane shape: the request is history,
/// the live rows — the managed account + the helper grant — are the fact,
/// written by the approve lane; the row records only the created account's
/// id, the erasure link).
/// <c>ManagedAccountRequestStatus</c> is the single state field; the business
/// key is <c>RequesterId</c> (one row per requesting resident — a resident
/// cannot request two managed accounts through this lane; the requested person
/// is a display-name attribute of the pending request, not a second key),
/// enforced by the unique index in <see cref="CoreDocTypes"/>'s <c>Configure</c>
/// — <see cref="Id"/> is the surrogate PK for clean Marten identity.
/// <para>
/// The "who did what, via what standing" fact is on the
/// <see cref="Authorization.AccessAudit"/> rows
/// (<c>managed-account.request</c> / <c>managed-account.approve</c> /
/// <c>managed-account.decline</c>, <c>TargetKind</c> "managed_account_request"),
/// same lane as the <c>community.membership.*</c> audit family (invariant C-3:
/// the state write + its audit row are one commit). The approve lane's account
/// + grant steps carry the managed-account-creation and delegation-grant audit
/// rows on their own seams.
/// </para>
/// </summary>
[DataClass(DataClassKind.AuditModeration, Erasure.Pseudonymize, ExportScope.Never,
    reason: "ADR 0308 D2 / FD7: the consent record (attestation, dates, approving admin) survives its requester pseudonymised under audit retention; the row is deleted only with the managed account it produced",
    principalField: "RequesterId")]
public sealed class ManagedAccountRequest
{
    /// <summary>Surrogate PK; <see cref="RequesterId"/> is the business key
    /// (the <see cref="CommunityMembershipRequest"/> precedent, minus the second
    /// key — the requested person has no account yet).</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>The requesting resident (the row's actor — the person who will
    /// hold the helper grant if the request is approved).</summary>
    public string RequesterId { get; set; } = string.Empty;

    /// <summary>The requested person's display name (the managed account's
    /// <see cref="Kumunita.Core.UserInfo.Profile.DisplayName"/> will carry it —
    /// the managed account does not exist until approve).</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>The requester's consent attestation timestamp (the resident
    /// attested the managed person consented, ADR 0308 D2).</summary>
    public DateTimeOffset ConsentAttested { get; set; }

    /// <summary>The single state field (the
    /// <see cref="ManagedAccountRequestStatus"/> machine).</summary>
    public ManagedAccountRequestStatus Status { get; set; }

    public DateTimeOffset RequestedAt { get; set; }

    /// <summary>Set when the row leaves <see cref="ManagedAccountRequestStatus.Pending"/>
    /// (approve or decline); null while pending. A re-request clears both stamps
    /// back to the fresh <c>Pending</c> shape.</summary>
    public DateTimeOffset? ResolvedAt { get; set; }

    /// <summary>The acting GlobalAdmin's subject id that moved the row out of
    /// <see cref="ManagedAccountRequestStatus.Pending"/>; null while pending.
    /// The standing check (who may approve) lives with the caller — the seam
    /// records the admin id, it does not verify it.</summary>
    public string? ResolvedBy { get; set; }

    /// <summary>The managed account's subject id the approve lane created
    /// (null while <see cref="ManagedAccountRequestStatus.Pending"/> and on
    /// a decline — no account exists). The link that erases this consent
    /// record <i>with the managed account</i> (ADR 0308 D2 / FD7): erasing
    /// the requester pseudonymizes <see cref="RequesterId"/> and keeps the
    /// row for audit retention; erasing the managed account deletes it.</summary>
    public string? ManagedAccountId { get; set; }
}