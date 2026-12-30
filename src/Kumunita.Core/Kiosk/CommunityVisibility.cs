namespace Kumunita.Core.Kiosk;

/// <summary>
/// The pure "community-visible" predicate extracted verbatim from the kiosk
/// catalog's inline filter (ADR 0302 D4 — the shared-kiosk-link
/// community-visible filter), so the print lanes (the notice pages and the
/// weekly sheet) share ONE definition of "community-visible" with the kiosk
/// wall. No behaviour change: the clauses, their order and the shapes they
/// read are exactly what <c>Kumunita.Web.Services.KioskItemCatalog</c>'s
/// <c>ResolveAsync</c> and per-type resolvers used inline — this file is the
/// extraction, nothing more.
/// <para>
/// Every member is pure: it takes the item's OWN fields (the caller has
/// already loaded the document through the item's read seam — the same call
/// and audit row its detail route makes). No service, identity or HTTP
/// dependency. The <c>kioskLink</c> mode flag (the role-presence signal,
/// ADR 0302 D5) stays at the call site: the filter applies only in kiosk-link
/// mode; the personal-kiosk path is untouched.
/// </para>
/// </summary>
public static class CommunityVisibility
{
    /// <summary>
    /// The ADR 0302 D4 community-visible predicate over a resource's
    /// <see cref="Kumunita.Core.Authorization.Audience"/> — the shared guard
    /// the catalog applies in kiosk-link mode. Public so the
    /// <c>KioskLinkCommunityFilterTests</c> can pin the pure decision
    /// directly (a null / Community / AllResidents audience is
    /// community-visible; a grant-restricted one is not).
    /// <para>
    /// The invariant (ADR 0036 / 0102 / 0041, the frozen <c>Decide()</c>
    /// branches 4 / 4.5 / 5): <c>null</c> (public, world-readable) ⇒
    /// community-visible; the <c>Community</c> flag (the "all communities" /
    /// "all residents of the named community" shape — ADR 0036 / 0102) ⇒
    /// community-visible; the <c>AllResidents</c> flag (the "every signed-in
    /// resident" shape — ADR 0041) ⇒ community-visible. Any other audience
    /// (a user / group grant list with no community flag — the
    /// grant-restricted shape) ⇒ denied for the link viewer (the owner's
    /// grants are not the community's). The group-lane items do not carry an
    /// <c>Audience</c> at all (their visibility is the group's membership +
    /// <c>IsPrivate</c> — the separate group guard in
    /// <see cref="GroupIsNonPrivate"/>); this check applies only to the
    /// <c>Audience</c>-bearing types.
    /// </para>
    /// </summary>
    // TODO ❓ (for the IMPROVE-SEC lane's review) — the <c>Community</c> flag is
    // evaluated here without the resource's own component scope. ADR 0036 /
    // 0102 refine the flag into a community-scoped shape: when the resource
    // names a specific community (a non-empty <c>ComponentId</c> on the Post
    // / Event / Project / Board / Todo), only that community's members see it
    // (a different community's members, and the link viewer, are denied). The
    // <c>Audience</c> type does not carry the component (it is on the
    // resource — <c>Post.ComponentId</c> / <c>Event.ComponentId</c> / etc.),
    // so this guard cannot distinguish "all communities" from "this specific
    // community" from the audience alone. the kiosk-link draft rule treats <c>Community=true</c>
    // as community-visible across all component scopes — the SEC review may
    // tighten this to "the resource's own community" (requiring a per-type
    // guard that reads the resource's <c>ComponentId</c> and checks
    // community membership). Recorded here as held, not decided.
    public static bool AudienceIsCommunity(Kumunita.Core.Authorization.Audience? aud)
    {
        if (aud is null) return true;            // public — the frozen Decide() branch 5
        if (aud.Community) return true;          // the ADR 0036 / 0102 community-visible flag
        if (aud.AllResidents) return true;       // the ADR 0041 all-residents flag
        return false;                            // grant-restricted — denied for the link viewer
    }

    /// <summary>
    /// ADR 0010 — a private group's items are not community-visible. Pure
    /// over the group's own <c>IsPrivate</c> flag: the caller loads the group
    /// document (a community-visible reference, not an audience-restricted
    /// resource — a direct load is the right seam; no access decision is made,
    /// just reading a display field). A <c>null</c> group is not
    /// community-visible (the fail-closed shape — the same <c>Hidden</c> the
    /// catalog returns for a missing item).
    /// </summary>
    public static bool GroupIsNonPrivate(bool? groupIsPrivate)
        => groupIsPrivate is not null && !groupIsPrivate.Value;

    /// <summary>
    /// The draft clause (the ADR 0037 author-only pin extended to the
    /// kiosk-link surface under ADR 0302 D4): in kiosk-link mode a draft is
    /// denied for the wall viewer (the owner's personal kiosk still shows
    /// their own draft — the caller applies the author branch there). Pure:
    /// the draft flag, taken as <c>bool?</c> so a missing item reads as not
    /// draft (the caller's fail-closed shapes already hide it).
    /// </summary>
    public static bool IsDraftVisibleToLinkViewer(bool? isDraft)
        => isDraft != true;

    /// <summary>
    /// The announcement clause (the flat two-way <c>Scope</c> split — ADR
    /// 0017): a community-targeted row (<c>CommunityId != null</c>) is denied
    /// for the link viewer (the owner's community is not the community's); a
    /// community-wide row (<c>CommunityId == null</c>) passes. Pure: the
    /// caller passes the announcement's own <c>CommunityId</c>.
    /// </summary>
    public static bool AnnouncementIsCommunityWide(string? communityId)
        => communityId is null;
}