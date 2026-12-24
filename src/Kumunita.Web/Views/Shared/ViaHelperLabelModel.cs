namespace Kumunita.Web.Views.Shared;

/// <summary>
/// The <c>_ViaHelper</c> partial's model — the "· via {helper}" label
/// markup's input pair (ADR 0308 D4): <see cref="SubjectId"/> is the row's
/// own author/sender id, <see cref="ActedById"/> is the ADR 0004 §B.1
/// additive acting-as marker (null on the common path — the actor is
/// themself, the thin-token default, ADR 0308 D9). The partial gates on
/// <c>ViaHelperLabel.IsViaHelper</c> and resolves the helper's display name
/// itself (the F08 resolution — one GetProfileAsync read; G09a / GD4: no
/// profile row means no label — the raw subject id is never rendered).
/// </summary>
/// <param name="SubjectId">The row's own author/sender subject id (the gate
/// compares against it).</param>
/// <param name="ActedById">The additive acting-as marker; null/blank on the
/// common path (no label renders).</param>
public sealed record ViaHelperLabelModel(string SubjectId, string? ActedById);