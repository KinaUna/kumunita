using Kumunita.Core.Identity;
using Kumunita.Core.Notifications;
using Marten;
using Microsoft.Extensions.Logging;

namespace Kumunita.Core.UserInfo;

/// <summary>
/// The managed-account helper-renewal sweep's business logic (ADR 0308 D3 —
/// "renewal is deliberate, not silent": the <c>helper.renewal</c> notification
/// opens 30 days before the grant's <c>To</c>). A <b>Wolverine-free</b> static
/// service (the <see cref="Kumunita.Core.Privacy.RetentionService"/> /
/// <see cref="Kumunita.Core.Notifications.NotificationFlushService"/> shape)
/// that the Web host's thin adapter
/// (<c>HelperRenewalTickHandler</c>) calls with the live seams.
/// <para>
/// Per run: (1) read the live, unexpired, unrevoked <see
/// cref="DelegationGrant"/> rows whose <c>To</c> falls within the next 30
/// days (the window opening first), (2) for each, emit one <c>helper.renewal</c>
/// notification to the grant's <b>helper</b> (the delegate) + the
/// <c>GlobalAdmin</c>s — one row per recipient (the per-recipient idempotency
/// key <c>notification:helper.renewal:{grantId}:{recipientId}:{renewalDay}</c>,
/// where the renewal day is the grant's <c>To</c> as an ISO date, so a renewed
/// grant opens a fresh window and re-emits while a deduped re-run is a no-op).
/// Best-effort (the ADR 0077 D5 posture — the grant row is the durable fact;
/// an emit error is swallowed + logged, never fails the sweep).
/// </para>
/// <para>
/// <b>No audit row</b> — a renewal nudge is a side effect, not an access
/// decision (the <see cref="Kumunita.Core.Events.EventReminderService"/>
/// posture; zero new authorization surface).
/// </para>
/// </summary>
public static class HelperRenewalService
{
    /// <summary>
    /// The renewal window (ADR 0308 D3): the notification opens this many days
    /// before the grant's <c>To</c>. A platform constant (the
    /// <see cref="Kumunita.Core.Notifications.MailAlarmsService.AlertThreshold"/>
    /// precedent — the operator who wants a different value edits the constant
    /// and redeploys).
    /// </summary>
    public const int WindowDays = 30;

    /// <summary>
    /// Run one renewal sweep. <paramref name="now"/> is the injection point for
    /// tests (pin "now" so the window is deterministic).
    /// </summary>
    /// <param name="store">The host-registered Marten store (the grant read +
    /// the emission session).</param>
    /// <param name="identity">The Identity seam (the GlobalAdmin enumeration
    /// read, <see cref="IIdentityService.ListGlobalAdminsAsync"/>).</param>
    /// <param name="notifications">The emission contract
    /// (<see cref="INotificationEmitter"/>); null = not wired (a test harness)
    /// — the sweep is a no-op, never throws.</param>
    /// <param name="logger">The best-effort failure logger; null = silent.</param>
    /// <param name="now">The sweep instant (UTC).</param>
    public static async Task RunAsync(
        IDocumentStore store,
        IIdentityService identity,
        INotificationEmitter? notifications,
        ILogger? logger,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(identity);
        if (notifications is null)
            return;   // not wired (a test harness) — nothing to do, never throws

        try
        {
            // The window: grants whose To falls within the next WindowDays days,
            // unexpired and unrevoked (the ListHelperGrantsAsync read shape —
            // live rows only; a null To — valid until revoked — never opens a
            // renewal window).
            var windowEnd = now.AddDays(WindowDays);
            var grants = await ReadInWindowAsync(store, now, windowEnd).ConfigureAwait(false);
            if (grants.Count == 0)
                return;

            // The admin-lane recipients (the GlobalAdmin enumeration — a no-op
            // for a fresh instance with no GlobalAdmin, the
            // RequestStorageQuotaIncreaseAsync posture).
            var admins = (await identity.ListGlobalAdminsAsync().ConfigureAwait(false))
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .ToList();

            await using var session = store.OpenSession(new Marten.Services.SessionOptions());
            foreach (var grant in grants)
            {
                var recipients = new List<string>(admins.Count + 1) { grant.DelegateId };
                recipients.AddRange(admins);

                // The renewal day pins the key (an ISO date of the grant's To):
                // a renewed grant opens a fresh window and re-emits; a deduped
                // re-run within the same window is a no-op.
                var renewalDay = (grant.To ?? now).ToString("O");
                foreach (var recipientId in recipients)
                {
                    if (string.IsNullOrWhiteSpace(recipientId))
                        continue;
                    await notifications.EmitAsync(
                        session,
                        recipientId: recipientId,
                        kind: NotificationKinds.HelperRenewal,
                        idempotencyKey: $"notification:{NotificationKinds.HelperRenewal}:{grant.Id}:{recipientId}:{renewalDay}",
                        body: $"Grant {grant.OwnerId} expires {renewalDay}.",
                        linkPath: "/admin/managed-accounts").ConfigureAwait(false);
                }
            }
            await session.SaveChangesAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // Best-effort (the ADR 0077 D5 posture): the grant rows are the
            // durable fact; a notify-lane failure never fails the sweep.
            logger?.LogWarning(ex, "The helper-renewal sweep did not notify its recipients.");
        }
    }

    private static async Task<IReadOnlyList<DelegationGrant>> ReadInWindowAsync(
        IDocumentStore store, DateTimeOffset now, DateTimeOffset windowEnd)
    {
        await using var session = store.QuerySession();
        return await session.Query<DelegationGrant>()
            .Where(g => g.RevokedBy == null && g.To != null && g.To >= now && g.To <= windowEnd)
            .ToListAsync()
            .ConfigureAwait(false);
    }
}