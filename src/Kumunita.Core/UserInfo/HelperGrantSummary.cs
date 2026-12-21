namespace Kumunita.Core.UserInfo;

/// <summary>
/// One row of the <c>/admin/managed-accounts</c> queue's helper list (ADR
/// 0308 D3/D9 — the "list helpers + renewal dates" column): the live helper
/// grant's renewal date (<see cref="To"/>, the <see cref="DelegationGrant.To"/>
/// value; null = valid until revoked), the owner's display name resolved from
/// the grant's <see cref="DelegationGrant.OwnerId"/>, and the scope size the
/// approver narrowed the fixed preset to. A read-model row — the grant itself
/// is the fact (the queue never writes it); the summary exists so the admin
/// surface can render the renewal column without a per-row profile fetch in
/// the view.
/// </summary>
/// <param name="OwnerId">The managed account the grant is owned by (the
/// <see cref="DelegationGrant.OwnerId"/>).</param>
/// <param name="OwnerDisplayName">The owner's display name, resolved at read
/// time; falls back to the owner's subject id when the profile is absent.</param>
/// <param name="To">The grant's expiry (the renewal date, ADR 0308 D3 —
/// "renewal is deliberate, not silent"); null = valid until revoked.</param>
/// <param name="ScopeCount">The number of action ids in the grant's scope (the
/// narrowed preset's size — the approver's lever's visible consequence).</param>
/// <param name="GrantId">The grant's own id (the <c>delegation_grant</c>
/// row the narrow / revoke actions key on, ADR 0308 D3).</param>
/// <param name="Scope">The grant's current action ids (the scope editor's
/// checked state — the admin narrows by unticking, never widens).</param>
public sealed record HelperGrantSummary(
    string OwnerId,
    string OwnerDisplayName,
    DateTimeOffset? To,
    int ScopeCount,
    string GrantId,
    IReadOnlyList<string> Scope);