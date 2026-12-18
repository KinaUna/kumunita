using Kumunita.Core.Privacy;

namespace Kumunita.Core.Notifications;

/// <summary>
/// A notification row — a **personal** inbound record for one recipient
/// (ADR 0076 D3: the <c>RecipientId</c> is the whole access story; no
/// <c>Audience</c>, no <c>AccessAction</c>, no <c>IAuditableResource</c>
/// adapter, no audit row on read). The inbox is the **durable** record
/// (D5); the email is the best-effort nudge staged alongside it.
/// </summary>
[DataClass(DataClassKind.Operational, Erasure.Delete, ExportScope.Never,
    reason: "F1 §2C decision (now decided): received per-resident state, not authored (IS22); D6: read 90 days, unread 365 days",
    retentionKey: "NotificationUnreadDays")]
public sealed class Notification
{
    public string Id { get; set; } = string.Empty;             // surrogate (Marten default)

    public string RecipientId { get; set; } = string.Empty;    // the SubjectId the row is FOR (D3 — the whole access story)
    public string Kind { get; set; } = string.Empty;           // one of <see cref="NotificationKinds"/> (D2 — code-owned closed set)
    public string IdempotencyKey { get; set; } = string.Empty; // the <c>notification:{kind}:{stable-source-id}</c> key (D4, §6.3) — the service-side dedup anchor; a re-emission with the same key is a no-op (F10)
    public string? SourceId { get; set; }                      // the stable source id from the idempotency key (the §6.3 table) — display/debug, never a gate
    public string? Subject { get; set; }                       // the localized subject used for the email (the recipient's language, D6); stored for the inbox row's display
    public string? Body { get; set; }                          // the localized body (the recipient's language, D6) with the UGC snippet (the sender's authored language, ADR 0018)
    public string? LinkPath { get; set; }                      // the same-origin relative path to the item this notification is about (e.g. /posts/{id}#reply-{replyId}); the inbox renders it as a link and the email carries it BaseUrl-prefixed (the VerificationOptions.BaseUrl absolute-link precedent). `null` = no link (non-content kinds, or emitters that predate the field).
    public string? AcceptPath { get; set; }                    // ADR 0095 — the same-origin relative path to the ACCEPT action this notification offers (e.g. /groups/{id}/invitations/accept); the inbox renders it as a clickable action and the email carries it BaseUrl-prefixed (the same absolute-link precedent as LinkPath). `null` = no accept action (kinds that aren't actionable — the overwhelming majority, and every emitter that predates the field).
    public string? DeclinePath { get; set; }                   // ADR 0095 — the same-origin relative path to the DECLINE action this notification offers (e.g. /groups/{id}/invitations/decline); rendered/linked exactly like AcceptPath. `null` = no decline action.

    /// <summary>
    /// The managed-account copy marker (ADR 0308 — FD6, additive per
    /// ADR 0004 §B): <c>null</c> on every ordinary row; on a row written as a
    /// **copy for a helper** of a managed account's inbound notification, the
    /// managed account's subject id — the account the row is "for" (the
    /// inbox later labels it "for {name}" and offers to answer as them).
    /// <c>null</c> default = every pre-existing row reads as "not a copy" —
    /// no migration (ADR 0004 §B.1).
    /// </summary>
    public string? OnBehalfOfId { get; set; }

    public DateTimeOffset Created { get; set; }
    public DateTimeOffset? ReadAt { get; set; }                // `null` = unread (D8 — the "mark all read" set is one bulk update)

    /// <summary>
    /// M20 (ADR 0121, D1) — the quiet-hours deferral flag. <c>true</c> means
    /// the inbox row is stored (ADR 0076 D7 — the inbox is the durable record)
    /// but the email nudge is **held** because the recipient was in their
    /// quiet window at emit time (D1). The §6.4 flush job (D5) re-checks the
    /// row; when the quiet window has lifted it stages the held email via the
    /// frozen <see cref="IMailerStage"/> with the deferred idempotency key
    /// (<c>notification:{kind}:{source-id}:deferred</c>, D4) and flips this
    /// flag back to <c>false</c>. A <c>false</c> default means every pre-M20
    /// row reads as "not deferred" — no migration (ADR 0004 §B.1). **This is
    /// the ONLY additive change to the M6 inbox row.**
    /// </summary>
    public bool EmailDeferred { get; set; }
}
