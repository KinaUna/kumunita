using Kumunita.Core.Authorization;
using Kumunita.Core.Identity;
using Kumunita.Core.Notifications;
using Marten;
using Marten.Services;
using Microsoft.Extensions.Logging;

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
    IUserInfoService userInfo,
    IGuardianService guardian,
    INotificationEmitter? notifications = null,
    ILogger? logger = null,
    Portability.IUserPortabilityService? portability = null) : IManagedAccountService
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

        // The admin-lane notify (ADR 0308 D2): one row per GlobalAdmin, the
        // ADR 0077 fan-out shape (the RequestStorageQuotaIncreaseAsync
        // precedent). Best-effort — the pending row + audit row above are the
        // durable fact; a notify failure never fails the request.
        await EmitManagedRequestAsync(row.Id, requesterId, displayName).ConfigureAwait(false);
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
            row.ManagedAccountId = principal.SubjectId;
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

        // The resident-facing notify (ADR 0308 D2): the requester hears back
        // that their request was decided. Best-effort — the resolved row is the
        // durable fact.
        await EmitManagedDecidedAsync(row.Id, row.RequesterId, row.DisplayName).ConfigureAwait(false);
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

        // The resident-facing notify (ADR 0308 D2) — the requester hears back
        // that their request was decided (declined). Best-effort.
        await EmitManagedDecidedAsync(row.Id, row.RequesterId, row.DisplayName).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<ThinPrincipal> CreateManagedChildAsync(string guardianId, string displayName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(guardianId);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);

        // The child-shape guardian lane (ADR 0308 D2): the guardian creates the
        // managed account and IS its helper. Three derivative rows, in the order
        // the lanes sequence — the account first (the EF / identity schema, the
        // primary domain op), then the rows that reference it:
        //   1. the managed account (ADR 0308 D1 — no password, cannot sign in,
        //      never mailed; its managed-account.create audit row rides the
        //      Identity seam);
        //   2. the helper grant (ADR 0308 D3 — owner = the managed account,
        //      delegate = the guardian, scope = the fixed preset; the
        //      delegation.grant audit row rides the grant seam);
        //   3. the GuardianLink (the existing guardian lane, ADR 0028 —
        //      controls OVER the child, the opposite direction of delegation; the
        //      guardian.create audit row rides the link seam).
        // The sequencing is the invitation-accept cross-store shape: the account
        // creation first, the derivative rows second — a created-but-unlinked
        // account can never exist (the GU formation lane's G·4 contract).

        // 1. The account (the "never mailed" contract — the managed lane stages
        //    nothing outward: no verify token, no OutboxEmail, no notification).
        //    The createdById is the guardian (the creation lane's authority, the
        //    ADR 0308 D1 posture — the approval lane passes the approving
        //    GlobalAdmin, the guardian lane passes the guardian).
        var principal = await identity.RegisterManagedAccountAsync(displayName, guardianId)
            .ConfigureAwait(false);

        // 2. The helper grant (ADR 0308 D3): owner = the managed account,
        //    delegate = the guardian, scope = the fixed preset (no narrowing on
        //    this lane — the narrowable-only lever belongs to the approval lane's
        //    admin; the guardian's grant is the preset as-is).
        await userInfo.CreateGrantAsync(principal.SubjectId, guardianId, actorId: guardianId)
            .ConfigureAwait(false);

        // 3. The guardian link (the existing GU formation seam, ADR 0028 G·4 —
        //    idempotent for the (guardian, child) pair; writes the active row +
        //    its guardian.create audit row in one commit).
        await guardian.CreateGuardianLinkAsync(principal.SubjectId, guardianId)
            .ConfigureAwait(false);

        return principal;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ManagedAccountRequest>> GetPendingRequestsAsync(string adminId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(adminId);

        // The queue's read (ADR 0308 D2): the pending rows, oldest first — the
        // standing check lives with the caller (the Web gate is
        // [Authorize(Roles = GlobalAdmin)]; the seam records, it does not
        // verify, the same posture as the grant write seams). A read — no
        // audit row (the queue read is the standing itself, not a decision).
        await using var session = store.QuerySession();
        var rows = await session.Query<ManagedAccountRequest>()
            .Where(r => r.Status == ManagedAccountRequestStatus.Pending)
            .OrderBy(r => r.RequestedAt)
            .ToListAsync()
            .ConfigureAwait(false);
        return rows;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ManagedDataRequest>> GetPendingDataRequestsAsync(string adminId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(adminId);

        // The queue's data-requests read (ADR 0308 FD7 part 1): the pending
        // rows, oldest first — the standing check lives with the caller (the
        // Web gate is [Authorize(Roles = GlobalAdmin)]; the seam records, it
        // does not verify, the same posture as GetPendingRequestsAsync). A
        // read — no audit row (the queue read is the standing itself, not a
        // decision).
        await using var session = store.QuerySession();
        var rows = await session.Query<ManagedDataRequest>()
            .Where(r => r.Status == ManagedDataRequestStatus.Pending)
            .OrderBy(r => r.RequestedAt)
            .ToListAsync()
            .ConfigureAwait(false);
        return rows;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<HelperGrantSummary>> ListHelperGrantsAsync(string adminId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(adminId);

        // The helper list (ADR 0308 D3/D9 — the "list helpers + renewal dates"
        // column): every live, unexpired, unrevoked grant the platform holds,
        // expiry ascending (the renewal window opening first; a null To — valid
        // until revoked — sorts last). The owner's display name is resolved per
        // row (the ADR 0308 D4 display contract renders the name, not the
        // subject id); a read — no audit row.
        await using var session = store.QuerySession();
        var now = DateTimeOffset.UtcNow;
        var grants = await session.Query<DelegationGrant>()
            .Where(g => g.RevokedBy == null && (g.To == null || g.To >= now))
            .ToListAsync()
            .ConfigureAwait(false);

        var summaries = new List<HelperGrantSummary>(grants.Count);
        foreach (var grant in grants)
        {
            var ownerProfile = await GetProfileOwnerDisplayNameAsync(session, grant.OwnerId)
                .ConfigureAwait(false);
            summaries.Add(new HelperGrantSummary(
                grant.OwnerId,
                ownerProfile ?? grant.OwnerId,
                grant.To,
                grant.Scope.Count,
                grant.Id,
                grant.Scope));
        }

        // Expiry ascending, null To last (the renewal window opening first).
        return summaries
            .OrderBy(s => s.To ?? DateTimeOffset.MaxValue)
            .ToList();
    }

    /// <inheritdoc />
    public async Task<string> RequestDataActionAsync(string requesterId, string managedAccountId, ManagedDataRequestKind kind)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(requesterId);
        ArgumentException.ThrowIfNullOrWhiteSpace(managedAccountId);

        // The standing gate (ADR 0308 FD7 part 1): the helper or the
        // guardian asks; neither acts. Helper = a live grant owned by the
        // managed account (the acting-as resolution — probed with Read, the
        // base preset action every helper grant carries; a refusal appends
        // the delegation.resolve row, the audit-by-default record). Guardian
        // = an active GuardianLink for the pair (the GU standing, ADR 0028 —
        // the delete-child lane's direct-query shape: IGuardianService has
        // no active-link read seam, and this service already queries docs
        // directly). A caller with neither is refused before any row lands.
        var isHelper = await userInfo.CanActForAsync(requesterId, managedAccountId, HelperScope.HelperActionId.Read)
            .ConfigureAwait(false);
        if (!isHelper && !await HasActiveGuardianLinkAsync(requesterId, managedAccountId).ConfigureAwait(false))
            throw new UnauthorizedAccessException(
                $"Account {requesterId} is neither an active helper of nor the guardian of managed account {managedAccountId}.");

        var now = DateTimeOffset.UtcNow;
        var row = new ManagedDataRequest
        {
            Id = Guid.NewGuid().ToString("N"),
            Kind = kind,
            ManagedAccountId = managedAccountId,
            RequestedById = requesterId,
            Status = ManagedDataRequestStatus.Pending,
            RequestedAt = now
        };

        // The row + its audit row, one commit (invariant C-3).
        await using var session = store.OpenSession(new SessionOptions());
        session.Store(row);
        session.Store(new AccessAudit
        {
            Id = Guid.NewGuid().ToString("N"),
            At = now,
            ActorId = requesterId,
            EffectivePrincipalId = managedAccountId,
            Action = "managed-account.data-action.request",
            TargetKind = "managed_data_request",
            TargetId = row.Id,
            Via = AccessVia.Resident,
            Outcome = AccessOutcome.Allow
        });
        await session.SaveChangesAsync().ConfigureAwait(false);

        return row.Id;
    }

    /// <inheritdoc />
    public async Task<ManagedDataRequestCompletion> CompleteDataActionAsync(string id, string adminId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(adminId);

        // The GlobalAdmin gate FIRST (ADR 0308 FD7 part 1 — a helper calling
        // it is refused even if they requested it). The same gate
        // DeleteAccountAsync's admin branch runs; here it is checked before
        // the row is read, so a non-admin learns nothing about the row's
        // state. The admin list is the ADR 0303 enumeration seam.
        var admins = await identity.ListGlobalAdminsAsync().ConfigureAwait(false);
        if (!admins.Contains(adminId, StringComparer.Ordinal))
            throw new UnauthorizedAccessException($"Account {adminId} is not a GlobalAdmin.");

        var now = DateTimeOffset.UtcNow;

        // Read the pending row first (fail fast on a missing/resolved row
        // before any export or deletion runs — a re-completion must not run
        // the seam twice).
        ManagedDataRequest row;
        await using (var session = store.QuerySession())
        {
            var found = await session.Query<ManagedDataRequest>()
                .Where(r => r.Id == id)
                .FirstOrDefaultAsync()
                .ConfigureAwait(false);

            if (found is null)
                throw new InvalidOperationException($"No managed-data request with id '{id}' exists.");
            if (found.Status != ManagedDataRequestStatus.Pending)
                throw new InvalidOperationException(
                    $"The managed-data request '{id}' is already {found.Status}; only a Pending request can be completed.");

            row = found;
        }

        // Run the kind's resident seam (the primary domain op — the
        // invitation-accept cross-store shape: the seam first, the
        // derivative state write second). Export runs the resident export
        // for the managed account (its portability.export row rides that
        // seam; the completion row below is this seam's record on top of
        // it — neither suppresses the other). Delete runs the deletion
        // core, whose own admin gate passes by the check above.
        Stream? archive = null;
        if (row.Kind == ManagedDataRequestKind.Export)
        {
            if (portability is null)
                throw new InvalidOperationException(
                    "The data-action completion needs the resident export seam, which was not wired into this service.");
            archive = await portability.ExportAsync(row.ManagedAccountId).ConfigureAwait(false);
        }
        else
        {
            await identity.DeleteAccountAsync(row.ManagedAccountId, adminId).ConfigureAwait(false);
        }

        // The state write + the completion audit row — one Marten commit
        // (invariant C-3).
        await using (var session = store.OpenSession(new SessionOptions()))
        {
            row.Status = ManagedDataRequestStatus.Completed;
            row.DecidedAt = now;
            row.DecidedBy = adminId;
            session.Store(row);

            session.Store(new AccessAudit
            {
                Id = Guid.NewGuid().ToString("N"),
                At = now,
                ActorId = adminId,
                EffectivePrincipalId = row.ManagedAccountId,
                Action = "managed-account.data-action.complete",
                TargetKind = "managed_data_request",
                TargetId = row.Id,
                Via = AccessVia.Admin,
                Outcome = AccessOutcome.Allow
            });

            await session.SaveChangesAsync().ConfigureAwait(false);
        }

        return new ManagedDataRequestCompletion(row.Kind, archive);
    }

    /// <summary>
    /// Whether an <see cref="GuardianLinkStatus.Active"/> link exists for
    /// the (guardian, child) pair (ADR 0028 G·2 — the service is the
    /// resolver, off <see cref="GuardianLink.Status"/> at decision time).
    /// The direct-query shape the delete-child lane uses: <c>IGuardianService</c>
    /// has no active-link read seam, and this service already queries docs
    /// directly. Read-only — no audit row (the request's audit row records
    /// the ask; a failed helper probe records the delegation refusal).
    /// </summary>
    private async Task<bool> HasActiveGuardianLinkAsync(string guardianId, string childId)
    {
        await using var session = store.QuerySession();
        return await session.Query<GuardianLink>()
            .AnyAsync(g => g.GuardianId == guardianId && g.ChildId == childId
                && g.Status == GuardianLinkStatus.Active)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// The owner display name for a grant's owner (the ADR 0308 D4 display
    /// contract — the queue renders the name, not the subject id). Null when no
    /// profile exists for the owner (the caller falls back to the subject id).
    /// </summary>
    private static async Task<string?> GetProfileOwnerDisplayNameAsync(IQuerySession session, string ownerId)
    {
        if (string.IsNullOrWhiteSpace(ownerId))
            return null;
        var profile = await session.Query<Profile>()
            .Where(p => p.SubjectId == ownerId)
            .Select(p => (string?)p.DisplayName)
            .FirstOrDefaultAsync()
            .ConfigureAwait(false);
        return string.IsNullOrWhiteSpace(profile) ? null : profile;
    }

    // ── The notification lane (ADR 0308 D2/D3) — best-effort emissions ────
    // The ADR 0077 D5 posture (the RequestStorageQuotaIncreaseAsync shape):
    // the state write is the durable fact; a missing emitter or an emit error
    // is swallowed + logged — a notification failure never fails the lane.

    /// <summary>
    /// The admin-lane <c>managed.request</c> fan-out (ADR 0308 D2): one row
    /// per GlobalAdmin, the per-recipient idempotency key
    /// <c>notification:managed.request:{requestId}:{adminId}</c> (the ADR 0077
    /// fan-out shape — the recipient is part of the key). Best-effort.
    /// </summary>
    private async Task EmitManagedRequestAsync(string requestId, string requesterId, string displayName)
    {
        if (notifications is null)
            return;

        try
        {
            var admins = await identity.ListGlobalAdminsAsync().ConfigureAwait(false);
            if (admins.Count == 0)
                return;   // a fresh instance with no GlobalAdmin — nothing to notify

            await using var session = store.OpenSession(new SessionOptions());
            foreach (var adminId in admins)
            {
                if (string.IsNullOrWhiteSpace(adminId))
                    continue;
                await notifications.EmitAsync(
                    session,
                    recipientId: adminId,
                    kind: NotificationKinds.ManagedRequest,
                    idempotencyKey: $"notification:{NotificationKinds.ManagedRequest}:{requestId}:{adminId}",
                    body: displayName,
                    linkPath: "/admin/managed-accounts").ConfigureAwait(false);
            }
            await session.SaveChangesAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex,
                "The managed-account request {RequestId} was not notified to the GlobalAdmins.", requestId);
        }
    }

    /// <summary>
    /// The resident-facing <c>managed.decided</c> emission (ADR 0308 D2): one
    /// row to the requester, the idempotency key
    /// <c>notification:managed.decided:{requestId}</c> (a re-request after a
    /// decline resets the row to Pending — a fresh decision of the same request
    /// id dedupes against the earlier row; the resident-facing posture keeps
    /// the key stable per request). Best-effort.
    /// </summary>
    private async Task EmitManagedDecidedAsync(string requestId, string requesterId, string displayName)
    {
        if (notifications is null)
            return;

        try
        {
            await using var session = store.OpenSession(new SessionOptions());
            await notifications.EmitAsync(
                session,
                recipientId: requesterId,
                kind: NotificationKinds.ManagedDecided,
                idempotencyKey: $"notification:{NotificationKinds.ManagedDecided}:{requestId}",
                body: displayName,
                linkPath: "/managed-accounts/request").ConfigureAwait(false);
            await session.SaveChangesAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex,
                "The managed-account decision on request {RequestId} was not notified to the requester.", requestId);
        }
    }
}
