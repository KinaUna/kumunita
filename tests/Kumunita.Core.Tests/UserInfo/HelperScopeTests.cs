using Kumunita.Core.Authorization;
using Kumunita.Core.UserInfo;
using Xunit;

namespace Kumunita.Core.Tests.UserInfo;

/// <summary>
/// The closed helper action-id vocabulary (ADR 0308 D3) — the pins the plan
/// names as the unit's "done when": an action id in <see cref="HelperScope.Never"/>
/// may never enter <see cref="HelperScope.Preset"/>, and <see cref="HelperScope.Narrow"/>
/// only removes (never widens). Pure vocabulary — no Postgres needed.
/// </summary>
public sealed class HelperScopeTests
{
    // ── 1 — The D3 rule: preset ∩ Never = ∅ (pinned) ─────────────────────

    [Fact]
    public void Preset_And_Never_Are_Disjoint()
    {
        var never = new HashSet<string>(HelperScope.Never, StringComparer.Ordinal);
        var intruders = HelperScope.Preset.Where(id => never.Contains(id)).ToArray();
        Assert.Empty(intruders);
    }

    // ── 2 — The Never set is exactly the five D3 ids ──────────────────────

    [Fact]
    public void Never_Is_The_Five_D3_ActionIds()
    {
        Assert.Equal(
            [
                HelperScope.HelperActionId.AccountManagement,
                HelperScope.HelperActionId.GrantChanges,
                HelperScope.HelperActionId.Export,
                HelperScope.HelperActionId.Delete,
                HelperScope.HelperActionId.Vote,
            ],
            HelperScope.Never);
    }

    // ── 3 — The preset is exactly the D3 vocabulary, no duplicates ────────

    [Fact]
    public void Preset_Is_A_Closed_Duplicate_Free_List()
    {
        // The ADR 0308 D3 preset: read, RSVP, post/reply/comment/react,
        // messages, inventory check-out.
        Assert.Equal(8, HelperScope.Preset.Count);
        Assert.Equal(
            HelperScope.Preset.Count,
            HelperScope.Preset.Distinct(StringComparer.Ordinal).Count());

        // Read is the SAME action id the authorization seam gates on — the
        // helper vocabulary does not fork it (one vocabulary, one id).
        Assert.Contains(AccessAction.Read.Id, HelperScope.Preset);
    }

    // ── 4 — A Never id cannot enter through Narrow (the plan's done-when) ──

    [Fact]
    public void Narrow_Can_Never_Add_A_Never_Id()
    {
        foreach (var neverId in HelperScope.Never)
        {
            // Narrowing with a Never id is a no-op for the preset (it removes
            // nothing the preset has — the id is not in it).
            var narrowed = HelperScope.Narrow([neverId]);
            Assert.DoesNotContain(neverId, narrowed);
            Assert.True(
                narrowed.All(id => HelperScope.Preset.Contains(id)),
                $"narrowed scope escaped the preset via '{neverId}'");
        }
    }

    // ── 5 — Narrow removes only: subset invariant on arbitrary input ───────

    [Fact]
    public void Narrow_Result_Is_Always_A_Subset_Of_The_Preset()
    {
        var narrowed = HelperScope.Narrow(
            [HelperScope.HelperActionId.Read, HelperScope.HelperActionId.Vote, "not-an-action"]);
        Assert.Equal(
            [
                HelperScope.HelperActionId.Rsvp,
                HelperScope.HelperActionId.Post,
                HelperScope.HelperActionId.Reply,
                HelperScope.HelperActionId.Comment,
                HelperScope.HelperActionId.React,
                HelperScope.HelperActionId.Message,
                HelperScope.HelperActionId.InventoryCheckout,
            ],
            narrowed);
    }

    // ── 6 — Narrowing an unknown id is a no-op, never an addition ─────────

    [Fact]
    public void Narrow_With_An_Unknown_Id_Is_A_No_Op()
    {
        var narrowed = HelperScope.Narrow(["account.manage.bespoke", HelperScope.HelperActionId.Export]);
        Assert.Equal(HelperScope.Preset.Count, narrowed.Count);
        Assert.All(narrowed, id => Assert.Contains(id, HelperScope.Preset));
    }

    // ── 7 — Narrowing everything leaves the empty scope (subset floor) ────

    [Fact]
    public void Narrowing_The_Whole_Preset_Leaves_Nothing_Added_Back()
    {
        var narrowed = HelperScope.Narrow(HelperScope.Preset);
        Assert.Empty(narrowed);
    }

    // ── 8 — IsKnownAction admits exactly the closed vocabulary ────────────

    [Fact]
    public void IsKnown_Action_Covers_Only_The_Closed_Vocabulary()
    {
        foreach (var id in HelperScope.Preset.Concat(HelperScope.Never))
        {
            Assert.True(HelperScope.IsKnownAction(id), $"{id} should be known");
        }

        Assert.False(HelperScope.IsKnownAction("moderate")); // an AccessAction id, not a helper id
        Assert.False(HelperScope.IsKnownAction(""));
    }
}