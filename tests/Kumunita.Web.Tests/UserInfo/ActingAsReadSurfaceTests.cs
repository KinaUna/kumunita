using System.Security.Claims;
using Kumunita.Core;
using Kumunita.Core.Authorization;
using Kumunita.Core.Identity;
using Kumunita.Core.Localization;
using Kumunita.Core.Messaging;
using Kumunita.Core.Notifications;
using Kumunita.Core.UserInfo;
using Kumunita.Web.Controllers;
using Kumunita.Web.Models;
using Kumunita.Web.Security;
using Marten;
using Marten.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Kumunita.Web.Tests.UserInfo;

/// <summary>
/// The "read as the managed account while acting" surface (ADR 0308 D9):
/// while a helper is acting for a managed account (the acting-as marker is
/// set), <c>/notifications</c> and <c>/messages</c> read the <b>managed
/// account's</b> inbox and message threads — the signed-in subject is used
/// only when no switch is set. The reply lane keeps passing the signed-in
/// subject to the service, so the shared acting-as authorship seam (ADR 0308
/// D4) resolves the FD2 pair there; no second authorship path is invented.
/// <para>
/// **Done-when:** acting as Ingrid, <c>/notifications</c> and
/// <c>/messages</c> show <b>her</b> rows; switching back shows the helper's.
/// The switch is modelled on the landed acting-as tests — the same marker
/// shape the middleware fills (the per-request <see cref="IActingAsContext"/>,
/// the thin-token invariant, ADR 0001 §B — never an identity claim). The
/// notifications side is a live scratch-Postgres store (the
/// <c>NotificationsControllerTests</c> real-store precedent); the messages
/// side pins the routing with NSubstitute seams (the
/// <c>MessagesControllerTests</c> harness shape) — the point of the unit is
/// <i>which subject id reaches the service</i>.
/// </para>
/// </summary>
public class ActingAsReadSurfaceTests(PostgresFixture fixture)
{
    // The signed-in helper's subject id — deliberately shaped so the lane-code
    // ratchet (the case-insensitive `(F|U|C|R|A|O|...)<digits>` token scan)
    // sees no lane-code token in the literals: letter suffixes, not digits.
    private const string HelperId = "subj-actingas-helper";
    private const string ManagedId = "subj-actingas-ingrid";

    // ── The notifications inbox: acting → her rows; no marker → the helper's ──

    [Fact]
    public async Task Notifications_Index_Acting_ReadsTheManagedAccountsInbox_NotTheHelpers()
    {
        var store = await BootStoreAsync();
        await PlantNotification(store, ManagedId, "notification:actingas-managed-one", readAt: null);
        await PlantNotification(store, HelperId, "notification:actingas-helper-one", readAt: null);

        // Acting as Ingrid (the marker set — the shape the middleware fills).
        var acting = BuildNotifications(store, SwitchedTo(ManagedId));
        var view = Assert.IsType<ViewResult>(await acting.Index());
        var vm = Assert.IsType<NotificationsInboxViewModel>(view.ViewData.Model);
        Assert.Equal(new[] { "notification:actingas-managed-one" },
            vm.Notifications.Select(n => n.IdempotencyKey));

        // No marker (switched back) — the helper's own rows again.
        var own = BuildNotifications(store, new ActingAsContext());
        var ownView = Assert.IsType<ViewResult>(await own.Index());
        var ownVm = Assert.IsType<NotificationsInboxViewModel>(ownView.ViewData.Model);
        Assert.Equal(new[] { "notification:actingas-helper-one" },
            ownVm.Notifications.Select(n => n.IdempotencyKey));
    }

    // ── The notifications mark-read lane: acting → her row ─────────────────

    [Fact]
    public async Task Notifications_MarkRead_Acting_MarksTheManagedAccountsRow()
    {
        var store = await BootStoreAsync();
        var targetKey = "notification:actingas-managed-mark";
        await PlantNotification(store, ManagedId, targetKey, readAt: null);
        await PlantNotification(store, HelperId, "notification:actingas-helper-unread", readAt: null);
        var targetId = (await FindRowIdAsync(store, targetKey))!;

        var acting = BuildNotifications(store, SwitchedTo(ManagedId));
        var redirect = Assert.IsType<RedirectToActionResult>(await acting.MarkRead(targetId));
        Assert.Equal(nameof(NotificationsController.Index), redirect.ActionName);

        var row = await LoadRowAsync(store, targetId);
        Assert.NotNull(row?.ReadAt);
        Assert.Equal(1, await CountUnreadAsync(store, HelperId));
    }

    // ── The messages list: acting → her conversations ──────────────────────

