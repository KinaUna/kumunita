using Kumunita.Core;
using Kumunita.Core.Authorization;
using Kumunita.Core.Identity;
using Kumunita.Core.GroupMessaging;
using Kumunita.Core.Messaging;
using Kumunita.Core.UserInfo;
using Marten;
using Xunit;

namespace Kumunita.Core.Tests;

/// <summary>
/// The <c>ActedById</c> (additive, ADR 0004 §B.1) **batch-3** write lanes — the
/// managed-account helper seam's write side (ADR 0308 D4): while a helper acts
/// for a managed account, the batch-3 write lanes record the acting-as owner
/// (<c>ActedById</c>) alongside the sending actor (<c>SenderId</c>). The two
/// surfaces: the 1:1 send lane (<c>MessagingService.SendAsync</c>) and the
/// group send lane (<c>GroupMessagingService.SendAsync</c>). The acting-as
/// state is read from the request-scoped <see cref="IActingAsContext"/> seam,
/// never an identity claim (the thin-token invariant, ADR 0308 D9 + ADR 0001
/// §B). The display contract's *"· via {helper}"* render (ADR 0308 D4) hangs
/// off this pair — the rendering is the follow-on <c>_Byline</c> unit, this
/// harness pins the storage half.
/// <para>
/// Same harness shape as <c>ActedByIdWriteLaneTestsBatch2</c> (the batch-2
/// pins): a fresh scratch Postgres DB per test (<see cref="PostgresFixture"/>),
/// the Marten store bootstrapped with the features + doc registrations, applied
/// via <c>ApplyAllConfiguredChangesToDatabaseAsync</c>.
/// </para>
/// </summary>
public class ActedByIdWriteLaneTestsBatch3(PostgresFixture fixture)
{
    // The acting pair, pinned here once: the signed-in principal (the helper /
    // the actorId the send lane receives) and the managed account the helper
    // acts for (the acting-as marker / IActingAsContext).
    private const string Managed = "u-acting-managed-b3";

    // ── 1 — acting 1:1 message stores both ids ────────────────────────────

    [Fact(DisplayName = "SendAsync (1:1): acting message stores SenderId=actor and ActedById=managed")]
    public async Task SendAsync_WhileActing_StoresBothIds()
    {
        var store = await BootStoreAsync();
        var svc = new MessagingService(store, actingAs: new MutableActingAsContext(Managed));
        await svc.SetMessagingEnabledAsync(true, "u-admin");

        var convo = await svc.OpenConversationAsync("alice", "bob");
        await svc.SendAsync(convo.Id, "alice", "a message");

        var loaded = await LoadMessageAsync(store, "alice", convo.Id);
        Assert.Equal("alice", loaded.SenderId);
        Assert.Equal(Managed, loaded.ActedById);
    }

    [Fact(DisplayName = "SendAsync (1:1): no acting-as marker keeps ActedById null (the sender is themself)")]
    public async Task SendAsync_WithoutSwitch_StoresNullActedById()
    {
        var store = await BootStoreAsync();
        var svc = new MessagingService(store, actingAs: new MutableActingAsContext(null));
        await svc.SetMessagingEnabledAsync(true, "u-admin");

        var convo = await svc.OpenConversationAsync("alice", "bob");
        await svc.SendAsync(convo.Id, "alice", "a message");

        var loaded = await LoadMessageAsync(store, "alice", convo.Id);
        Assert.Equal("alice", loaded.SenderId);
        Assert.Null(loaded.ActedById);
    }

    // ── 2 — acting group message stores both ids ──────────────────────────

    [Fact(DisplayName = "SendAsync (group): acting message stores SenderId=actor and ActedById=managed")]
    public async Task SendGroupAsync_WhileActing_StoresBothIds()
    {
        var store = await BootStoreAsync();
        var oneToOne = new MessagingService(store);
        await oneToOne.SetMessagingEnabledAsync(true, "u-admin");
        var svc = new GroupMessagingService(store, actingAs: new MutableActingAsContext(Managed));

        var convo = await svc.OpenGroupAsync("alice", ["bob"]);
        await svc.SendAsync(convo.Id, "alice", "a group message");

        var loaded = await LoadGroupMessageAsync(store, "alice", convo.Id);
        Assert.Equal("alice", loaded.SenderId);
        Assert.Equal(Managed, loaded.ActedById);
    }

    [Fact(DisplayName = "SendAsync (group): no acting-as marker keeps ActedById null (the sender is themself)")]
    public async Task SendGroupAsync_WithoutSwitch_StoresNullActedById()
    {
        var store = await BootStoreAsync();
        var oneToOne = new MessagingService(store);
        await oneToOne.SetMessagingEnabledAsync(true, "u-admin");
        var svc = new GroupMessagingService(store, actingAs: new MutableActingAsContext(null));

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
        var oneToOne = new MessagingService(store);
        await oneToOne.SetMessagingEnabledAsync(true, "u-admin");
        var group = new GroupMessagingService(store);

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