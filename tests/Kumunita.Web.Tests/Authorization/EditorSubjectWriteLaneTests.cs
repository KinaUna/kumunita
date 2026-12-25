using System.Security.Claims;
using Kumunita.Core;
using Kumunita.Core.Authorization;
using Kumunita.Core.Events;
using Kumunita.Core.Identity;
using Kumunita.Core.Localization;
using Kumunita.Core.Moderation;
using Kumunita.Core.Posts;
using Kumunita.Core.UserInfo;
using Kumunita.Web.Controllers;
using Kumunita.Web.Localization;
using Kumunita.Web.Models;
using Kumunita.Web.Security;
using Marten;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Xunit;
using ClaimTypes = Kumunita.Core.Identity.ClaimTypes;

namespace Kumunita.Web.Tests;

/// <summary>
/// G13 (IMPROVE-SOCIETY round 4) — the **write** pre-gate unit: the
/// author-only write lanes' pre-gates (the <c>GET</c> edit-form + <c>POST</c>
/// submit + delete) compare the item's author against the **resolved editor**
/// (the managed account while acting in scope, the actor otherwise) via the
/// one shared <see cref="EditorSubject"/> resolution — not the raw actor (GD1).
/// <para>
/// This crosses the **controller → service** seam on the write lanes, the same
/// seam the render unit (<see cref="EditorSubjectTests"/>,
/// <see cref="EditorSubjectBatch2Tests"/>) pins for the Edit/Delete
/// affordances: the pre-gate is a side-effect-free shape gate (it does not
/// make the decision and does not write an audit row), the **service** stays
/// the authoritative write gate, and the mutation's
/// <see cref="IActingAuthorship.ResolveEditorAsync"/> is the **single** owner
/// of the one <c>delegation.edit</c> Allow row (GD2). ADR 0308 D1/D2 as
/// proposed — owner confirmation at close.
/// </para>
/// <para>
/// <b>Harness:</b> the <c>PostsController</c> reads the **sealed**
/// <see cref="PostService"/> and the group lane reads the **sealed**
/// <see cref="GroupPostService"/> — both driven through a real scratch store
/// (the <see cref="PostgresFixture"/> idiom). The critical wiring: the
/// controller's <see cref="EditorSubject"/> (the pre-gate resolution) and the
/// service's <see cref="IActingAuthorship"/> (the mutation's Allow-row owner)
/// share **one** <see cref="ActingAsContext"/> instance and **one**
/// <see cref="IUserInfoService"/> stub, so "acting in scope" resolves to the
/// managed account on both sides (the seam this unit pins) while the refusal's
/// <c>delegation.resolve</c> Deny row stays the stub's to write.
/// </para>
/// </summary>
public sealed class EditorSubjectWriteLaneTests(PostgresFixture fixture)
{
    // ── The one shared helper — the pre-gate resolution is side-effect-free ──
    //
    // The pre-gate (EditorSubject.ForAsync) must resolve the editor through
    // the side-effect-free ResolveAsync: it must NOT write the
    // delegation.edit Allow row (that row is the mutation's
    // ResolveEditorAsync's alone, GD2). This is the "no test asserts a render
    // or a pre-gate writes an Allow row" pin, made explicit at the seam.

    [Fact]
    public async Task PreGate_Resolution_IsSideEffectFree_NoAllowRow()
    {
        var userInfo = Substitute.For<IUserInfoService>();
        userInfo.CanActForAsync("subj-helper", "subj-ingrid", Arg.Any<string>()).Returns(true);
        userInfo.AppendEditAuditAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>()).Returns(Task.CompletedTask);

        var ctx = new ActingAsContext();
        ctx.SetActingAs("subj-ingrid"); // acting for Ingrid (in scope)
        var subject = new EditorSubject(new ActingAuthorship(ctx, userInfo), ctx);

        // The pre-gate resolution (render/pre-gate path) — resolves the
        // managed account as the editor...
        var editor = await subject.ForAsync(
            Principal("subj-helper"), HelperScope.HelperActionId.Post, "item-1");
        Assert.Equal("subj-ingrid", editor);

