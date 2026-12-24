using Kumunita.Core.Privacy;

namespace Kumunita.Core.Inventory;

/// <summary>
/// One inventory check-out (bounded context <c>Kumunita.Core.Inventory</c>, ADR
/// 0117 D4 — the append-only usage record, the F1 state transition's record half).
/// The record says which item, which borrower, when it went out, and (when closed)
/// when it came back; the <see cref="InventoryItem.CurrentHolderId"/> flip and this
/// record's append/close commit **together** in one <c>SaveChangesAsync</c> (F1,
/// C-M16·3).
/// <para>
/// **Append-only** (D4): a record is never mutated or deleted — the "usage
/// history" (<c>GetHistoryAsync</c>, F3) is exactly this record set, read-only.
/// A check-in **closes** the open record by setting <see cref="CheckedInAt"/>; it
/// does not create a second record.
/// </para>
/// <para>
/// **At most one open record per item** (D4 / F1): the <see cref="InventoryDocTypes"/>
/// unique partial index on <c>(ItemId)</c> where <c>CheckedInAt IS NULL</c> is the
/// **idempotency witness** — a concurrent double-check-out's second commit fails at
/// the DB layer (the M9 <c>convo_uidx_pair</c> shape — the DB is the arbiter, not
/// app code).
/// </para>
/// </summary>
[DataClass(DataClassKind.PrivateContent, Erasure.Pseudonymize,
    ExportScope.Never,
    reason: "a stock record; the checkout state (who/when) is PII, the item count is operational",
    principalField: "BorrowerId")]
public sealed class InventoryCheckout : Kumunita.Core.Identity.IActedByIdMarker
{
    public string Id { get; set; } = string.Empty;             // surrogate (Marten default)

    public string ItemId { get; set; } = string.Empty;         // the item this record tracks (the open-checkout unique partial index key)

    public string BorrowerId { get; set; } = string.Empty;     // who checked it out (a SubjectId — display + standing, NEVER a gate)

    public DateTimeOffset CheckedOutAt { get; set; }            // when it went out

    public DateTimeOffset? CheckedInAt { get; set; }            // nullable — **open when null** (the F1 witness predicate key); set = closed

    public string? Note { get; set; }                           // optional free-text note on the checkout

    // **No** `Modified` (D4 / C-M16·3 — append-only: the record's only post-creation
    // write is the `CheckedInAt` close flip; the usage history is read-only).
    // **No** `BorrowerName` / denormalized display (the Web view resolves the
    // display name server-side; the record stores the SubjectId only).

    /// <summary>ADR 0308 D4 / D9 — the acting-as owner (<b>additive</b>, ADR
    /// 0004 §B.1): <c>null</c> by default (no acting-as switch — the helper is
    /// themself, the thin-token invariant, ADR 0001 §B); while a helper acts for a
    /// managed account it records the acting-as owner alongside
    /// <see cref="BorrowerId"/> (the managed account the check-out is attributed
    /// to). Written only by the batch-2 write lanes while acting; the
    /// "· via {helper}" display render keys off this pair (the later
    /// <c>_Byline</c> unit). Additive — no seed reset, no schema-file change.
    /// </summary>
    public string? ActedById { get; set; }
}
