namespace Kumunita.Core.Identity;

/// <summary>
/// ADR 0308 GD4 — the acting-as marker contract: a Core doc type that carries
/// an <c>ActedById</c> property (the acting helper, recorded while a helper
/// acts for a managed account) implements this interface. The erasure lane's
/// field-level pass (<c>IdentityService</c>
/// <c>PseudonymizeActedByIdAsync</c>) rewrites every
/// <c>ActedById == erased</c> marker to the <c>deleted:{id}</c> tombstone;
/// the reflection coverage test
/// (<c>ActedByIdCoverageTests</c>) pins that every carrier is covered.
/// <para>
/// The interface exists so the pass's generic rewrite helper can constrain on
/// the marker property without a per-type copy of the query — the doc types
/// declare the property (additive, ADR 0004 §B.1) and implement this
/// interface; the erasure lane stays the single place that rewrites it.
/// </para>
/// </summary>
public interface IActedByIdMarker
{
    /// <summary>
    /// The acting helper's subject id while a helper acts for a managed
    /// account (null otherwise — the thin-token default, ADR 0308 D9).
    /// Erasure rewrites this field to the <c>deleted:{id}</c> tombstone.
    /// </summary>
    string? ActedById { get; set; }
}