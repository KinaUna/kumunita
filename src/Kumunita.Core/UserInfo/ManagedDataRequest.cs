using Kumunita.Core.Privacy;

namespace Kumunita.Core.UserInfo;

/// <summary>
/// The kind of data right a <see cref="ManagedDataRequest"/> asks a
/// GlobalAdmin to carry out for a managed account (ADR 0308 FD7 part 1):
/// export the account's archive, or delete the account.
/// </summary>
public enum ManagedDataRequestKind
{
    Export,
    Delete
}

/// <summary>
/// The lifecycle state of a <see cref="ManagedDataRequest"/> row.
/// <para>
/// <c>Pending → Completed</c>: a request lands Pending and a GlobalAdmin
/// completes it (the export or deletion runs, the row is decided). Any other
/// transition is invalid and the service throws
/// <see cref="InvalidOperationException"/> (the
/// <see cref="ManagedAccountRequestStatus"/> state-machine precedent). A
/// re-request after completion is a fresh row — no unique index, one row
/// per request.
/// </para>
/// </summary>
public enum ManagedDataRequestStatus
{
    Pending,
    Completed
}

/// <summary>
/// One row per <b>data-rights request</b> for a managed account — a helper
/// or guardian asks a GlobalAdmin to export or delete the managed person's
/// data (ADR 0308 FD7 part 1; the <see cref="ManagedAccountRequest"/> lane
/// shape). The row is the record that a data right was exercised: a helper
/// never exports or deletes themselves (ADR 0308 D3 — <c>export</c> /
/// <c>delete</c> are <c>Never</c> actions, so no grant scope can carry
/// them); the helper or guardian <i>asks</i>, and the GlobalAdmin <i>acts</i>.
/// <para>
/// <see cref="ManagedDataRequestStatus"/> is the single state field; the
/// business key is the request's own <see cref="Id"/> (no unique index —
/// each ask is a fresh row). The "who did what, via what standing" fact is
/// on the <see cref="Authorization.AccessAudit"/> rows
/// (<c>managed-account.data-action.request</c> /
/// <c>managed-account.data-action.complete</c>, <c>TargetKind</c>
/// "managed_data_request"), same lane as the <c>managed-account.*</c>
/// audit family (invariant C-3: the state write + its audit row are one
/// commit). The export's own <c>portability.export</c> row rides the
/// <c>IUserPortabilityService</c> seam on top of the completion row.
/// <para>
/// Erasure (ADR 0308 FD7 part 2): <c>ResidentAccountRowsEraser</c> block 17
/// — erasing the <b>requester</b> pseudonymizes <see cref="RequestedById"/>
/// (the row stays under audit retention, the <see cref="ManagedAccountRequest"/>
/// consent-record precedent); erasing the <b>managed account</b> deletes the
/// row with it.
/// </para>
/// </para>
/// </summary>
[DataClass(DataClassKind.AuditModeration, Erasure.Pseudonymize, ExportScope.Never,
    reason: "ADR 0308 FD7: the record that a managed account's data right was exercised survives its requester pseudonymised under audit retention; the row is deleted only with the managed account (the ManagedAccountRequest consent-record precedent)",
    principalField: "RequestedById")]
public sealed class ManagedDataRequest
{
    /// <summary>Surrogate PK — one row per request (re-requests are new rows).</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>The data right asked for: export the archive, or delete the account.</summary>
    public ManagedDataRequestKind Kind { get; set; }

    /// <summary>The managed account whose data is the request's subject.</summary>
    public string ManagedAccountId { get; set; } = string.Empty;

    /// <summary>The resident who asked (an active helper or the guardian of
    /// the managed account) — the row's actor.</summary>
    public string RequestedById { get; set; } = string.Empty;

    /// <summary>The single state field (the
    /// <see cref="ManagedDataRequestStatus"/> machine).</summary>
    public ManagedDataRequestStatus Status { get; set; }

    public DateTimeOffset RequestedAt { get; set; }

    /// <summary>Set when the row leaves <see cref="ManagedDataRequestStatus.Pending"/>
    /// (the GlobalAdmin's completion); null while pending.</summary>
    public DateTimeOffset? DecidedAt { get; set; }

    /// <summary>The GlobalAdmin's subject id that completed the request;
    /// null while pending.</summary>
    public string? DecidedBy { get; set; }
}
