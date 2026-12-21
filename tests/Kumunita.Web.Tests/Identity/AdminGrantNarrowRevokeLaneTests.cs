using Kumunita.Core;
using Kumunita.Core.Authorization;
using Kumunita.Core.Messaging;
using Kumunita.Core.Posts;
using Kumunita.Core.UserInfo;
using Kumunita.Web.Controllers;
using Marten;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Xunit;
using AccessAudit = Kumunita.Core.Authorization.AccessAudit;
using AccessOutcome = Kumunita.Core.Authorization.AccessOutcome;
using AccessVia = Kumunita.Core.Authorization.AccessVia;
using IActingAuthorship = Kumunita.Core.Authorization.IActingAuthorship;
using PostDraft = Kumunita.Core.Posts.PostDraft;

namespace Kumunita.Web.Tests.Identity;

/// <summary>
/// Narrowing and revoking a <b>live</b> helper grant from the admin queue
/// (ADR 0308 D3 — the removes-only lever after approval). The Web actions
/// (<see cref="ManagedAccountsController.NarrowGrant"/> /
/// <see cref="ManagedAccountsController.RevokeGrant"/>) delegate to the Core
/// seams <see cref="IUserInfoService.NarrowGrantAsync"/> /
/// <see cref="IUserInfoService.RevokeGrantAsync"/>; the seam-crossing pin
/// drives those actions against the real services and then asserts the
/// <b>enforcement</b> half: a message attempt as the managed account is
/// refused with a <c>delegation.resolve</c> deny audit row while <c>post</c>
/// still works, and a revoked grant refuses everything. The narrow / revoke
/// audit rows (<c>delegation.narrow</c> / <c>delegation.revoke</c>) ride the
/// Core seams (invariant C-3).
/// </summary>
public class AdminGrantNarrowRevokeLaneTests(PostgresFixture fixture)
{
    private const string Helper = "u-helper-g04";
    private const string Managed = "u-acting-managed-g04";
    private const string Admin = "u-admin-g04";

    private static IActingAuthorship NewSeam(IDocumentStore store, string? actingAsOwnerId)
        => new Kumunita.Core.Authorization.ActingAuthorship(
            new MutableActingAsContext(actingAsOwnerId), new UserInfoService(store));

    private async Task<IDocumentStore> BootStoreAsync()
    {
        var conn = await fixture.NewDatabaseAsync(TestContext.Current.CancellationToken);
        var store = DocumentStore.For(opts =>
        {
            opts.Connection(conn);
            opts.DatabaseSchemaName = "mt";
            opts.Storage.Add<KumunitaFeature>();
            opts.Storage.Add<AuthorizationFeature>();
            CoreDocTypes.Configure(opts);
            PostDocTypes.Configure(opts);
            MessagingDocTypes.Configure(opts);
        });
        await store.Storage.Database.ApplyAllConfiguredChangesToDatabaseAsync(
            null, null, TestContext.Current.CancellationToken);
        return store;
    }

    private sealed class MutableActingAsContext(string? actingAsOwnerId) : IActingAsContext
    {
        public string? ActingAsOwnerId { get; set; } = actingAsOwnerId;

        public void SetActingAs(string? ownerId) => ActingAsOwnerId = ownerId;
    }

