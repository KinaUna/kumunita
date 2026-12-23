using System.Security.Claims;
using Kumunita.Core;
using Kumunita.Core.Announcements;
using Kumunita.Core.Authorization;
using Kumunita.Core.Identity;
using Kumunita.Core.Localization;
using Kumunita.Core.Projects;
using Kumunita.Core.Query;
using Kumunita.Core.UserInfo;
using Kumunita.Web.Controllers;
using Kumunita.Web.Localization;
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
/// G07g (IMPROVE-SOCIETY round 3) — the batch-2 Web render unit: while a
/// helper acts as a managed account (the ADR 0308 D9 marker), the event /
/// announcement / project / board / goal / to-do surfaces show the Edit/Delete
/// affordances for the **managed account's** content (GD1), and the helper's
/// own content hides them. Same posture as the batch-1 pins
/// (<see cref="EditorSubjectTests"/>): the flags are fed by the **one** shared
/// <see cref="EditorSubject"/> helper — never a per-controller copy — which
/// resolves the standing input through the established
/// <see cref="IActingAuthorship"/> seam (G07a): not acting ⇒ the actor; acting
/// in scope ⇒ the managed account.
/// <para>
/// <b>Why a data-shape pin (not a Razor render):</b> the codebase unit-tests
/// the controller → view-model data shape (the <c>TranslationDisplayTests</c>
/// precedent) — the views gate the Edit/Delete affordances on the VM's
/// <c>CanEdit</c> / <c>CanDelete</c> / <c>IsAuthor</c> flags verbatim, so
/// pinning the VM flags pins what renders. The service seams these lanes go
/// through (<see cref="IEventService"/>, <see cref="IAnnouncementService"/>,
/// <see cref="IProjectService"/>, <see cref="ITodoService"/>,
/// <see cref="IBoardService"/>) are interfaces — NSubstitute drives them.
/// </para>
/// </summary>
public sealed class EditorSubjectBatch2Tests(PostgresFixture fixture)
{
    // ── Events ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task EventDetail_ActingAsIngrid_HerEventShowsEdit_HelpersEventDoesNot()
    {
        var (controller, _) = BuildEventController("subj-helper", actingAs: "subj-ingrid", grant: true);

        // Ingrid's event: acting as Ingrid shows Edit/Delete (GD1).
        var actingHers = await controller.Detail("ev-ingrid");
        var vmHers = Assert.IsType<ViewResult>(actingHers).Model as EventDetailViewModel;
        Assert.NotNull(vmHers);
        Assert.True(vmHers.CanEdit, "acting as Ingrid, her event shows Edit");
        Assert.True(vmHers.CanDelete, "acting as Ingrid, her event shows Delete");

        // The helper's own event: while acting as Ingrid it hides Edit/Delete.
        var actingOwn = await controller.Detail("ev-helper");
        var vmOwn = Assert.IsType<ViewResult>(actingOwn).Model as EventDetailViewModel;
        Assert.NotNull(vmOwn);
        Assert.False(vmOwn.CanEdit, "while acting as Ingrid, the helper's own event hides Edit");
        Assert.False(vmOwn.CanDelete, "while acting as Ingrid, the helper's own event hides Delete");
    }