    [Fact]
    public async Task Messages_Index_Acting_ListsTheManagedAccountsConversations()
    {
        var (controller, messaging) = BuildMessages(actingAs: SwitchedTo(ManagedId));
        messaging.ListConversationsAsync(ManagedId, 1, Arg.Any<int?>())
            .Returns(new ConversationList([], HasMore: false));

        var view = Assert.IsType<ViewResult>(await controller.Index(null));
        var model = Assert.IsType<MessagesController.MessagesIndexViewModel>(view.ViewData.Model);
        Assert.False(model.Disabled);

        // The service was asked for the MANAGED account's conversations, never
        // the signed-in helper's.
        await messaging.Received(1).ListConversationsAsync(ManagedId, 1, Arg.Any<int?>());
        await messaging.DidNotReceive()
            .ListConversationsAsync(HelperId, Arg.Any<int>(), Arg.Any<int?>());
    }

    // ── The messages list with no switch: the helper's own ─────────────────

    [Fact]
    public async Task Messages_Index_NoSwitch_ListsTheHelpersOwnConversations()
    {
        var (controller, messaging) = BuildMessages(actingAs: new ActingAsContext());
        messaging.ListConversationsAsync(HelperId, 1, Arg.Any<int?>())
            .Returns(new ConversationList([], HasMore: false));

        var view = Assert.IsType<ViewResult>(await controller.Index(null));
        Assert.IsType<MessagesController.MessagesIndexViewModel>(view.ViewData.Model);

        await messaging.Received(1).ListConversationsAsync(HelperId, 1, Arg.Any<int?>());
        await messaging.DidNotReceive()
            .ListConversationsAsync(ManagedId, Arg.Any<int>(), Arg.Any<int?>());
    }

    // ── The thread page: acting → her thread; the mark-read is hers ────────

    [Fact]
    public async Task Messages_Thread_Acting_ReadsTheManagedAccountsThread_AndMarksItRead()
    {
        var (controller, messaging) = BuildMessages(actingAs: SwitchedTo(ManagedId));
        var convo = new ConversationRef(
            Id: "conv-actingas-0001", OtherParticipantId: "subj-actingas-carol",
            OtherDisplayName: "Carol", LastMessageBody: "Hi",
            LastMessageAt: new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero),
            UnreadCount: 1);
        messaging.GetConversationAsync("conv-actingas-0001", ManagedId, 1, Arg.Any<int?>())
            .Returns(new ConversationDetail(convo, [], HasMore: false));

        var view = Assert.IsType<ViewResult>(await controller.Thread("conv-actingas-0001", null));
        var model = Assert.IsType<MessagesController.MessagesThreadViewModel>(view.ViewData.Model);

