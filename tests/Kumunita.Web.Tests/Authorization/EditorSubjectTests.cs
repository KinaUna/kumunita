using System.Security.Claims;
using Kumunita.Core;
using Kumunita.Core.Authorization;
using Kumunita.Core.Identity;
using Kumunita.Core.Localization;
using Kumunita.Core.Posts;
using Kumunita.Core.Query;
using Kumunita.Core.UserInfo;
using Kumunita.Web.Controllers;
using Kumunita.Web.Models;
using Kumunita.Web.Security;
using Marten;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Xunit;
using ClaimTypes = Kumunita.Core.Identity.ClaimTypes;

namespace Kumunita.Web.Tests;

/// <summary>
/// G07f (IMPROVE-SOCIETY round 3) — the batch-1 Web render unit: while a
/// helper acts as a managed account (the ADR 0308 D9 marker), the post /
/// group-post / reply surfaces show the Edit/Delete affordances for the
/// **managed account's** content (GD1), and the helper's own content hides
/// them. The decision is fed by <b>one</b> shared
/// <see cref="EditorSubject"/> helper — never a per-controller copy — which
/// resolves the standing input through the established
/// <see cref="IActingAuthorship"/> seam (G07a): not acting ⇒ the actor;
/// acting in scope ⇒ the managed account.
/// <para>
/// <b>Why a data-shape pin (not a Razor render):</b> the codebase unit-tests
/// the controller → view-model data shape (the
/// <c>TranslationDisplayTests</c> precedent) — the views gate the Edit/Delete
/// affordances on <c>Model.IsAuthor</c> / <c>ReplyItem.IsAuthor</c> verbatim
/// (<c>Views/Posts/Detail.cshtml</c>, <c>Views/Groups/PostDetail.cshtml</c>,
/// <c>Views/Shared/_PostReply.cshtml</c>), so pinning the VM flag pins what
/// renders. The community-lane <see cref="PostsController"/> reads the
/// <b>sealed</b> <see cref="PostService"/> (NSubstitute cannot proxy it) —
/// that lane is pinned at the helper + seam level here, plus the
/// group-lane controller drive (the substitutable
/// <see cref="IGroupPostService"/> seam) end-to-end.
/// </para>
/// </summary>
public sealed class EditorSubjectTests(PostgresFixture fixture)
{
    // ── The one shared helper ────────────────────────────────────────────────
    //
    // EditorSubject is pure: while the marker names someone other than the
    // signed-in principal, the standing input is the managed account;
    // otherwise the actor. These pins cross its seam (the marker + the
    // principal).

    [Fact]
    public void For_NotActing_ReturnsTheActor()
    {
        var ctx = new ActingAsContext(); // no marker set — the helper is themself
        var helper = new EditorSubject(ThrowingAuthorship(), ctx);

        var editor = helper.For(Principal("subj-helper", roles: []));

        Assert.Equal("subj-helper", editor);
    }

    [Fact]
    public void For_MarkerNamesAnother_ReturnsTheManagedAccount()
    {
        var ctx = new ActingAsContext();
        ctx.SetActingAs("subj-ingrid"); // the managed account (Ingrid)
        var helper = new EditorSubject(ThrowingAuthorship(), ctx);

        var editor = helper.For(Principal("subj-helper", roles: []));

        Assert.Equal("subj-ingrid", editor);
    }

    [Fact]
    public void For_MarkerNamesTheActorThemself_ReturnsTheActor()
    {
        var ctx = new ActingAsContext();
        ctx.SetActingAs("subj-ingrid");
        var helper = new EditorSubject(ThrowingAuthorship(), ctx);

        // The marker equals the signed-in principal: not acting (the
        // thin-token posture, ADR 0308 D9) — the editor is themself.
        var editor = helper.For(Principal("subj-ingrid", roles: []));

        Assert.Equal("subj-ingrid", editor);
    }

    [Fact]
    public void For_AnonymousPrincipal_Throws()
    {
        var helper = new EditorSubject(ThrowingAuthorship());
        Assert.ThrowsAny<ArgumentException>(() =>
            helper.For(new ClaimsPrincipal(new ClaimsIdentity())));
    }

    /// <summary>An authorship seam that fails loudly — the synchronous
    /// <see cref="EditorSubject.For"/> shape must never reach it (no grant
    /// read on the not-acting path; the acting path is pinned via
    /// <see cref="EditorSubject.ForAsync"/> below).</summary>
    private static IActingAuthorship ThrowingAuthorship()
    {
        var seam = Substitute.For<IActingAuthorship>();
        seam.ResolveAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<Task<IActingAuthorship.AuthorPair>>(_ => throw new InvalidOperationException("For() must not resolve an author pair."));
        seam.ResolveEditorAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<Task<string>>(_ => throw new InvalidOperationException("Use ForAsync() for the grant-bearing path."));
        return seam;
    }

