using Kumunita.Core.Privacy;

namespace Kumunita.Core.GroupMessaging;

/// <summary>
/// One plain-text message in a group thread.
/// <para>
/// <c>ReadBy</c> is a **set** of reader ids (each participant who has
/// marked the message read adds their id). A message is *unread for the
/// actor* when <c>ReadBy</c> does not contain the actor's id AND the
/// sender is not the actor. The set is stored as a sorted <c>List&lt;string&gt;</c>
/// (Marten array column; the sort is the canonical form so two participants
/// reading in different orders converge to the same row state).
/// </para>
/// </summary>
[DataClass(DataClassKind.PrivateContent, Erasure.Pseudonymize, ExportScope.Resident,
    reason: "D3 (IS21); shipped after F1 — the E2 gap this lane closes",
    principalField: "SenderId")]
public sealed class GroupMessage : Kumunita.Core.Identity.IActedByIdMarker
{
    public string Id { get; set; } = string.Empty;             // surrogate (Marten default)

    public string ConversationId { get; set; } = string.Empty;

    public string SenderId { get; set; } = string.Empty;

    public string Body { get; set; } = string.Empty;           // ≤ GroupMessagingService.MaxBodyChars

    public DateTimeOffset Created { get; set; }

    /// <summary>
    /// The set of participant ids who have marked this message as read.
    /// <c>null</c> or not containing the actor's id (and sender ≠ actor)
    /// means the message is unread for that actor.
    /// </summary>
    public List<string>? ReadBy { get; set; }

    public string LanguageCode { get; set; } = "en";           // ADR 0018 authored-in tag

    // ADR 0308 D4 acted-by ADD (ADR 0004 §B.1 additive — the first additive
    // GroupMessage field after the group-messaging lane's shipped shape):
    /// <summary>
    /// The helper subject id that <b>acted</b> for <see cref="SenderId"/>
    /// (ADR 0308 D4 — the display contract's write side: a group message sent
    /// while a helper acts for a managed account renders *"· via {helper}"*;
    /// the render is the follow-on <c>_Byline</c> unit, this field is the
    /// storage half). <c>null</c> by default — no acting-as switch is set, so
    /// the sender is themself (the thin-token invariant, ADR 0308 D9 + ADR
    /// 0001 §B: the acting-as state is read from the per-request
    /// <c>IActingAsContext</c>, never from an identity claim). Written
    /// **only** by the batch-3 send write lane (<see cref="GroupMessagingService.SendAsync"/>)
    /// while a helper acts for a managed account; it records the pair alongside
    /// <see cref="SenderId"/> (the managed account the helper acts for). The
    /// display contract is a render contract, not a storage decision (ADR 0308
    /// D4) — nothing else changes semantics when this field is set. Additive —
    /// Marten's schema builder picks up the new field on the existing doc-type
    /// surface (ADR 0004 §B.1); no seed reset, no schema-file change.
    /// </summary>
    public string? ActedById { get; set; }
}
