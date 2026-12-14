using Kumunita.Core.Identity;
using Kumunita.Core.Notifications;
using Kumunita.Core.UserInfo;
using Marten;
using Microsoft.Extensions.Logging;

namespace Kumunita.Web.SideEffects;

/// <summary>
/// The recurring <see cref="HelperRenewalTick"/> job — the Web-side leg of the
/// managed-account helper-renewal sweep (ADR 0308 D3, "renewal is deliberate,
/// not silent"). The <b>work</b> lives in the Wolverine-free, HTTP-free
/// <see cref="HelperRenewalService"/> in <c>Kumunita.Core.UserInfo</c> — this
/// handler is a thin adapter that injects the live
/// <see cref="IDocumentStore"/> + <see cref="IIdentityService"/> +
/// <see cref="INotificationEmitter"/> into that static service, then re-yields
/// a fresh <see cref="HelperRenewalTick"/> so the recurring schedule carries
/// forward (the <see cref="RetentionTickHandler"/> / <see cref="MailAlarmsHandler"/>
/// shape verbatim). The tick's 1-day delay is baked into the
/// <see cref="Wolverine.TimeoutMessage"/> base type, so every re-publish
/// carries the same cadence — no per-callsite <c>DelayedFor</c> needed.
/// Postgres-backed durability: a Coolify redeploy mid-day does not silently
/// drop a pending run.
/// </summary>
public static class HelperRenewalTickHandler
{
    /// <summary>
    /// Durable recurring tick: self-schedules 1 day ahead. Because the message
    /// type bakes in the delay (<see cref="Wolverine.TimeoutMessage"/>'s
    /// schedule constructor), re-yielding a fresh <see cref="HelperRenewalTick"/>
    /// carries the same schedule every run — no per-callsite
    /// <c>DelayedFor</c> needed.
    /// </summary>
    public static async Task<IEnumerable<object>> Handle(
        HelperRenewalTick tick,
        IDocumentStore store,
        IIdentityService identity,
        INotificationEmitter notifications,
        ILogger logger)
    {
        // `now` is passed explicitly (UtcNow here keeps production correct; the
        // harness pins its own — the RetentionTickHandler precedent). The sweep
        // emits one row per in-window grant × recipient; a notify-lane failure
        // is swallowed inside the service (the best-effort posture), so this
        // handler never throws on the notify leg.
        await HelperRenewalService.RunAsync(
            store, identity, notifications, logger, DateTimeOffset.UtcNow);

        // Self-reschedule: return a fresh HelperRenewalTick so the recurring
        // schedule carries forward (the TimeoutMessage's 1-day delay is baked
        // into the type). Without this line the tick would fire exactly once and
        // the renewal window would silently close after first boot.
        return new[] { new HelperRenewalTick() };
    }
}