    private sealed class NoOpTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object?> LoadTempData(HttpContext context) =>
            new Dictionary<string, object?>();
        public void SaveTempData(HttpContext context, IDictionary<string, object?> values) { }
    }

    private ManagedAccountsController AdminController(IDocumentStore store, IUserInfoService userInfo)
    {
        // The narrow / revoke actions delegate to IUserInfoService only, so
        // the ManagedAccountService's identity / guardian dependencies are
        // inert here (nulls — the actions never touch them).
        var controller = new ManagedAccountsController(
            new Kumunita.Core.UserInfo.ManagedAccountService(store, null!, userInfo, null!),
            userInfo,
            new MutableActingAsContext(null));
        var httpContext = new DefaultHttpContext();
        httpContext.User = new System.Security.Claims.ClaimsPrincipal(
            new System.Security.Claims.ClaimsIdentity(
                new[]
                {
                    new System.Security.Claims.Claim(Kumunita.Core.Identity.ClaimTypes.Subject, Admin),
                    new System.Security.Claims.Claim(Kumunita.Core.Identity.ClaimTypes.Role, Kumunita.Core.Identity.Roles.GlobalAdmin),
                },
                authenticationType: "test"));
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
        controller.TempData = new TempDataDictionary(httpContext, new NoOpTempDataProvider());
        return controller;
    }

    private static async Task<DelegationGrant> SeedLiveGrantAsync(IDocumentStore store)
    {
        var userInfo = new UserInfoService(store);
        return await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
    }

    private static async Task<Post> CreatePostAsync(
        IDocumentStore store, IActingAuthorship seam)
    {
        var userInfo = new UserInfoService(store);
        var svc = new PostService(userInfo, new AuthorizationService(store, userInfo), store,
            actingAs: new MutableActingAsContext(Managed), actingAuthorship: seam);
        await using var session = store.OpenSession(new Marten.Services.SessionOptions());
        return await svc.CreatePostAsync(
            new PostDraft("c-g04", "Acting title", "body acted",
                new Audience(AudienceMode.Any, [new AudienceGrant(GrantKind.User, "u-member")])),
            Helper, new HashSet<string> { Kumunita.Core.Identity.Roles.GlobalAdmin }, session);
    }

    [Fact]
    public async Task NarrowGrant_UntickingMessage_RefusesTheNextMessage_ButPostStillWorks()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        var grant = await SeedLiveGrantAsync(store);
        var controller = AdminController(store, userInfo);

        // The admin's scope editor posts the still-checked actions; `message`
        // is unticked, so it is absent from the post.
        var checkedScope = HelperScope.Preset
            .Where(id => id != HelperScope.HelperActionId.Message).ToArray();
        var result = await controller.NarrowGrant(grant.Id, checkedScope);
        Assert.IsType<RedirectToActionResult>(result);

        // The delegation.narrow audit row rode the Core seam (ADR 0308 D3).
        var ct = TestContext.Current.CancellationToken;
        await using var auditRead = store.QuerySession();
        var narrowRows = await auditRead.Query<AccessAudit>()
            .Where(a => a.Action == "delegation.narrow" && a.TargetId == grant.Id)
            .ToListAsync(ct);
        Assert.Single(narrowRows);
        Assert.Equal(Admin, narrowRows[0].ActorId);
        Assert.Equal(AccessOutcome.Allow, narrowRows[0].Outcome);

        // Enforcement: the next message attempt as the managed account is
        // refused, with the delegation.resolve deny audit row.
        var messaging = new MessagingService(store, actingAs: new MutableActingAsContext(Managed),
            actingAuthorship: NewSeam(store, Managed));
        await messaging.SetMessagingEnabledAsync(true, Admin);
        var convo = await messaging.OpenConversationAsync(Helper, "bob");
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => messaging.SendAsync(convo.Id, Helper, "a message"));

        await using var refuseRead = store.QuerySession();
        var denyRows = await refuseRead.Query<AccessAudit>()
            .Where(a => a.Action == "delegation.resolve")
            .ToListAsync(ct);
        Assert.Single(denyRows);
        Assert.Equal(AccessOutcome.Deny, denyRows[0].Outcome);
        Assert.Equal(AccessVia.Delegation, denyRows[0].Via);
        Assert.Equal(Helper, denyRows[0].ActorId);
        Assert.Equal(Managed, denyRows[0].EffectivePrincipalId);

        // `post` still works — narrowing removed `message` only.
        var post = await CreatePostAsync(store, NewSeam(store, Managed));
        Assert.Equal(Managed, post.AuthorId);
        Assert.Equal(Helper, post.ActedById);
    }

    [Fact]
    public async Task RevokeGrant_RefusesTheNextMessage_AndPostsAuditRow()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        var grant = await SeedLiveGrantAsync(store);
        var controller = AdminController(store, userInfo);

        var result = await controller.RevokeGrant(grant.Id);
        Assert.IsType<RedirectToActionResult>(result);

        var ct = TestContext.Current.CancellationToken;
        await using var auditRead = store.QuerySession();
        var revokeRows = await auditRead.Query<AccessAudit>()
            .Where(a => a.Action == "delegation.revoke" && a.TargetId == grant.Id)
            .ToListAsync(ct);
        Assert.Single(revokeRows);
        Assert.Equal(Admin, revokeRows[0].ActorId);

        // A revoked grant refuses the next acting write (the live-grant
        // re-check, invariant C-4).
        var messaging = new MessagingService(store, actingAs: new MutableActingAsContext(Managed),
            actingAuthorship: NewSeam(store, Managed));
        await messaging.SetMessagingEnabledAsync(true, Admin);
        var convo = await messaging.OpenConversationAsync(Helper, "bob");
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => messaging.SendAsync(convo.Id, Helper, "a message"));
    }
}
