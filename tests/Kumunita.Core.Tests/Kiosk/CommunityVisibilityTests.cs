using Kumunita.Core.Authorization;
using Kumunita.Core.Kiosk;
using Xunit;

namespace Kumunita.Core.Tests.Kiosk;

/// <summary>
/// The pure <see cref="CommunityVisibility"/> predicate: the kiosk
/// catalog's inline community-visible test (ADR 0302 D4 — the shared-kiosk-link
/// community-visible filter) extracted verbatim, so the print lanes (the
/// notice pages and the weekly sheet) share one definition of
/// "community-visible" with the kiosk wall. These are the pure-decision pins
/// (the audience matrix was already pinned by <c>KioskLinkCommunityFilterTests</c>
/// through the catalog's delegating wrapper); the catalog's own tests stay
/// green unchanged — that is the pure-refactor proof. The unit belongs to the
/// plan's print group (E5, D5) — its code lives in the plan, not here (D4
/// comment rule).
/// </summary>
public class CommunityVisibilityTests
{
    // ── AudienceIsCommunity — the frozen Decide() branches 4 / 4.5 / 5 ──

    [Fact]
    public void AudienceIsCommunity_NullAudience_IsPublic_CommunityVisible()
        => Assert.True(CommunityVisibility.AudienceIsCommunity(null));

    [Fact]
    public void AudienceIsCommunity_CommunityFlag_IsCommunityVisible()
        => Assert.True(CommunityVisibility.AudienceIsCommunity(new Audience { Community = true }));

    [Fact]
    public void AudienceIsCommunity_AllResidentsFlag_IsCommunityVisible()
        => Assert.True(CommunityVisibility.AudienceIsCommunity(new Audience { AllResidents = true }));

    [Fact]
    public void AudienceIsCommunity_GrantRestricted_IsNotCommunityVisible()
        => Assert.False(CommunityVisibility.AudienceIsCommunity(
            new Audience(AudienceMode.Any, [new AudienceGrant(GrantKind.User, "somebody-else")])));

    [Fact]
    public void AudienceIsCommunity_EmptyGrants_NoFlags_IsNotCommunityVisible()
        => Assert.False(CommunityVisibility.AudienceIsCommunity(new Audience()));

    // ── GroupIsNonPrivate — ADR 0010 ──

    [Fact]
    public void GroupIsNonPrivate_PublicGroup_IsTrue()
        => Assert.True(CommunityVisibility.GroupIsNonPrivate(false));

    [Fact]
    public void GroupIsNonPrivate_PrivateGroup_IsFalse()
        => Assert.False(CommunityVisibility.GroupIsNonPrivate(true));

    [Fact]
    public void GroupIsNonPrivate_MissingGroup_IsFalse()
        => Assert.False(CommunityVisibility.GroupIsNonPrivate(null));

    // ── IsDraftVisibleToLinkViewer — ADR 0037 pin, kiosk-link surface ──

    [Fact]
    public void IsDraftVisibleToLinkViewer_NotDraft_IsTrue()
        => Assert.True(CommunityVisibility.IsDraftVisibleToLinkViewer(false));

    [Fact]
    public void IsDraftVisibleToLinkViewer_Draft_IsFalse()
        => Assert.False(CommunityVisibility.IsDraftVisibleToLinkViewer(true));

    [Fact]
    public void IsDraftVisibleToLinkViewer_MissingDraftFlag_IsTrue()
        => Assert.True(CommunityVisibility.IsDraftVisibleToLinkViewer(null));

    // ── AnnouncementIsCommunityWide — ADR 0017 two-way Scope split ──

    [Fact]
    public void AnnouncementIsCommunityWide_CommunityWide_IsTrue()
        => Assert.True(CommunityVisibility.AnnouncementIsCommunityWide(null));

    [Fact]
    public void AnnouncementIsCommunityWide_TargetedCommunity_IsFalse()
        => Assert.False(CommunityVisibility.AnnouncementIsCommunityWide("main-street"));
}