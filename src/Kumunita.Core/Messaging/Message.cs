using Kumunita.Core.Privacy;

namespace Kumunita.Core.Messaging;

/// <summary>
/// One plain-text message (D7). Immutable in M9 — no Modified, no DeletedAt,
/// no Audience (C-M9·5/D4), no attachments.
/// </summary>
[DataClass(DataClassKind.PrivateContent, Erasure.Pseudonymize, ExportScope.Resident,
    reason: "D3: 1:1 direct messages survive under the tombstone, not deleted (IS21)",
    principalField: "SenderId")]
public sealed class Message : Kumunita.Core.Identity.IActedByIdMarker
{
    public string Id { get; set; } = string.Empty;                 // surrogate (Marten default)

    public string ConversationId { get; set; } = string.Empty;
    public string SenderId { get; set; } = string.Empty;           // the resident SubjectId who sent it

    public string Body { get; set; } = string.Empty;               // ≤ MessagingService.MaxBodyChars

    public DateTimeOffset Created { get; set; }
    public string? ReadBy { get; set; }                            // D8: recipient's id, null = unread

    public string LanguageCode { get; set; } = "en";               // ADR 0018 authored-in tag (display lane's entry)

    // ADR 0308 D4 acted-by ADD (ADR 0004 §B.1 additive — the first additive
    // Message field after M9's shipped shape):
    /// <summary>
    /// The helper subject id that <b>acted</b> for <see cref="SenderId"/>
    /// (ADR 0308 D4 — the display contract's write side: a message sent while
    /// a helper acts for a managed account renders *"· via {helper}"*; the
    /// render is the follow-on <c>_Byline</c> unit, this field is the storage
    /// half). <c>null</c> by default — no acting-as switch is set, so the
    /// sender is themself (the thin-token invariant, ADR 0308 D9 + ADR 0001
    /// §B: the acting-as state is read from the per-request
    /// <c>IActingAsContext</c>, never from an identity claim). Written
    /// **only** by the batch-3 send write lane (<see cref="MessagingService.SendAsync"/>)
    /// while a helper acts for a managed account; it records the pair alongside
    /// <see cref="SenderId"/> (the managed account the helper acts for). The
    /// display contract is a render contract, not a storage decision (ADR 0308
    /// D4) — nothing else changes semantics when this field is set. Additive —
    /// Marten's schema builder picks up the new field on the existing doc-type
    /// surface (ADR 0004 §B.1); no seed reset, no schema-file change.
    /// </summary>
    public string? ActedById { get; set; }
}