    [Fact]
    public async Task EventDetail_NotActing_EditorIsTheActor()
    {
        var (controller, userInfo) = BuildEventController("subj-helper", actingAs: null);

        var result = await controller.Detail("ev-helper");
        var vm = Assert.IsType<ViewResult>(result).Model as EventDetailViewModel;
        Assert.NotNull(vm);
        Assert.True(vm.CanEdit, "not acting, the helper's own event shows Edit");

        // Not acting: no delegation happened — no grant re-read, no audit row (GD2).
        await userInfo.DidNotReceive().CanActForAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
        await userInfo.DidNotReceive().AppendEditAuditAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    // ── Announcements (+ the comment lane) ─────────────────────────────────

    [Fact]
    public async Task AnnouncementDetail_ActingAsIngrid_HerAnnouncementShowsEdit_HelpersOwnDoesNot()
    {
        var (controller, _) = BuildAnnouncementController("subj-helper", actingAs: "subj-ingrid", grant: true);

        // Ingrid's announcement (flat community scope: author ∪ GlobalAdmin).
        var actingHers = await controller.Detail("a-ingrid");
        var vmHers = Assert.IsType<ViewResult>(actingHers).Model as AnnouncementDetailViewModel;
        Assert.NotNull(vmHers);
        Assert.True(vmHers.CanEdit, "acting as Ingrid, her announcement shows Edit");
        Assert.True(vmHers.IsAuthor, "acting as Ingrid, her announcement shows the author-only surface");

        // The helper's own announcement: while acting as Ingrid it hides Edit.
        var actingOwn = await controller.Detail("a-helper");
        var vmOwn = Assert.IsType<ViewResult>(actingOwn).Model as AnnouncementDetailViewModel;
        Assert.NotNull(vmOwn);
        Assert.False(vmOwn.CanEdit, "while acting as Ingrid, the helper's own announcement hides Edit");
    }

    [Fact]
    public async Task AnnouncementDetail_ActingAsIngrid_CommentRowsFlagIngrid_NotTheHelper()
    {
        // The comment lane's own pin (GD1: the `comment` action covers
        // comments) — the row's IsAuthor compares against the resolved editor.
        var (controller, _) = BuildAnnouncementController(
            "subj-helper", actingAs: "subj-ingrid", grant: true,
            comments:
            [
                new AnnouncementComment { Id = "c-ingrid", AuthorId = "subj-ingrid", Body = "B" },
                new AnnouncementComment { Id = "c-helper", AuthorId = "subj-helper", Body = "B" },
            ]);

        var result = await controller.Detail("a-ingrid");
        var vm = Assert.IsType<ViewResult>(result).Model as AnnouncementDetailViewModel;
        Assert.NotNull(vm);
        Assert.NotNull(vm.Comments);
        var ingridRow = Assert.Single(vm.Comments, c => c.AuthorId == "subj-ingrid");
        var helperRow = Assert.Single(vm.Comments, c => c.AuthorId == "subj-helper");
        Assert.True(ingridRow.IsAuthor, "acting as Ingrid, Ingrid's comment row shows Delete");
        Assert.False(helperRow.IsAuthor, "acting as Ingrid, the helper's own comment row hides Delete");
    }

    [Fact]
    public async Task AnnouncementDetail_NotActing_EditorIsTheActor()
    {
        var (controller, userInfo) = BuildAnnouncementController("subj-helper", actingAs: null);

        var result = await controller.Detail("a-helper");
        var vm = Assert.IsType<ViewResult>(result).Model as AnnouncementDetailViewModel;
        Assert.NotNull(vm);
        Assert.True(vm.CanEdit, "not acting, the helper's own announcement shows Edit");

        await userInfo.DidNotReceive().CanActForAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    // ── Projects family (project, board, goal) ─────────────────────────────

    [Fact]
    public async Task ProjectDetail_ActingAsIngrid_HerProjectShowsEdit_HelpersOwnDoesNot()
    {
        var (controller, _) = BuildProjectsController("subj-helper", actingAs: "subj-ingrid", grant: true);

        var actingHers = await controller.ProjectDetail("pr-ingrid");
        var vmHers = Assert.IsType<ViewResult>(actingHers).Model as ProjectDetailViewModel;
        Assert.NotNull(vmHers);
        Assert.True(vmHers.CanEdit, "acting as Ingrid, her project shows Edit");

        var actingOwn = await controller.ProjectDetail("pr-helper");
        var vmOwn = Assert.IsType<ViewResult>(actingOwn).Model as ProjectDetailViewModel;
        Assert.NotNull(vmOwn);
        Assert.False(vmOwn.CanEdit, "while acting as Ingrid, the helper's own project hides Edit");
    }

    [Fact]
    public async Task ProjectDetail_NotActing_EditorIsTheActor()
    {
        var (controller, userInfo) = BuildProjectsController("subj-helper", actingAs: null);

        var result = await controller.ProjectDetail("pr-helper");
        var vm = Assert.IsType<ViewResult>(result).Model as ProjectDetailViewModel;
        Assert.NotNull(vm);
        Assert.True(vm.CanEdit, "not acting, the helper's own project shows Edit");

        await userInfo.DidNotReceive().CanActForAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task BoardDetail_ActingAsIngrid_HerBoardShowsEdit_HelpersOwnDoesNot()
    {
        var (controller, _) = BuildBoardController("subj-helper", actingAs: "subj-ingrid", grant: true);

        var actingHers = await controller.BoardDetail("kb-ingrid");
        var vmHers = Assert.IsType<ViewResult>(actingHers).Model as BoardDetailViewModel;
        Assert.NotNull(vmHers);
        Assert.True(vmHers.CanEdit, "acting as Ingrid, her board shows Edit");

        var actingOwn = await controller.BoardDetail("kb-helper");
        var vmOwn = Assert.IsType<ViewResult>(actingOwn).Model as BoardDetailViewModel;
        Assert.NotNull(vmOwn);
        Assert.False(vmOwn.CanEdit, "while acting as Ingrid, the helper's own board hides Edit");
    }

    [Fact]
    public async Task GoalDetail_ActingAsIngrid_HerGoalShowsEdit_HelpersOwnDoesNot()
    {
        var (controller, _) = BuildGoalController("subj-helper", actingAs: "subj-ingrid", grant: true);

        var actingHers = await controller.GoalDetail("gl-ingrid");
        var vmHers = Assert.IsType<ViewResult>(actingHers).Model as GoalDetailViewModel;
        Assert.NotNull(vmHers);
        Assert.True(vmHers.CanEdit, "acting as Ingrid, her goal shows Edit");

        var actingOwn = await controller.GoalDetail("gl-helper");
        var vmOwn = Assert.IsType<ViewResult>(actingOwn).Model as GoalDetailViewModel;
        Assert.NotNull(vmOwn);
        Assert.False(vmOwn.CanEdit, "while acting as Ingrid, the helper's own goal hides Edit");
    }

    [Fact]
    public async Task ProjectsFamily_OutOfScopeGrant_Throws()
    {
        // The marker names a managed account the helper holds NO grant for:
        // the standing resolution must refuse (the refusal audit row is
        // CanActForAsync's — the controller never guesses past it; the action
        // posture maps to the same 403 shape as the write lanes).
        var (controller, _) = BuildProjectsController("subj-helper", actingAs: "subj-ingrid", grant: false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => controller.ProjectDetail("pr-ingrid"));
    }

    // ── To-do comments (the `comment` action lane) ─────────────────────────

    [Fact]
    public async Task TodoDetail_ActingAsIngrid_CommentRowsFlagIngrid_NotTheHelper()
    {
        var (controller, _) = BuildTodoController("subj-helper", actingAs: "subj-ingrid", grant: true);

        var result = await controller.TodoDetail("td-1");
        var vm = Assert.IsType<ViewResult>(result).Model as TodoDetailViewModel;
        Assert.NotNull(vm);
        Assert.NotNull(vm.Comments);
        var ingridRow = Assert.Single(vm.Comments, c => c.AuthorId == "subj-ingrid");
        var helperRow = Assert.Single(vm.Comments, c => c.AuthorId == "subj-helper");
        Assert.True(ingridRow.IsAuthor, "acting as Ingrid, Ingrid's comment row shows Delete");
        Assert.False(helperRow.IsAuthor, "acting as Ingrid, the helper's own comment row hides Delete");
    }

    [Fact]
    public async Task TodoDetail_NotActing_CommentRowsFlagTheActor()
    {
        var (controller, _) = BuildTodoController("subj-helper", actingAs: null);

        var result = await controller.TodoDetail("td-1");
        var vm = Assert.IsType<ViewResult>(result).Model as TodoDetailViewModel;
        Assert.NotNull(vm);
        Assert.NotNull(vm.Comments);
        var helperRow = Assert.Single(vm.Comments, c => c.AuthorId == "subj-helper");
        Assert.True(helperRow.IsAuthor, "not acting, the helper's own comment row shows Delete");
    }

    // ── Harness ──────────────────────────────────────────────────────────────

    private static ClaimsPrincipal Principal(string subjectId, params string[] roles)
    {
        var claims = new List<Claim> { new(ClaimTypes.Subject, subjectId) };
        claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, authenticationType: "test"));
    }

    /// <summary>The live-grant stub pair: <c>CanActForAsync</c> answers the
    /// grant flag (invariant C-4 re-read); the Allow audit row
    /// (<c>AppendEditAuditAsync</c>) completes as a no-op.</summary>
    private static IUserInfoService UserInfoStub(bool grant)
    {
        var userInfo = Substitute.For<IUserInfoService>();
        userInfo.CanActForAsync("subj-helper", "subj-ingrid", Arg.Any<string>())
            .Returns(grant);
        userInfo.AppendEditAuditAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(Task.CompletedTask);
        userInfo.GetProfileAsync(Arg.Any<string>()).Returns((Profile?)null);
        userInfo.GetGroupIdsAsync(Arg.Any<string>()).Returns(new HashSet<string>(StringComparer.Ordinal));
        userInfo.GetCommunityIdsAsync(Arg.Any<string>()).Returns((IReadOnlyCollection<string>)[]);
        return userInfo;
    }

    private static ILocalizationService LocalizationStub()
    {
        var localization = Substitute.For<ILocalizationService>();
        localization.ListLanguagesAsync().Returns(new List<LanguageCatalog>());
        localization.GetDefaultLanguageCodeAsync().Returns("en");
        return localization;
    }

    /// <summary>Wires the acting-as marker + the one shared EditorSubject the
    /// way Program.cs does (scoped context → authorship seam → helper).</summary>
    private static EditorSubject EditorFor(IUserInfoService userInfo, string? actingAs)
    {
        var ctx = new ActingAsContext();
        if (actingAs is not null)
            ctx.SetActingAs(actingAs);
        var authorship = new ActingAuthorship(ctx, userInfo);
        return new EditorSubject(authorship, ctx);
    }

    private (EventController Controller, IUserInfoService UserInfo) BuildEventController(
        string subjectId, string? actingAs, bool grant = true)
    {
        var userInfo = UserInfoStub(grant);
        var events = Substitute.For<Kumunita.Core.Events.IEventService>();
        events.GetAsync("ev-ingrid", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(SampleEvent("ev-ingrid", authorId: "subj-ingrid"));
        events.GetAsync("ev-helper", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(SampleEvent("ev-helper", authorId: "subj-helper"));

        var controller = new EventController(
            events,
            userInfo,
            Substitute.For<IProfileSettingsService>(),
            Substitute.For<IGroupService>(),
            LocalizationStub(),
            // EffectiveTimezoneResolver is sealed — NSubstitute cannot proxy it;
            // the resolver is constructed over the same stub seams (the
            // EventControllerTests idiom).
            new EffectiveTimezoneResolver(userInfo, LocalizationStub(), new HttpContextAccessor()),
            editorSubject: EditorFor(userInfo, actingAs));
        WithPrincipal(controller, subjectId);
        return (controller, userInfo);
    }

    private static (AnnouncementController Controller, IUserInfoService UserInfo) BuildAnnouncementController(
        string subjectId, string? actingAs, bool grant = true,
        IReadOnlyList<AnnouncementComment>? comments = null)
    {
        var userInfo = UserInfoStub(grant);
        var announcements = Substitute.For<IAnnouncementService>();
        announcements.GetAsync("a-ingrid", Arg.Any<string?>(), Arg.Any<IReadOnlySet<string>>())
            .Returns((Announcement?)SampleAnnouncement("a-ingrid", authorId: "subj-ingrid"));
        announcements.GetAsync("a-helper", Arg.Any<string?>(), Arg.Any<IReadOnlySet<string>>())
            .Returns((Announcement?)SampleAnnouncement("a-helper", authorId: "subj-helper"));
        announcements.GetAnnouncementCommentsAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<IReadOnlySet<string>>())
            .Returns(comments ?? (IReadOnlyList<AnnouncementComment>)[]);
        announcements.GetAnnouncementTranslationsAsync(Arg.Any<string>())
            .Returns((IReadOnlyList<AnnouncementTranslation>?)null);
        announcements.AreAnnouncementCommentsEnabledAsync().Returns(true);

        var controller = new AnnouncementController(
            announcements,
            userInfo,
            Substitute.For<IProfileSettingsService>(),
            LocalizationStub(),
            store: null!,
            editorSubject: EditorFor(userInfo, actingAs));
        WithPrincipal(controller, subjectId);
        return (controller, userInfo);
    }

    private (ProjectsController Controller, IUserInfoService UserInfo) BuildProjectsController(
        string subjectId, string? actingAs, bool grant = true)
    {
        var userInfo = UserInfoStub(grant);
        var projects = Substitute.For<IProjectService>();
        projects.GetProjectAsync("pr-ingrid", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(SampleProject("pr-ingrid", authorId: "subj-ingrid"));
        projects.GetProjectAsync("pr-helper", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(SampleProject("pr-helper", authorId: "subj-helper"));
        projects.ListProjectsAsync(Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<int>(),
                Arg.Any<CancellationToken>())
            .Returns(new ProjectPage([], false));
        // The project detail's associated to-dos + boards feed filters (a feed
        // filter, never a gate): empty pages — NSubstitute's default null would
        // NRE the `.Items` dereference. The list seams live on the sibling
        // ITodoService / IBoardService (C08 split), not on IProjectService.
        var todosSeam = Substitute.For<ITodoService>();
        todosSeam.ListTodosAsync(Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<int>(),
                Arg.Any<bool>(), Arg.Any<string?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new TodoPage([], false));
        var boardsSeam = Substitute.For<IBoardService>();
        boardsSeam.ListBoardsAsync(Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<int>(),
                Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(new BoardPage([], false));

        var controller = new ProjectsController(
            projects,
            userInfo,
            Substitute.For<IGroupService>(),
            Substitute.For<IProfileSettingsService>(),
            LocalizationStub(),
            store: null!,
            boardsSeam,
            todosSeam,
            editorSubject: EditorFor(userInfo, actingAs));
        WithPrincipal(controller, subjectId);
        return (controller, userInfo);
    }

    private (BoardsController Controller, IUserInfoService UserInfo) BuildBoardController(
        string subjectId, string? actingAs, bool grant = true)
    {
        var userInfo = UserInfoStub(grant);
        var boards = Substitute.For<IBoardService>();
        boards.GetBoardAsync("kb-ingrid", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new BoardDetailResult { Board = SampleBoard("kb-ingrid", authorId: "subj-ingrid") });
        boards.GetBoardAsync("kb-helper", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new BoardDetailResult { Board = SampleBoard("kb-helper", authorId: "subj-helper") });
        boards.GetBoardTranslationsAsync(Arg.Any<string>())
            .Returns((IReadOnlyList<Kumunita.Core.Projects.BoardTranslation>)[]);
        // The board detail's card-placement read runs a real Marten query over
        // the store (the TodoDetailBoardVisibilityTests BootStore idiom) — a
        // live scratch database, not an NSubstitute session.
        var store = BootStore();
        var projects = Substitute.For<IProjectService>();
        projects.ListProjectsAsync(Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<int>(),
                Arg.Any<CancellationToken>())
            .Returns(new ProjectPage([], false));

        var controller = new BoardsController(
            projects,
            userInfo,
            Substitute.For<IGroupService>(),
            Substitute.For<IProfileSettingsService>(),
            LocalizationStub(),
            store,
            boards,
            Substitute.For<ITodoService>(),
            editorSubject: EditorFor(userInfo, actingAs));
        WithPrincipal(controller, subjectId);
        return (controller, userInfo);
    }

    private (GoalsController Controller, IUserInfoService UserInfo) BuildGoalController(
        string subjectId, string? actingAs, bool grant = true)
    {
        var userInfo = UserInfoStub(grant);
        var projects = Substitute.For<IProjectService>();
        projects.GetGoalAsync("gl-ingrid", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(SampleGoal("gl-ingrid", authorId: "subj-ingrid"));
        projects.GetGoalAsync("gl-helper", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(SampleGoal("gl-helper", authorId: "subj-helper"));
        projects.ListProjectsForGoalAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Kumunita.Core.Projects.Project>)[]);
        projects.ListProjectsAsync(Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<int>(),
                Arg.Any<CancellationToken>())
            .Returns(new ProjectPage([], false));

        var controller = new GoalsController(
            projects,
            userInfo,
            Substitute.For<IGroupService>(),
            Substitute.For<IProfileSettingsService>(),
            LocalizationStub(),
            Substitute.For<IBoardService>(),
            Substitute.For<ITodoService>(),
            editorSubject: EditorFor(userInfo, actingAs));
        WithPrincipal(controller, subjectId);
        return (controller, userInfo);
    }

    private (TodosController Controller, IUserInfoService UserInfo) BuildTodoController(
        string subjectId, string? actingAs, bool grant = true)
    {
        var userInfo = UserInfoStub(grant);
        var todos = Substitute.For<ITodoService>();
        todos.GetTodoAsync("td-1", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new TodoDetailResult
            {
                Todo = SampleTodo("td-1", authorId: "subj-helper"),
                Comments =
                [
                    new TodoComment { Id = "c-ingrid", AuthorId = "subj-ingrid", Body = "B" },
                    new TodoComment { Id = "c-helper", AuthorId = "subj-helper", Body = "B" },
                ],
            });
        todos.GetTodoTranslationsAsync(Arg.Any<string>())
            .Returns((IReadOnlyList<Kumunita.Core.Projects.TodoTranslation>)[]);
        // The to-do detail's board placements + lanes are a real Marten query
        // over the store (the TodoDetailBoardVisibilityTests idiom) — a live
        // scratch database, not null.
        var store = BootStore();
        var projects = Substitute.For<IProjectService>();
        projects.ListProjectsAsync(Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<int>(),
                Arg.Any<CancellationToken>())
            .Returns(new ProjectPage([], false));

        var controller = new TodosController(
            projects,
            userInfo,
            Substitute.For<IGroupService>(),
            Substitute.For<IProfileSettingsService>(),
            LocalizationStub(),
            store,
            Substitute.For<IBoardService>(),
            todos,
            editorSubject: EditorFor(userInfo, actingAs));
        WithPrincipal(controller, subjectId);
        return (controller, userInfo);
    }

    private static void WithPrincipal(Controller controller, string subjectId)
    {
        controller.ControllerContext = new Microsoft.AspNetCore.Mvc.ControllerContext
        {
            HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext { User = Principal(subjectId, Roles.Member) },
        };
    }

    // ── The scratch store (the Core seam-test boot idiom) ──────────────────
    //
    // The boards / todos detail lanes read the card placements + lanes through
    // a real Marten query over the store (the TodoDetailBoardVisibilityTests
    // BootStore idiom), so the store must be a live scratch database (the
    // PostgresFixture the Web tests link from Core.Tests), not an NSubstitute
    // session.
    private IDocumentStore BootStore()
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
            EventDocTypes.Configure(opts);
            ProjectDocTypes.Configure(opts);
        });
        store.Storage.Database
            .ApplyAllConfiguredChangesToDatabaseAsync(null, null, TestContext.Current.CancellationToken)
            .GetAwaiter().GetResult();
        return store;
    }

    // ── Sample documents ─────────────────────────────────────────────────────

    private static Kumunita.Core.Events.Event SampleEvent(string id, string authorId) => new()
    {
        Id = id,
        Title = "T",
        Body = "B",
        AuthorId = authorId,
        IsDraft = false,
        Audience = new Audience(),
        Created = DateTimeOffset.UtcNow,
    };

    private static Announcement SampleAnnouncement(string id, string authorId) => new()
    {
        Id = id,
        Title = "T",
        Body = "B",
        AuthorId = authorId,
        Scope = AnnouncementScope.Community,
        CommunityId = null, // flat (all residents): author ∪ GlobalAdmin
        Created = DateTimeOffset.UtcNow,
    };

    private static Project SampleProject(string id, string authorId) => new()
    {
        Id = id,
        Title = "T",
        AuthorId = authorId,
        Audience = new Audience(),
        Created = DateTimeOffset.UtcNow,
    };

    private static ProjectGoal SampleGoal(string id, string authorId) => new()
    {
        Id = id,
        Title = "T",
        AuthorId = authorId,
        Audience = new Audience(),
        Created = DateTimeOffset.UtcNow,
    };

    private static KanbanBoard SampleBoard(string id, string authorId) => new()
    {
        Id = id,
        Title = "T",
        AuthorId = authorId,
        Audience = new Audience(),
        Created = DateTimeOffset.UtcNow,
    };

    private static TodoItem SampleTodo(string id, string authorId) => new()
    {
        Id = id,
        Title = "T",
        AuthorId = authorId,
        Audience = new Audience(),
        Created = DateTimeOffset.UtcNow,
    };
}