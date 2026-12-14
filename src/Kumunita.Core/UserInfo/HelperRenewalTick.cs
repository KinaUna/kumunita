namespace Kumunita.Core.UserInfo;

/// <summary>
/// The recurring message shape for the managed-account helper-renewal sweep
/// (the <see cref="Kumunita.Core.Notifications.MailAlarmsTick"/> /
/// <see cref="Kumunita.Core.Privacy.RetentionTick"/> shape verbatim): one row
/// per grant whose 30-days-before-<c>To</c> window is open, re-yielded by the
/// <see cref="Kumunita.Web.SideEffects.HelperRenewalTickHandler"/> after each
/// run.
/// <para>
/// The <see cref="Wolverine.TimeoutMessage"/> 1-day delay is baked into the
/// type, so every re-publish carries the same schedule — no per-callsite
/// <c>DelayedFor</c> needed. Postgres-backed durability (the
/// <c>AuditPurgeHandler</c> "a Coolify redeploy mid-day does not silently drop
/// a pending run" precedent).
/// </para>
/// </summary>
public sealed record HelperRenewalTick() : Wolverine.TimeoutMessage(TimeSpan.FromDays(1));