        // ...but writes NO delegation.edit Allow row (GD2 — the mutation owns
        // that row; the pre-gate is a shape gate).
        await userInfo.DidNotReceive().AppendEditAuditAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    // ── Posts (PostsController.Edit GET + POST) — the 403 shape ─────────────

    [Fact]
    public async Task PostsEdit_InScope_HelpOpensAndSubmits_IngridPost_SingleAllowRow()
    {
        var h = await BuildPosts(actingAs: "subj-ingrid", grant: true);

        // 1 — the in-scope helper can OPEN the edit form (no 403) for
        //    Ingrid's post (pre-G13 this was a Forbid).
        var get = await h.controller.Edit("p-ingrid");
        var view = Assert.IsType<ViewResult>(get);
        Assert.NotNull(view.Model);

        // 2 — and can SUBMIT it; the item changes and the redirect lands on
        //    the post.
        var post = await h.controller.Edit("p-ingrid", ValidPostModel("Updated body"));
        Assert.IsType<RedirectResult>(post);

        // 3 — exactly ONE delegation.edit Allow row (actor = helper, effective
        //    principal = managed, target = the item). The pre-gate wrote none
        //    (side-effect-free); the service's ResolveEditorAsync wrote the
        //    one (GD2 — the single audit owner).
        await h.userInfo.Received(1).AppendEditAuditAsync(
            "subj-helper", "subj-ingrid", "p-ingrid");

        // 4 — the item actually changed (the service's write, not the pre-gate).
        await using var read = h.store.QuerySession();
        var updated = await read.LoadAsync<Post>("p-ingrid");
        Assert.Equal("Updated body", updated.Body);
    }

    [Fact]
    public async Task PostsEdit_InScope_DeleteLane_OneAllowRow()
    {
        var h = await BuildPosts(actingAs: "subj-ingrid", grant: true);

        var result = await h.controller.DeletePost("p-ingrid");
        Assert.IsType<RedirectResult>(result);

        await h.userInfo.Received(1).AppendEditAuditAsync(
            "subj-helper", "subj-ingrid", "p-ingrid");

        await using var read = h.store.QuerySession();
        var deleted = await read.LoadAsync<Post>("p-ingrid");
        Assert.NotNull(deleted.DeletedAt);
    }

    [Fact]
    public async Task PostsEdit_NarrowedGrant_Refused_403_NoAllowRow_ItemUnchanged()
    {
        var h = await BuildPosts(actingAs: "subj-ingrid", grant: false);

        // The grant lacks the action: the pre-gate's seam refuses (the
        // delegation.resolve Deny row is the record), the lane's 403 shape,
        // and NO delegation.edit Allow row.
        Assert.IsType<ForbidResult>(await h.controller.Edit("p-ingrid"));
        Assert.IsType<ForbidResult>(await h.controller.Edit("p-ingrid", ValidPostModel("X")));

        await h.userInfo.DidNotReceive().AppendEditAuditAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
        // The refusal's Deny record (CanActForAsync answered false).
        await h.userInfo.Received().CanActForAsync(
            "subj-helper", "subj-ingrid", Arg.Any<string>());

        await using var read = h.store.QuerySession();
        var unchanged = await read.LoadAsync<Post>("p-ingrid");
        Assert.Equal("Original body", unchanged.Body);
    }

    [Fact]
    public async Task PostsEdit_NotActing_OwnItem_BehavesAsBefore_NoDelegationAudit()
    {
        // No marker: the helper edits their OWN item exactly as before. The
        // acting-marker machinery is absent, so no delegation audit is
        // introduced (the not-acting posture, GD2).
        var h = await BuildPosts(actingAs: null, grant: false);

        var post = await h.controller.Edit("p-helper", ValidPostModel("My own edit"));
        Assert.IsType<RedirectResult>(post);

        await h.userInfo.DidNotReceive().AppendEditAuditAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
        await h.userInfo.DidNotReceive().CanActForAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    // ── Group posts (GroupsController.EditGroupPost GET) — the 404 shape ───

    [Fact]
    public async Task GroupPostEdit_InScope_OpensIngridPost_SingleAllowRow_OnSubmit()
    {
        var h = await BuildGroupPost(actingAs: "subj-ingrid", grant: true);

        // The in-scope helper can OPEN Ingrid's group-post edit form (pre-G13
        // a 404); the GET pre-gate writes no Allow row (side-effect-free).
        var get = await h.controller.EditGroupPost("grp-1", "p-ingrid");
        Assert.IsType<ViewResult>(get);
        await h.userInfo.DidNotReceive().AppendEditAuditAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());

        // On submit the service writes the one Allow row and the item changes.
        var post = await h.controller.EditGroupPost(
            "grp-1", "p-ingrid", new GroupPostComposeViewModel { Title = "t", Body = "Updated" });
        Assert.IsType<RedirectResult>(post);
        await h.userInfo.Received(1).AppendEditAuditAsync(
            "subj-helper", "subj-ingrid", "p-ingrid");
    }

