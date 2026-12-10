using Kumunita.Core.Authorization;

namespace Kumunita.Core.UserInfo;

/// <summary>
/// The closed helper action-id vocabulary for managed accounts (ADR 0308 D3):
/// the fixed "helper" preset scope a managed account's <see cref="DelegationGrant"/>
/// is seeded from, and the <b>Never</b> set — action ids that may never enter the
/// preset (a helper cannot manage the account it acts for, cannot change its own
/// standing, cannot export or delete its data, cannot vote on community decisions).
/// <para>
/// Scope entries in <see cref="DelegationGrant.Scope"/> are action ids
/// (<see cref="AccessAction.Id"/>); <see cref="HelperActionId"/> keeps the helper
/// vocabulary closed — no free strings at the seam. <see cref="Narrow"/> removes
/// only, never adds (the ADR 0308 D3 rule): the approver narrows the preset, it
/// never widens it. An id that is not in the current scope is a no-op — a narrowed
/// scope is always a subset of the preset, and a Never id can therefore never
/// enter through <see cref="Narrow"/> (pinned by HelperScopeTests).
/// </para>
/// </summary>
public static class HelperScope
{
    /// <summary>
    /// The fixed helper preset (ADR 0308 D3): read, RSVP, post/reply/comment/react,
    /// messages, inventory check-out. The grant's <c>Scope</c> is seeded from
    /// <see cref="ScopeOf"/>; narrowing is the approver's only lever.
    /// </summary>
    public static IReadOnlyList<string> Preset =>
        [
            HelperActionId.Read,
            HelperActionId.Rsvp,
            HelperActionId.Post,
            HelperActionId.Reply,
            HelperActionId.Comment,
            HelperActionId.React,
            HelperActionId.Message,
            HelperActionId.InventoryCheckout,
        ];

    /// <summary>
    /// The Never set (ADR 0308 D3): action ids that may never enter the helper
    /// preset — account management, grant changes, export, delete, voting.
    /// Pinned by <c>HelperScopeTests</c>: preset ∩ Never = ∅, and a Never id
    /// cannot be added to a narrowed scope (<see cref="Narrow"/> only removes).
    /// </summary>
    public static IReadOnlyList<string> Never =>
        [
            HelperActionId.AccountManagement,
            HelperActionId.GrantChanges,
            HelperActionId.Export,
            HelperActionId.Delete,
            HelperActionId.Vote,
        ];

    /// <summary>
    /// The helper grant's scope for <paramref name="narrowedById"/>: the preset,
    /// minus the ids in <paramref name="narrowedById"/>. Removes only — an id
    /// not in the preset is a no-op; the result is always a subset of
    /// <see cref="Preset"/> and never carries a Never id (ADR 0308 D3).
    /// </summary>
    public static IReadOnlyList<string> Narrow(IReadOnlyCollection<string> narrowedById)
    {
        ArgumentNullException.ThrowIfNull(narrowedById);
        var removed = new HashSet<string>(narrowedById, StringComparer.Ordinal);
        return Preset.Where(id => !removed.Contains(id)).ToArray();
    }

    /// <summary>
    /// Whether <paramref name="actionId"/> is part of the closed helper vocabulary
    /// (preset or Never). Used by the grant write seams to reject a scope the
    /// helper vocabulary cannot express.
    /// </summary>
    public static bool IsKnownAction(string actionId) =>
        Preset.Contains(actionId) || Never.Contains(actionId);

    /// <summary>
    /// The closed helper action-id vocabulary (ADR 0308 D3). Constants, not free
    /// strings: <c>Read</c> is the same action id <see cref="AccessAction.Read"/>
    /// gates on; the rest are new ids the authorization resolution will read
    /// (the resolution itself is out of scope here — vocabulary only).
    /// </summary>
    public static class HelperActionId
    {
        // ── Preset: the helper's fixed standing ────────────────────────────
        /// <summary>The <see cref="AccessAction.Read"/> id (same vocabulary as the authorization seam).</summary>
        public const string Read = "read";
        /// <summary>RSVP to an event the managed account attends.</summary>
        public const string Rsvp = "rsvp";
        /// <summary>Create a post.</summary>
        public const string Post = "post";
        /// <summary>Create a reply on a post.</summary>
        public const string Reply = "reply";
        /// <summary>Create an announcement/group-post comment.</summary>
        public const string Comment = "comment";
        /// <summary>React to content.</summary>
        public const string React = "react";
        /// <summary>Exchange messages.</summary>
        public const string Message = "message";
        /// <summary>Check out an inventory item.</summary>
        public const string InventoryCheckout = "inventory.checkout";

        // ── Never: may never enter the preset (pinned by test) ─────────────
        /// <summary>Manage the managed account itself (account management).</summary>
        public const string AccountManagement = "account.manage";
        /// <summary>Change delegation grants (the helper's own standing).</summary>
        public const string GrantChanges = "grant.change";
        /// <summary>Export the account's data.</summary>
        public const string Export = "export";
        /// <summary>Delete the account's data.</summary>
        public const string Delete = "delete";
        /// <summary>Vote on community decisions (scale B, ADR 0308 D3).</summary>
        public const string Vote = "vote";
    }
}