using Kumunita.Core;
using Kumunita.Core.Authorization;
using Kumunita.Core.Identity;
using Kumunita.Core.GroupMessaging;
using Kumunita.Core.Messaging;
using Kumunita.Core.UserInfo;
using Marten;
using Xunit;
using AccessAudit = Kumunita.Core.Authorization.AccessAudit;
using AccessOutcome = Kumunita.Core.Authorization.AccessOutcome;
using AccessVia = Kumunita.Core.Authorization.AccessVia;
using IActingAuthorship = Kumunita.Core.Authorization.IActingAuthorship;

namespace Kumunita.Core.Tests;

/// <summary>
/// The <c>ActedById</c> (additive, ADR 0004 §B.1) **batch-3** write lanes — the
/// managed-account helper seam's write side (plan FD2, ADR 0308 D4 as written).
/// While a helper acts for a managed account, the batch-3 write lanes record the
/// **FD2 pair**: <c>SenderId</c> = the **managed account** (the sender IS the
/// managed person) and <c>ActedById</c> = the **helper** (recorded as having
/// acted). The two surfaces: the 1:1 send lane
/// (<c>MessagingService.SendAsync</c>) and the group send lane
/// (<c>GroupMessagingService.SendAsync</c>). The lanes resolve the pair through
/// the shared <see cref="IActingAuthorship"/> seam, which re-checks the live
/// grant's scope per call (invariant C-4) — an action the grant does not carry
/// refuses at the write seam with one <c>delegation.resolve</c> audit row
/// (Outcome Deny, Via Delegation). The acting-as state is read from the
/// request-scoped <see cref="IActingAsContext"/> seam, never an identity claim
/// (the thin-token invariant, ADR 0308 D9 + ADR 0001 §B). The display
/// contract's *"· via {helper}"* render (ADR 0308 D4) hangs off this pair —
/// the rendering is the follow-on <c>_Byline</c> unit, this harness pins the
/// storage half.
/// <para>
/// Same harness shape as <c>ActedByIdWriteLaneTestsBatch2</c> (the batch-2
/// pins) and <c>ActedByIdWriteLaneTestsProjects</c> (the Projects family's
/// FD2 flip): a fresh scratch Postgres DB per test
/// (<see cref="PostgresFixture"/>), the Marten store bootstrapped with the
/// features + doc registrations, applied via
/// <c>ApplyAllConfiguredChangesToDatabaseAsync</c>.
/// </para>
/// </summary>
public class ActedByIdWriteLaneTestsBatch3(PostgresFixture fixture)
{
    // The acting pair, pinned here once: the signed-in principal (the helper /
    // the actorId the send lane receives) and the managed account the helper
    // acts for (the acting-as marker / IActingAsContext).
    private const string Helper = "u-helper-acted-b3";
    private const string Managed = "u-acting-managed-b3";

    // The acting write seam, composed over the live services exactly like the
    // DI registration wires it: the marker + the shared acting-as authorship
    // seam (which re-checks the live grant per call, invariant C-4). Without
    // the seam the lanes fall back to the legacy no-seam posture, so the acting
    // tests must supply it.
    private static IActingAuthorship NewSeam(IDocumentStore store, string? actingAsOwnerId)
        => new Kumunita.Core.Authorization.ActingAuthorship(
            new MutableActingAsContext(actingAsOwnerId), new UserInfoService(store));

    // ── 1 — acting 1:1 message stores the FD2 pair ────────────────────────

    [Fact(DisplayName = "SendAsync (1:1): acting message stores SenderId=managed and ActedById=helper (FD2)")]
    public async Task SendAsync_WhileActing_StoresBothIds()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // The acting write seam needs a live grant carrying `message` —
        // otherwise the write lane refuses (the seam re-checks the grant per
        // call).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var svc = new MessagingService(store, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));
        await svc.SetMessagingEnabledAsync(true, "u-admin");

        var convo = await svc.OpenConversationAsync(Helper, "bob");
        await svc.SendAsync(convo.Id, Helper, "a message");