    [Fact]
    public async Task GroupPostEdit_NoWidening_HelpersOwnPost_NotEditableWhileActing()
    {
        // No widening: while acting for Ingrid the helper's OWN post must NOT
        // become editable (the editor is Ingrid, not the helper) — 404, and no
        // Allow row (the service never ran).
        var h = await BuildGroupPost(actingAs: "subj-ingrid", grant: true);
        await h.StorePost(SamplePost("p-helper", authorId: "subj-helper"));

        Assert.IsType<NotFoundResult>(await h.controller.EditGroupPost("grp-1", "p-helper"));
        await h.userInfo.DidNotReceive().AppendEditAuditAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    // ── Events (EventController.EditGet/EditPost/Delete) — the 403 shape ───

    [Fact]
    public async Task EventEdit_InScope_OpensAndSubmits_IngridEvent_SingleAllowRow()
    {
        var h = await BuildEvent(actingAs: "subj-ingrid", grant: true);

        var get = await h.controller.EditGet("ev-ingrid");
        Assert.IsType<ViewResult>(get);

        var post = await h.controller.EditPost("ev-ingrid", ValidEventModel("Updated body"));
        Assert.IsType<RedirectResult>(post);

        await h.userInfo.Received(1).AppendEditAuditAsync(
            "subj-helper", "subj-ingrid", "ev-ingrid");

        await using var read = h.store.QuerySession();
        var updated = await read.LoadAsync<Event>("ev-ingrid");
        Assert.Equal("Updated body", updated.Body);
    }

    [Fact]
    public async Task EventDelete_InScope_DeletesIngridEvent_SingleAllowRow()
    {
        var h = await BuildEvent(actingAs: "subj-ingrid", grant: true);

        var result = await h.controller.Delete("ev-ingrid");
        Assert.IsType<RedirectResult>(result);

        await h.userInfo.Received(1).AppendEditAuditAsync(
            "subj-helper", "subj-ingrid", "ev-ingrid");

        await using var read = h.store.QuerySession();
        var deleted = await read.LoadAsync<Event>("ev-ingrid");
        Assert.True(deleted.IsDeleted);
    }

    // ── Harness ─────────────────────────────────────────────────────────────

    private static ClaimsPrincipal Principal(string subjectId) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.Subject, subjectId),
            new Claim(ClaimTypes.Role, Roles.Member)], authenticationType: "test"));

    private static ILocalizationService LocalizationStub()
    {
        var localization = Substitute.For<ILocalizationService>();
        localization.ListLanguagesAsync().Returns(new List<LanguageCatalog>());
        localization.GetDefaultLanguageCodeAsync().Returns("en");
        return localization;
    }

    /// <summary>The live-grant + audit stub: <c>CanActForAsync</c> answers the
    /// grant flag (invariant C-4 re-read; the refusal's Deny row is this
    /// stub's to write); <c>AppendEditAuditAsync</c> completes as a no-op.</summary>
    private static IUserInfoService UserInfoStub(bool grant)
    {
        var userInfo = Substitute.For<IUserInfoService>();
        userInfo.CanActForAsync("subj-helper", "subj-ingrid", Arg.Any<string>()).Returns(grant);
        userInfo.AppendEditAuditAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>()).Returns(Task.CompletedTask);
        userInfo.GetProfileAsync(Arg.Any<string>()).Returns((Profile?)null);
        return userInfo;
    }

    private static IProfileSettingsService ProfileSettingsStub()
    {
        var p = Substitute.For<IProfileSettingsService>();
        p.GetProfilesAsync(Arg.Any<bool>()).Returns(Array.Empty<Profile>());
        p.GetComponentsAsync(Arg.Any<bool>()).Returns(Array.Empty<Component>());
        return p;
    }

    private static IGroupService GroupStub()
    {
        var g = Substitute.For<IGroupService>();
        g.GetGroupAsync("grp-1").Returns(new Group { Id = "grp-1", Name = "G", OwnerId = "subj-helper" });
        g.GetPublicGroupsAsync().Returns(Array.Empty<Group>());
        return g;
    }

    /// <summary>The read decision the lane-neutral read lanes re-run
    /// (<c>GetPostAsync</c> / <c>EventService.GetAsync</c>) must Allow for the
    /// actor (a non-draft, visible item) — a pure read decision, never the
    /// write gate.</summary>
    private static IAuthorizationService AllowAllRead()
    {
        var authz = Substitute.For<IAuthorizationService>();
        authz.CanAsync(Arg.Any<string>(), Arg.Any<AccessAction>(), Arg.Any<IAuditableResource>())
            .Returns(new Decision(true, AccessVia.Owner, "subj-ingrid"));
        return authz;
    }

    private static IDocumentStore BootStore(PostgresFixture fixture)
    {
        var conn = fixture.NewDatabaseAsync(TestContext.Current.CancellationToken).GetAwaiter().GetResult();
        var store = DocumentStore.For(opts =>
        {
            opts.Connection(conn);
            opts.DatabaseSchemaName = "mt";
            opts.Storage.Add<KumunitaFeature>();
            opts.Storage.Add<AuthorizationFeature>();
            CoreDocTypes.Configure(opts);
            PostDocTypes.Configure(opts);
            EventDocTypes.Configure(opts);
        });
        store.Storage.Database
            .ApplyAllConfiguredChangesToDatabaseAsync(null, null, TestContext.Current.CancellationToken)
            .GetAwaiter().GetResult();
        return store;
    }

    private static ActingAsContext CtxFor(string? actingAs)
    {
        var ctx = new ActingAsContext();
        if (actingAs is not null)
            ctx.SetActingAs(actingAs);
        return ctx;
    }

    private sealed record PostsH(PostsController controller, IDocumentStore store, IUserInfoService userInfo)
    {
        public Task StorePost(Post post) => StorePostAsync(store, post);
    }

    private async Task<PostsH> BuildPosts(string? actingAs, bool grant)
    {
        var userInfo = UserInfoStub(grant);
        var store = BootStore(fixture);
        // One shared context + one userInfo stub across the pre-gate (the
        // controller's EditorSubject) and the mutation (the service's
        // authorship) — the seam this unit pins.
        var ctx = CtxFor(actingAs);
        var authorship = new ActingAuthorship(ctx, userInfo);

        var ingridPost = SamplePost("p-ingrid", authorId: "subj-ingrid");
        ingridPost.Body = "Original body";
        await StorePostAsync(store, ingridPost);
        await StorePostAsync(store, SamplePost("p-helper", authorId: "subj-helper"));

        var posts = new PostService(userInfo, AllowAllRead(), store, actingAs: ctx, actingAuthorship: authorship);
        var controller = new PostsController(
            posts,
            Substitute.For<IModerationService>(),
            userInfo,
            Substitute.For<ICommunityMembershipService>(),
            ProfileSettingsStub(),
            GroupStub(),
            LocalizationStub(),
            store,
            editorSubject: new EditorSubject(authorship, ctx));
        WithPrincipal(controller, "subj-helper");
        return new PostsH(controller, store, userInfo);
    }

    private sealed record GroupPostH(GroupsController controller, IDocumentStore store, IUserInfoService userInfo)
    {
        public Task StorePost(Post post) => StorePostAsync(store, post);
    }

    private async Task<GroupPostH> BuildGroupPost(string? actingAs, bool grant)
    {
        var userInfo = UserInfoStub(grant);
        var store = BootStore(fixture);
        var ctx = CtxFor(actingAs);
        var authorship = new ActingAuthorship(ctx, userInfo);

        await StorePostAsync(store, SamplePost("p-ingrid", authorId: "subj-ingrid"));

        var groupPosts = new GroupPostService(store, Substitute.For<IAuthorizationService>(), ctx, authorship);
        var posts = new PostService(userInfo, AllowAllRead(), store, actingAs: ctx, actingAuthorship: authorship);

        var controller = new GroupsController(
            userInfo, GroupStub(), ProfileSettingsStub(), posts, LocalizationStub(), store,
            Substitute.For<IEventService>(),
            groupPosts: groupPosts,
            editorSubject: new EditorSubject(authorship, ctx));
        WithPrincipal(controller, "subj-helper");
        return new GroupPostH(controller, store, userInfo);
    }

    private sealed record EventH(EventController controller, IUserInfoService userInfo, IDocumentStore store)
    {
        public Task StoreEvent(Event ev) => StorePostAsync(store, ev);
    }

    private async Task<EventH> BuildEvent(string? actingAs, bool grant)
    {
        var userInfo = UserInfoStub(grant);
        var store = BootStore(fixture);
        var ctx = CtxFor(actingAs);
        var authorship = new ActingAuthorship(ctx, userInfo);

        await StorePostAsync(store, SampleEvent("ev-ingrid", authorId: "subj-ingrid"));

        var events = new EventService(store, AllowAllRead(), userInfo, actingAs: ctx, actingAuthorship: authorship);
        var controller = new EventController(
            events,
            userInfo,
            ProfileSettingsStub(),
            GroupStub(),
            LocalizationStub(),
            new EffectiveTimezoneResolver(userInfo, LocalizationStub(), new HttpContextAccessor()),
            editorSubject: new EditorSubject(authorship, ctx));
        WithPrincipal(controller, "subj-helper");
        return new EventH(controller, userInfo, store);
    }

    private static async Task StorePostAsync(IDocumentStore store, object post)
    {
        await using var session = store.LightweightSession();
        session.Store(post);
        await session.SaveChangesAsync();
    }

    private static void WithPrincipal(Controller controller, string subjectId)
    {
        var httpContext = new DefaultHttpContext { User = Principal(subjectId) };
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
        // The success lanes write TempData["info"] — a bare ControllerContext
        // has none, so the NoOp provider idiom (EventControllerTests).
        controller.TempData = new TempDataDictionary(httpContext, new NoOpTempDataProvider());
    }

    private sealed class NoOpTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object?> LoadTempData(HttpContext context) => new Dictionary<string, object?>();
        public void SaveTempData(HttpContext context, IDictionary<string, object?> values) { /* no-op */ }
    }

    // ── Valid form models (the composer's shape) ────────────────────────────

    private static PostComposeViewModel ValidPostModel(string body) => new()
    {
        ComponentId = "comp-1",
        Title = "t",
        Body = body,
        Audience = new AudienceEditorModel { Mode = "Any", Grants = "[]" },
    };

    private static EventEditorModel ValidEventModel(string body) => new()
    {
        Title = "t",
        Body = body,
        Start = new DateTime(2026, 10, 2, 9, 0, 0),
        End = new DateTime(2026, 10, 2, 13, 0, 0),
        Audience = new AudienceEditorModel { Mode = "Any", Grants = "[]" },
    };

    // ── Sample documents ────────────────────────────────────────────────────

    private static Post SamplePost(string id, string authorId) => new()
    {
        Id = id,
        AuthorId = authorId,
        GroupId = "grp-1", // non-empty ⇒ group lane (ADR 0013 G·2)
        ComponentId = "comp-1",
        Title = "T",
        Body = "B",
        Audience = new Audience(),
        Created = DateTimeOffset.UtcNow,
    };

    private static Event SampleEvent(string id, string authorId) => new()
    {
        Id = id,
        Title = "T",
        Body = "B",
        AuthorId = authorId,
        IsDraft = false,
        IsDeleted = false,
        Audience = new Audience(),
        Start = new DateTimeOffset(2026, 10, 2, 9, 0, 0, TimeSpan.Zero),
        End = new DateTimeOffset(2026, 10, 2, 13, 0, 0, TimeSpan.Zero),
        Created = DateTimeOffset.UtcNow,
    };
}
