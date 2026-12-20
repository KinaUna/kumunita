using System.ComponentModel.DataAnnotations;
using Kumunita.Core.UserInfo;

namespace Kumunita.Web.Models;

/// <summary>
/// The resident "Request a managed account for someone" form (ADR 0308 D2 —
/// the adult-request shape: a resident requests, a GlobalAdmin approves).
/// Bound via <c>[FromForm]</c> on <c>ManagedAccountsController.Request</c>.
/// The <b>requester</b> is never form-bound — it is minted by the Web layer
/// from <c>KumunitaPrincipal.SubjectId(User)</c> (the single identity source,
/// the <c>AddChildForm</c> precedent) and passed as the <c>requesterId</c>
/// argument to the Core seam <see cref="IManagedAccountService.RequestAsync"/>.
/// <see cref="DisplayName"/> is the requested person's display name (the
/// managed account's <c>Profile.DisplayName</c> carries it once approved).
/// <see cref="ConsentAttested"/> is the requester's consent attestation: the
/// requester attests the managed person consented to the managed account (the
/// paper consent template lives in governance docs, ADR 0308 D2). Like
/// <c>AddChildForm.GuardianConsent</c>, a bare <c>[Required]</c> on a bool
/// accepts <c>false</c>, so the controller checks it explicitly.
/// </summary>
public sealed class ManagedAccountRequestForm
{
    [Required, MaxLength(100)]
    [Display(Name = "Display name")]
    public string? DisplayName { get; set; }

    [Required]
    [Display(Name = "Consent attestation")]
    public bool ConsentAttested { get; set; }
}

/// <summary>
/// The <c>/admin/managed-accounts</c> queue view model (ADR 0308 D2 — the
/// GlobalAdmin's control plane over the managed-account request lane): the
/// <b>pending</b> request rows (the queue), each row carrying the requester's
/// display name + the requested person's display name + the requested-at, and
/// the <b>approve form's closed helper vocabulary</b> — the action ids the
/// approver may narrow the fixed preset with (the narrowable-only lever, ADR
/// 0308 D3). Read-model only: the writes go through
/// <see cref="IManagedAccountService.ApproveAsync"/> /
/// <see cref="IManagedAccountService.DeclineAsync"/>; the Core seam records the
/// acting admin's id, the controller never verifies the standing itself (the
/// Web gate <c>[Authorize(Roles = GlobalAdmin)]</c> is the boundary).
/// </summary>
public sealed class ManagedAccountsAdminViewModel
{
    /// <summary>The pending request rows (oldest first — the queue's order).</summary>
    public IReadOnlyList<ManagedAccountRequestRow> PendingRequests { get; init; } = [];

    /// <summary>The live helper grants (expiry ascending — the renewal window
    /// opening first; the "list helpers + renewal dates" column).</summary>
    public IReadOnlyList<HelperGrantSummary> HelperGrants { get; init; } = [];

    /// <summary>The approve form's scope vocabulary — the preset action ids
    /// presented as narrowable checkboxes (unchecked = removed from the
    /// narrowed scope; the narrowable-only rule, ADR 0308 D3).</summary>
    public IReadOnlyList<HelperScopeOption> ScopeOptions { get; init; } = [];

    /// <summary>The pending data-rights requests (oldest first — the
    /// GlobalAdmin's completion queue, ADR 0308 FD7 part 3): a helper or
    /// guardian has asked, the admin carries it out. Each row carries the
    /// managed account's + the requester's display names (resolved at read
    /// time, falling back to the subject id).</summary>
    public IReadOnlyList<ManagedDataRequestRow> PendingDataRequests { get; init; } = [];
}

/// <summary>
/// One pending <see cref="ManagedDataRequest"/> row as the admin queue renders
/// it (ADR 0308 FD7 part 3 — the completion queue): the <see cref="Id"/> keys
/// the export / delete completion forms; <see cref="ManagedAccountDisplayName"/>
/// + <see cref="RequesterDisplayName"/> are resolved at read time, falling
/// back to the subject id. <see cref="RequestedAt"/> renders as an ISO-8601
/// string (the house date idiom on the admin surfaces).
/// </summary>
/// <param name="Id">The data-request row's surrogate id (the form key).</param>
/// <param name="Kind">The data right asked for: export the archive, or delete the account.</param>
/// <param name="ManagedAccountId">The managed account the request is for.</param>
/// <param name="ManagedAccountDisplayName">The managed account's display name,
/// resolved at read time; falls back to the subject id.</param>
/// <param name="RequesterId">The helper or guardian who asked.</param>
/// <param name="RequesterDisplayName">The requester's display name, resolved
/// at read time; falls back to the subject id.</param>
/// <param name="RequestedAt">When the request was asked, ISO-8601.</param>
public sealed record ManagedDataRequestRow(
    string Id,
    ManagedDataRequestKind Kind,
    string ManagedAccountId,
    string ManagedAccountDisplayName,
    string RequesterId,
    string RequesterDisplayName,
    string RequestedAt);

/// <summary>
/// One pending <see cref="ManagedAccountRequest"/> row as the queue renders it
/// (ids/names only — G·1's posture applied to the request lane: the row is the
/// request, never the managed person's content). <see cref="Id"/> keys the
/// approve / decline forms; <see cref="RequesterDisplayName"/> is the
/// requesting resident's display name (resolved at read time, falling back to
/// the subject id); <see cref="RequestedAt"/> renders as an ISO-8601 string
/// (the house date idiom on the admin surfaces).
/// </summary>
/// <param name="Id">The request row's surrogate id (the form key).</param>
/// <param name="RequesterId">The requesting resident's subject id (the helper
/// if approved).</param>
/// <param name="RequesterDisplayName">The requesting resident's display name,
/// resolved at read time; falls back to the subject id.</param>
/// <param name="DisplayName">The requested person's display name.</param>
/// <param name="RequestedAt">When the request was (re-)opened, ISO-8601.</param>
public sealed record ManagedAccountRequestRow(
    string Id,
    string RequesterId,
    string RequesterDisplayName,
    string DisplayName,
    string RequestedAt);

/// <summary>
/// One action id of the closed helper vocabulary as the approve form's
/// narrowable checkbox renders it (ADR 0308 D3): the <see cref="ActionId"/>
/// is the vocabulary id posted back with the approve form; the <see cref="LabelKey"/>
/// names the <c>kw-l</c> key the view renders the label through (the closed
/// registry — never a raw string in the view).
/// </summary>
/// <param name="ActionId">The closed helper vocabulary's action id.</param>
/// <param name="LabelKey">The <c>kw-l</c> key the label resolves through.</param>
public sealed record HelperScopeOption(string ActionId, string LabelKey);