        // The FD2 pair (ADR 0308 D4 as written): SenderId = the managed account
        // (the sender IS the managed person) and ActedById = the helper (recorded
        // as having acted).
        var loaded = await LoadMessageAsync(store, Managed, convo.Id);
        Assert.Equal(Managed, loaded.SenderId);
        Assert.Equal(Helper, loaded.ActedById);
    }

    [Fact(DisplayName = "SendAsync (1:1): a narrowed grant without `message` refuses + writes the delegation.resolve deny row")]
    public async Task SendAsync_UntickedMessageAction_RefusesWithAuditRow()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // A narrowed grant: the helper may read but not exchange messages — the
        // unticked action must refuse at the write seam (invariant C-4: the live
        // grant is re-resolved per call, never trusted from an earlier gate).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed,
            scope: [HelperScope.HelperActionId.Read]);
        var svc = new MessagingService(store, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));
        await svc.SetMessagingEnabledAsync(true, "u-admin");

        var convo = await svc.OpenConversationAsync(Helper, "bob");

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            svc.SendAsync(convo.Id, Helper, "a message"));

        // The refusal's record (audit-by-default): CanActForAsync's posture —
        // one delegation.resolve row, Outcome Deny, Via Delegation. Asserted
        // from a fresh query session so the row is the committed one.
        var ct = TestContext.Current.CancellationToken;
        await using var read = store.QuerySession();
        var rows = await read.Query<AccessAudit>()
            .Where(a => a.Action == "delegation.resolve")
            .ToListAsync(ct);
        Assert.Single(rows);
        Assert.Equal(AccessOutcome.Deny, rows[0].Outcome);
        Assert.Equal(AccessVia.Delegation, rows[0].Via);
        Assert.Equal(Helper, rows[0].ActorId);
        Assert.Equal(Managed, rows[0].EffectivePrincipalId);
    }

    [Fact(DisplayName = "SendAsync (1:1): no acting-as marker keeps ActedById null (the sender is themself)")]
    public async Task SendAsync_WithoutSwitch_StoresNullActedById()
    {
        var store = await BootStoreAsync();
        var svc = new MessagingService(store, actingAs: new MutableActingAsContext(null), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!));
        await svc.SetMessagingEnabledAsync(true, "u-admin");

        var convo = await svc.OpenConversationAsync("alice", "bob");
        await svc.SendAsync(convo.Id, "alice", "a message");

        var loaded = await LoadMessageAsync(store, "alice", convo.Id);
        Assert.Equal("alice", loaded.SenderId);
        Assert.Null(loaded.ActedById);
    }

    // ── 2 — acting group message stores the FD2 pair ──────────────────────

    [Fact(DisplayName = "SendAsync (group): acting message stores SenderId=managed and ActedById=helper (FD2)")]
    public async Task SendGroupAsync_WhileActing_StoresBothIds()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // The acting write seam needs a live grant carrying `message` —
        // otherwise the write lane refuses (the seam re-checks the grant per
        // call).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var oneToOne = new MessagingService(store, actingAs: new Kumunita.Core.Authorization.NoActingAsContext(), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!));
        await oneToOne.SetMessagingEnabledAsync(true, "u-admin");
        var svc = new GroupMessagingService(store, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));

        var convo = await svc.OpenGroupAsync(Helper, ["bob"]);
        await svc.SendAsync(convo.Id, Helper, "a group message");

        var loaded = await LoadGroupMessageAsync(store, Managed, convo.Id);
        Assert.Equal(Managed, loaded.SenderId);
        Assert.Equal(Helper, loaded.ActedById);
    }

    [Fact(DisplayName = "SendAsync (group): a narrowed grant without `message` refuses + writes the delegation.resolve deny row")]
    public async Task SendGroupAsync_UntickedMessageAction_RefusesWithAuditRow()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // A narrowed grant: the helper may read but not exchange messages — the
        // unticked action must refuse at the write seam (invariant C-4: the live
        // grant is re-resolved per call, never trusted from an earlier gate).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed,
            scope: [HelperScope.HelperActionId.Read]);
        var oneToOne = new MessagingService(store, actingAs: new Kumunita.Core.Authorization.NoActingAsContext(), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!));
        await oneToOne.SetMessagingEnabledAsync(true, "u-admin");
        var svc = new GroupMessagingService(store, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));

        var convo = await svc.OpenGroupAsync(Helper, ["bob"]);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            svc.SendAsync(convo.Id, Helper, "a group message"));

        var ct = TestContext.Current.CancellationToken;
        await using var read = store.QuerySession();
        var rows = await read.Query<AccessAudit>()
            .Where(a => a.Action == "delegation.resolve")
            .ToListAsync(ct);
        Assert.Single(rows);
        Assert.Equal(AccessOutcome.Deny, rows[0].Outcome);
        Assert.Equal(AccessVia.Delegation, rows[0].Via);
        Assert.Equal(Helper, rows[0].ActorId);
        Assert.Equal(Managed, rows[0].EffectivePrincipalId);
    }

    [Fact(DisplayName = "SendAsync (group): no acting-as marker keeps ActedById null (the sender is themself)")]
    public async Task SendGroupAsync_WithoutSwitch_StoresNullActedById()
    {
        var store = await BootStoreAsync();
        var oneToOne = new MessagingService(store, actingAs: new Kumunita.Core.Authorization.NoActingAsContext(), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!));
        await oneToOne.SetMessagingEnabledAsync(true, "u-admin");
        var svc = new GroupMessagingService(store, actingAs: new MutableActingAsContext(null), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!));

        var convo = await svc.OpenGroupAsync("alice", ["bob"]);
        await svc.SendAsync(convo.Id, "alice", "a group message");

        var loaded = await LoadGroupMessageAsync(store, "alice", convo.Id);
        Assert.Equal("alice", loaded.SenderId);
        Assert.Null(loaded.ActedById);
    }

    // ── 3 — the no-seam default (legacy positional construction) ──────────

    [Fact(DisplayName = "Both batch-3 lanes: the no-seam default keeps ActedById null on every surface")]
    public async Task BothBatch3Lanes_NoSeam_StoresNullActedById()
    {
        var store = await BootStoreAsync();
        // The legacy positional construction (no acting-as seam) — the default
        // no-marker posture on every batch-3 surface.
        var oneToOne = new MessagingService(store, actingAs: new Kumunita.Core.Authorization.NoActingAsContext(), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!));
        await oneToOne.SetMessagingEnabledAsync(true, "u-admin");
        var group = new GroupMessagingService(store, actingAs: new Kumunita.Core.Authorization.NoActingAsContext(), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!));

        var convo = await oneToOne.OpenConversationAsync("alice", "bob");
        await oneToOne.SendAsync(convo.Id, "alice", "a message");

        var groupConvo = await group.OpenGroupAsync("alice", ["bob"]);
        await group.SendAsync(groupConvo.Id, "alice", "a group message");

        var loaded = await LoadMessageAsync(store, "alice", convo.Id);
        Assert.Null(loaded.ActedById);

        var loadedGroup = await LoadGroupMessageAsync(store, "alice", groupConvo.Id);
        Assert.Null(loadedGroup.ActedById);
    }

    // ── shared helpers ──────────────────────────────────────────────────────

    private async Task<IDocumentStore> BootStoreAsync()
    {
        var conn = await fixture.NewDatabaseAsync(TestContext.Current.CancellationToken);
        var store = DocumentStore.For(opts =>
        {
            opts.Connection(conn);
            opts.DatabaseSchemaName = "mt";
            opts.Storage.Add<KumunitaFeature>();
            opts.Storage.Add<AuthorizationFeature>();
            CoreDocTypes.Configure(opts);               // LocaleSettings + AccessAudit
            MessagingDocTypes.Configure(opts);          // Conversation + Message
            GroupMessagingDocTypes.Configure(opts);     // GroupConversation + GroupMessage + GroupMessagingInvitation
        });
        await store.Storage.Database.ApplyAllConfiguredChangesToDatabaseAsync(
            null, null, TestContext.Current.CancellationToken);
        return store;
    }

    private static async Task<Message> LoadMessageAsync(IDocumentStore store, string senderId, string conversationId)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var r = store.QuerySession();
        var loaded = await r.Query<Message>()
            .Where(m => m.SenderId == senderId && m.ConversationId == conversationId)
            .FirstOrDefaultAsync(ct);
        Assert.NotNull(loaded);
        return loaded!;
    }

    private static async Task<GroupMessage> LoadGroupMessageAsync(IDocumentStore store, string senderId, string conversationId)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var r = store.QuerySession();
        var loaded = await r.Query<GroupMessage>()
            .Where(m => m.SenderId == senderId && m.ConversationId == conversationId)
            .FirstOrDefaultAsync(ct);
        Assert.NotNull(loaded);
        return loaded!;
    }

    /// <summary>The mutable acting-as marker for the tests: the managed account
    /// the helper acts for (null = no switch — the thin-token default).</summary>
    private sealed class MutableActingAsContext(string? actingAsOwnerId) : IActingAsContext
    {
        public string? ActingAsOwnerId { get; set; } = actingAsOwnerId;

        public void SetActingAs(string? ownerId) => ActingAsOwnerId = ownerId;
    }
}