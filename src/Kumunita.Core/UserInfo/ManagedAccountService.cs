using Kumunita.Core.Authorization;
using Kumunita.Core.Identity;
using Marten;
using Marten.Services;

namespace Kumunita.Core.UserInfo;

/// <summary>
/// The managed-account request lane (ADR 0308 D2): the request → approve/decline
/// state machine for a resident requesting a managed account for an adult.
/// <para>
/// <see cref="RequestAsync"/> lands the pending row + one audit row in one
/// commit (invariant C-3). <see cref="ApproveAsync"/> is the two-seam
/// composition: the managed account via the Identity seam
/// (<see cref="IIdentityService.RegisterManagedAccountAsync"/>, ADR 0308 D1)
/// and the helper grant via <see cref="IUserInfoService.CreateGrantAsync"/>
/// (ADR 0308 D3), sequenced account-first then the Marten-side state — the
/// invitation-accept cross-store shape (account creation first, derivative
/// mark second). The request row's state write + its approve audit row are one
/// Marten commit. <see cref="DeclineAsync"/> flips the row with one audit row;
/// creates nothing else.
/// </para>
/// <para>
/// A resolved row is an invalid transition (throw
/// <see cref="InvalidOperationException"/>); a re-request reuses the row and
/// resets it to the fresh <c>Pending</c> shape. The standing check lives with
/// the caller — the seams take the actor's subject id and record it.
/// </para>
/// </summary>
public sealed class ManagedAccountService(
    IDocumentStore store,
    IIdentityService identity,
    IUserInfoService userInfo) : IManagedAccountService
{
    /// <inheritdoc />
    public async Task RequestAsync(string requesterId, string displayName, DateTimeOffset consentAttested)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(requesterId);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);

        var now = DateTimeOffset.UtcNow;

        await using var session = store.OpenSession(new SessionOptions());

        // A resolved (or pending) row for this requester is reused and reset to
        // the fresh Pending shape (the m2b reset shape — a re-request after a
        // decline lands back in the queue with both resolve stamps cleared), so
        // the unique business key stays one row per requesting resident.
        var row = await session.Query<ManagedAccountRequest>()
            .Where(r => r.RequesterId == requesterId)
            .FirstOrDefaultAsync()
            .ConfigureAwait(false);

        if (row is null)
        {
            row = new ManagedAccountRequest
            {
                Id = Guid.NewGuid().ToString("N"),
                RequesterId = requesterId,
                DisplayName = displayName,
                ConsentAttested = consentAttested,
                Status = ManagedAccountRequestStatus.Pending,
                RequestedAt = now
            };
        }
        else
        {
            row.DisplayName = displayName;
            row.ConsentAttested = consentAttested;
            row.Status = ManagedAccountRequestStatus.Pending;
            row.RequestedAt = now;
            row.ResolvedAt = null;
            row.ResolvedBy = null;
        }

        session.Store(row);
        session.Store(new AccessAudit
        {
            Id = Guid.NewGuid().ToString("N"),
            At = now,
            ActorId = requesterId,
            EffectivePrincipalId = requesterId,
            Action = "managed-account.request",
            TargetKind = "managed_account_request",
            TargetId = row.Id,
            Via = AccessVia.Resident,
            Outcome = AccessOutcome.Allow
        });

        await session.SaveChangesAsync().ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task ApproveAsync(string id, string adminId, IReadOnlyCollection<string>? scope = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(adminId);

        var now = DateTimeOffset.UtcNow;

        // Read the pending row first (fail fast on a missing/resolved row before
        // any account exists — an approve of an already-approved request must
        // not mint a second managed account).
        ManagedAccountRequest row;
        await using (var session = store.OpenSession(new SessionOptions()))
        {
            var found = await session.Query<ManagedAccountRequest>()
                .Where(r => r.Id == id)
                .FirstOrDefaultAsync()
                .ConfigureAwait(false);

            if (found is null)
                throw new InvalidOperationException($"No managed-account request with id '{id}' exists.");
            if (found.Status != ManagedAccountRequestStatus.Pending)
                throw new InvalidOperationException(
                    $"The managed-account request '{id}' is already {found.Status}; only a Pending request can be approved.");

            row = found;
        }

        // 1. The account (EF / identity schema — the primary domain op; never
        //    mailed, ADR 0308 D1). The createdById is the approving admin.
        var principal = await identity.RegisterManagedAccountAsync(row.DisplayName, adminId)
            .ConfigureAwait(false);

        // 2. The grant (ADR 0308 D3): owner = the managed account, delegate =
        //    the requester, scope = the preset narrowed by the approver's lever
        //    (narrowable-only — HelperScope.Narrow removes, never widens).
        IReadOnlyList<string>? narrowed = scope is { Count: > 0 } ? HelperScope.Narrow(scope) : null;
        await userInfo.CreateGrantAsync(principal.SubjectId, row.RequesterId, adminId, narrowed)
            .ConfigureAwait(false);

        // 3. The state write + the approve audit row — one Marten commit
        //    (invariant C-3).
        await using (var session = store.OpenSession(new SessionOptions()))
        {
            row.Status = ManagedAccountRequestStatus.Approved;
            row.ResolvedAt = now;
            row.ResolvedBy = adminId;
            session.Store(row);

            session.Store(new AccessAudit
            {
                Id = Guid.NewGuid().ToString("N"),
                At = now,
                ActorId = adminId,
                EffectivePrincipalId = adminId,
                Action = "managed-account.approve",
                TargetKind = "managed_account_request",
                TargetId = row.Id,
                Via = AccessVia.Admin,
                Outcome = AccessOutcome.Allow
            });

            await session.SaveChangesAsync().ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async Task DeclineAsync(string id, string adminId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(adminId);

        var now = DateTimeOffset.UtcNow;

        // The state write + the decline audit row — one commit (invariant C-3).
        // Decline creates no account, no grant — nothing else lands.
        await using var session = store.OpenSession(new SessionOptions());

        var row = await session.Query<ManagedAccountRequest>()
            .Where(r => r.Id == id)
            .FirstOrDefaultAsync()
            .ConfigureAwait(false);

        if (row is null)
            throw new InvalidOperationException($"No managed-account request with id '{id}' exists.");
        if (row.Status != ManagedAccountRequestStatus.Pending)
            throw new InvalidOperationException(
                $"The managed-account request '{id}' is already {row.Status}; only a Pending request can be declined.");

        row.Status = ManagedAccountRequestStatus.Declined;
        row.ResolvedAt = now;
        row.ResolvedBy = adminId;
        session.Store(row);

        session.Store(new AccessAudit
        {
            Id = Guid.NewGuid().ToString("N"),
            At = now,
            ActorId = adminId,
            EffectivePrincipalId = adminId,
            Action = "managed-account.decline",
            TargetKind = "managed_account_request",
            TargetId = row.Id,
            Via = AccessVia.Admin,
            Outcome = AccessOutcome.Allow
        });

        await session.SaveChangesAsync().ConfigureAwait(false);
    }
}