        // The thread read + the D8 mark-read both ran for the managed account.
        await messaging.Received(1).GetConversationAsync("conv-actingas-0001", ManagedId, 1, Arg.Any<int?>());
        await messaging.Received(1).MarkReadAsync("conv-actingas-0001", ManagedId);
        await messaging.DidNotReceive()
            .GetConversationAsync(Arg.Any<string>(), HelperId, Arg.Any<int>(), Arg.Any<int?>());
        await messaging.DidNotReceive()
            .MarkReadAsync(Arg.Any<string>(), HelperId);
    }

    // ── The reply lane: the signed-in subject reaches the service ──────────

    [Fact]
    public async Task Messages_Send_Acting_PassesTheSignedInSubject_ToTheAuthorshipSeam()
    {
        var (controller, messaging) = BuildMessages(actingAs: SwitchedTo(ManagedId));

        var redirect = Assert.IsType<RedirectResult>(await controller.Send("conv-actingas-0001", "Hello there"));

        // The reply rides the service's acting-as authorship seam: the
        // controller passes the SIGNED-IN helper, and the service resolves
        // the FD2 pair (SenderId = the managed account, ActedById = the
        // helper) from the request marker — never the managed id directly.
        await messaging.Received(1).SendAsync("conv-actingas-0001", HelperId, "Hello there");
        await messaging.DidNotReceive()
            .SendAsync(Arg.Any<string>(), ManagedId, Arg.Any<string>());
        Assert.Equal("/messages/conv-actingas-0001", redirect.Url);
    }

    // ── Harness ──────────────────────────────────────────────────────────────

    /// <summary>The per-request acting-as context with the switch set.</summary>
    private static IActingAsContext SwitchedTo(string ownerId)
    {
        var actingAs = new ActingAsContext();
        actingAs.SetActingAs(ownerId);
        return actingAs;
    }

    private async Task<IDocumentStore> BootStoreAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        var conn = await fixture.NewDatabaseAsync(ct);
        var store = DocumentStore.For(opts =>
        {
            opts.Connection(conn);
            opts.DatabaseSchemaName = "mt";
            opts.Storage.Add<KumunitaFeature>();
            opts.Storage.Add<AuthorizationFeature>();
            CoreDocTypes.Configure(opts);
            PostDocTypes.Configure(opts);
            NotificationDocTypes.Configure(opts);
        });
        await store.Storage.Database.ApplyAllConfiguredChangesToDatabaseAsync(null, null, ct);
        return store;
    }

    private static async Task PlantNotification(IDocumentStore store, string recipientId,
        string key, DateTimeOffset? readAt)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var w = store.OpenSession(new SessionOptions());
        w.Store(new Notification
        {
            Id = Guid.NewGuid().ToString("N"),
            RecipientId = recipientId,
            Kind = NotificationKinds.PostReply,
            IdempotencyKey = key,
            SourceId = key.Split(':')[^1],
            Subject = "S",
            Body = "B",
            Created = DateTimeOffset.UtcNow,
            ReadAt = readAt,
        });
        await w.SaveChangesAsync(ct);
    }

    private static async Task<string?> FindRowIdAsync(IDocumentStore store, string idempotencyKey)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var q = store.QuerySession();
        return (await q.Query<Notification>()
            .Where(n => n.IdempotencyKey == idempotencyKey)
            .FirstOrDefaultAsync(ct))?.Id;
    }

    private static async Task<Notification?> LoadRowAsync(IDocumentStore store, string notificationId)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var q = store.QuerySession();
        return await q.LoadAsync<Notification>(notificationId, ct);
    }

    private static async Task<int> CountUnreadAsync(IDocumentStore store, string recipientId)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var q = store.QuerySession();
        return await q.Query<Notification>()
            .Where(n => n.RecipientId == recipientId && n.ReadAt == null)
            .CountAsync(ct);
    }

    /// <summary>
    /// Builds the <see cref="NotificationsController"/> over a real
    /// <see cref="NotificationService"/> on the scratch store with the
    /// acting-as context injected (the read-as seam the unit adds).
    /// </summary>
    private static NotificationsController BuildNotifications(IDocumentStore store,
        IActingAsContext actingAs)
    {
        var service = new NotificationService(store, Substitute.For<IUserInfoService>(),
            Substitute.For<ITranslationProvider>(), Substitute.For<IMailerStage>());
        return WithSubject(new NotificationsController(service, actingAs: actingAs), HelperId);
    }

    /// <summary>
    /// Builds the <see cref="MessagesController"/> with NSubstitute seams and
    /// the acting-as context injected. The instance toggle and the per-actor
    /// gate default to on; the profile reads return the managed account's
    /// profile, so <c>PageSizeAsync</c> and the thread's actor display name
    /// resolve against the effective (acting-as) subject.
    /// </summary>
    private static (MessagesController controller, IMessagingService messaging) BuildMessages(
        IActingAsContext actingAs)
    {
        var messaging = Substitute.For<IMessagingService>();
        messaging.IsMessagingEnabledAsync().Returns(true);
        messaging.IsMessagingAllowedForAsync(Arg.Any<string>()).Returns(true);
        var userInfo = Substitute.For<IUserInfoService>();
        userInfo.GetProfileAsync(Arg.Any<string>())
            .Returns(new Profile { SubjectId = ManagedId, DisplayName = "Ingrid" });
        var profileSettings = Substitute.For<IProfileSettingsService>();
        profileSettings.GetProfilesAsync(Arg.Any<bool>()).Returns(Array.Empty<Profile>());
        var controller = WithSubject(
            new MessagesController(NullLogger<MessagesController>.Instance, messaging,
                userInfo, profileSettings, actingAs: actingAs),
            HelperId);
        return (controller, messaging);
    }

    /// <summary>
    /// Wires the signed-in principal (the thin-token subject claim — never an
    /// acting-as claim, ADR 0001 §B) + a no-op TempData provider.
    /// </summary>
    private static TController WithSubject<TController>(TController controller, string subjectId)
        where TController : Controller
    {
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                new[] { new Claim(Kumunita.Core.Identity.ClaimTypes.Subject, subjectId) },
                authenticationType: "test")),
        };
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
        controller.TempData = new TempDataDictionary(
            new DefaultHttpContext(), new NoOpTempDataProvider());
        return controller;
    }

    private sealed class NoOpTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object?> LoadTempData(HttpContext context) =>
            new Dictionary<string, object?>();
        public void SaveTempData(HttpContext context, IDictionary<string, object?> values)
        {
            // no-op — the assertion target is the routed subject id, not the bag
        }
    }
}