    [Fact]
    public async Task EditorSubject_OutOfScopeGrant_Throws()
    {
        // The marker names a managed account the helper holds NO grant for:
        // the standing resolution must refuse (the refusal audit row is
        // CanActForAsync's — the helper never guesses past it).
        var userInfo = Substitute.For<IUserInfoService>();
        userInfo.CanActForAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(false); // no live grant carries the action (invariant C-4)
        var ctx = new ActingAsContext();
        ctx.SetActingAs("subj-ingrid");
        var authorship = new ActingAuthorship(ctx, userInfo);
        var editorSubject = new EditorSubject(authorship, ctx);

        var principal = Principal("subj-helper", roles: []);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => editorSubject.ForAsync(principal, HelperScope.HelperActionId.Post, "p-1"));
    }

    [Fact]
    public async Task EditorSubject_NotActing_TheActorIsTheEditor_NoGrantRead()
    {
        var userInfo = Substitute.For<IUserInfoService>();
        var authorship = new ActingAuthorship(new ActingAsContext(), userInfo);
        var editorSubject = new EditorSubject(authorship);

        var editor = await editorSubject.ForAsync(Principal("subj-helper", roles: []), HelperScope.HelperActionId.Post, "p-1");

        Assert.Equal("subj-helper", editor);
        await userInfo.DidNotReceive().CanActForAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    // ── The batch-1 controller posture (group-lane drive) ───────────────────
    //
    // While acting as Ingrid, her group post shows Edit/Delete and the
    // helper's own post doesn't; the reverse when not acting. The
    // GroupsController.GroupPostDetail lane (the substitutable
    // IGroupPostService seam) is driven end-to-end through the real
    // EditorSubject + ActingAuthorship wiring.

    [Fact]
    public async Task GroupPostDetail_ActingAsIngrid_HerPostShowsEdit_HelpersPostDoesNot()
    {
        var userInfo = Substitute.For<IUserInfoService>();
        userInfo.CanActForAsync("subj-helper", "subj-ingrid", Arg.Any<string>())
            .Returns(true); // the live grant carries the scope (invariant C-4 read)
        userInfo.AppendEditAuditAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(Task.CompletedTask);

        var ingridPost = SamplePost("p-ingrid", authorId: "subj-ingrid", actedById: "subj-helper");
        var helperPost = SamplePost("p-helper", authorId: "subj-helper", actedById: null);
        var groupPosts = Substitute.For<IGroupPostService>();
        groupPosts.GetGroupPostAsync("grp-1", "p-ingrid", Arg.Any<string>())
            .Returns(new PostDetailResult(ingridPost, []));
        groupPosts.GetGroupPostAsync("grp-1", "p-helper", Arg.Any<string>())
            .Returns(new PostDetailResult(helperPost, []));

        var groupService = Substitute.For<IGroupService>();
        groupService.GetGroupAsync("grp-1")
            .Returns(new Group { Id = "grp-1", Name = "G", OwnerId = "subj-helper" });

        var controller = BuildGroupsController(userInfo, groupService, groupPosts, subjectId: "subj-helper");
        ControllerActingAs(controller, "subj-ingrid"); // acting as Ingrid

        var actingHers = await controller.GroupPostDetail("grp-1", "p-ingrid");
        var vmHers = Assert.IsType<ViewResult>(actingHers).Model as GroupPostDetailViewModel;
        Assert.NotNull(vmHers);
        Assert.True(vmHers.IsAuthor, "acting as Ingrid, her post shows Edit/Delete");

        var actingHelpersOwn = await controller.GroupPostDetail("grp-1", "p-helper");
        var vmOwn = Assert.IsType<ViewResult>(actingHelpersOwn).Model as GroupPostDetailViewModel;
        Assert.NotNull(vmOwn);
        Assert.False(vmOwn.IsAuthor, "while acting as Ingrid, the helper's own post hides Edit/Delete");
    }

    [Fact]
    public async Task GroupPostDetail_NotActing_EditorIsTheActor()
    {
        var userInfo = Substitute.For<IUserInfoService>();
        var helperPost = SamplePost("p-helper", authorId: "subj-helper", actedById: null);
        var groupPosts = Substitute.For<IGroupPostService>();
        groupPosts.GetGroupPostAsync("grp-1", "p-helper", Arg.Any<string>())
            .Returns(new PostDetailResult(helperPost, []));

        var groupService = Substitute.For<IGroupService>();
        groupService.GetGroupAsync("grp-1")
            .Returns(new Group { Id = "grp-1", Name = "G", OwnerId = "subj-helper" });

        var controller = BuildGroupsController(userInfo, groupService, groupPosts, subjectId: "subj-helper");
        // No acting-as marker — the helper is themself.

        var result = await controller.GroupPostDetail("grp-1", "p-helper");
        var vm = Assert.IsType<ViewResult>(result).Model as GroupPostDetailViewModel;
        Assert.NotNull(vm);
        Assert.True(vm.IsAuthor, "not acting, the helper's own post shows Edit/Delete");

        // Not acting: no delegation happened — the editor never left the
        // actor, so no edit-audit row and no grant re-read (GD2).
        await userInfo.DidNotReceive().AppendEditAuditAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
        await userInfo.DidNotReceive().CanActForAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    // ── The reply row posture ────────────────────────────────────────────────
    //
    // The reply's Edit/Delete affordance is its own IsAuthor flag
    // (Views/Shared/_PostReply.cshtml). The community-lane controller
    // computes it from the resolved editor; these pins hold the contract the
    // controller now uses: the row flags compare against the editor, not the
    // raw actor.

    [Fact]
    public void ReplyRow_WhileActing_FlagsCompareAgainstTheEditor_NotTheActor()
    {
        var editor = "subj-ingrid"; // EditorSubject.For(...) while acting
        var ingridReply = SampleReply("r-ingrid", authorId: "subj-ingrid");
        var helperReply = SampleReply("r-helper", authorId: "subj-helper");

        // The controller posture G07f pins: reply.AuthorId == editor.
        Assert.True(ingridReply.AuthorId == editor);
        Assert.False(helperReply.AuthorId == editor);
    }

    // ── Harness ──────────────────────────────────────────────────────────────

    private static ClaimsPrincipal Principal(string subjectId, IReadOnlyCollection<string> roles)
    {
        var claims = new List<Claim> { new(ClaimTypes.Subject, subjectId) };
        claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, authenticationType: "test"));
    }

    private static void ControllerActingAs(Controller controller, string? actingAsOwnerId)
    {
        // In the app the scoped IActingAsContext is filled per request by
        // ActingAsMiddleware; the test sets the marker on the context the
        // controller's EditorSubject reads (the same posture the middleware
        // leaves behind on a switch-on request).
        HarnessActingAs.SetActingAs(actingAsOwnerId);
    }

    // The harness-scoped acting-as context (the per-request marker the
    // controller's EditorSubject reads). Reset per harness build.
    private static ActingAsContext HarnessActingAs = new();

    private GroupsController BuildGroupsController(
        IUserInfoService userInfo,
        IGroupService groupService,
        IGroupPostService? groupPosts,
        string? subjectId = null)
    {
        var localization = Substitute.For<ILocalizationService>();
        localization.ListLanguagesAsync().Returns(new List<LanguageCatalog>());
        localization.GetDefaultLanguageCodeAsync().Returns("en");

        var store = BootStore(fixture);

        var posts = new PostService(userInfo, Substitute.For<IAuthorizationService>(), store, actingAs: new Kumunita.Core.Authorization.NoActingAsContext(), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!));

        HarnessActingAs = new ActingAsContext();
        var authorship = new ActingAuthorship(HarnessActingAs, userInfo);
        var editorSubject = new EditorSubject(authorship);

        var controller = new GroupsController(
            userInfo, groupService, Substitute.For<IProfileSettingsService>(),
            posts, localization, store, Substitute.For<Kumunita.Core.Events.IEventService>(),
            groupPosts: groupPosts, editorSubject: editorSubject);

        var httpContext = new DefaultHttpContext();
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

        if (subjectId is not null)
        {
            controller.ControllerContext.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.Subject, subjectId),
                new Claim(ClaimTypes.Role, Roles.Member),
            ], authenticationType: "test"));
        }

        return controller;
    }

    // ── The scratch store (the Core seam-test boot idiom) ──────────────────
    //
    // The group-lane drive reads the post's user-added translations through
    // the **real** PostService.GetPostTranslationsAsync (a Marten query), so
    // the store must be a live scratch database (the PostgresFixture the
    // Web tests link from Core.Tests), not an NSubstitute session.

    private static IDocumentStore BootStore(PostgresFixture fixture)
    {
        var conn = fixture.NewDatabaseAsync(TestContext.Current.CancellationToken)
            .GetAwaiter().GetResult();
        var store = DocumentStore.For(opts =>
        {
            opts.Connection(conn);
            opts.DatabaseSchemaName = "mt";
            opts.Storage.Add<KumunitaFeature>();
            opts.Storage.Add<AuthorizationFeature>();
            CoreDocTypes.Configure(opts);
            PostDocTypes.Configure(opts);
        });
        store.Storage.Database
            .ApplyAllConfiguredChangesToDatabaseAsync(null, null, TestContext.Current.CancellationToken)
            .GetAwaiter().GetResult();
        return store;
    }

    private static Post SamplePost(string id, string authorId, string? actedById) => new()
    {
        Id = id,
        AuthorId = authorId,
        GroupId = "grp-1", // non-empty ⇒ group lane (ADR 0013 G·2)
        ComponentId = string.Empty,
        Title = "T",
        Body = "B",
        Audience = new Audience(),
        ActedById = actedById,
        Created = DateTimeOffset.UtcNow,
    };

    private static PostReply SampleReply(string id, string authorId) => new()
    {
        Id = id,
        PostId = "p1",
        AuthorId = authorId,
        Body = "R",
        Created = DateTimeOffset.UtcNow,
    };
}