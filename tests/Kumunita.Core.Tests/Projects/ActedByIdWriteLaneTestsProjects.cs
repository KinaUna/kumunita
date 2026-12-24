using Kumunita.Core;
using Kumunita.Core.Authorization;
using Kumunita.Core.Identity;
using Kumunita.Core.Projects;
using Kumunita.Core.UserInfo;
using Marten;
using Xunit;
using AccessAudit = Kumunita.Core.Authorization.AccessAudit;
using AccessOutcome = Kumunita.Core.Authorization.AccessOutcome;
using AccessVia = Kumunita.Core.Authorization.AccessVia;
using IActingAuthorship = Kumunita.Core.Authorization.IActingAuthorship;

namespace Kumunita.Core.Tests.Projects;

/// <summary>
/// The <c>ActedById</c> (additive, ADR 0004 §B.1) **Projects-family** write
/// lanes — the managed-account helper seam's write side (plan FD2, ADR 0308
/// D4 as written). While a helper acts for a managed account, the projects /
/// boards / to-dos / to-do-comments create lanes record the **FD2 pair**:
/// <c>AuthorId</c> = the **managed account** (the author IS the managed person)
/// and <c>ActedById</c> = the **helper** (recorded as having acted); the lanes
/// resolve the pair through the shared <see cref="IActingAuthorship"/> seam,
/// which re-checks the live grant's scope per call (invariant C-4) — an action
/// the grant does not carry refuses at the write seam with one
/// <c>delegation.resolve</c> audit row (Outcome Deny, Via Delegation). The
/// acting-as state is read from the request-scoped <see cref="IActingAsContext"/>
/// seam, never an identity claim (the thin-token invariant, ADR 0308 D9 +
/// ADR 0001 §B).
/// <para>
/// Same harness shape as <c>ActedByIdWriteLaneTests</c> /
/// <c>ActedByIdWriteLaneTestsBatch2</c>: a fresh scratch Postgres DB per test
/// (<see cref="PostgresFixture"/>), the Marten store bootstrapped with the
/// features + doc registrations, applied via
/// <c>ApplyAllConfiguredChangesToDatabaseAsync</c>.
/// </para>
/// </summary>
public class ActedByIdWriteLaneTestsProjects(PostgresFixture fixture)
{
    // The acting pair, pinned here once: the signed-in principal (the helper /
    // the actorId the write lane receives) and the managed account the helper
    // acts for (the acting-as marker / IActingAsContext).
    private const string Helper = "u-helper-acted-projects";
    private const string Managed = "u-acting-managed-projects";

    private static readonly IReadOnlySet<string> NoRoles = new HashSet<string>(StringComparer.Ordinal);

    // The acting write seam, composed over the live services exactly like the
    // DI registration wires it: the marker + the shared acting-as authorship
    // seam (which re-checks the live grant per call, invariant C-4). Without
    // the seam the lanes fall back to the legacy no-seam posture, so the acting
    // tests must supply it.
    private static IActingAuthorship NewSeam(IDocumentStore store, string? actingAsOwnerId)
        => new Kumunita.Core.Authorization.ActingAuthorship(
            new MutableActingAsContext(actingAsOwnerId), new UserInfoService(store));

    // ── 1 — acting to-do comment stores the FD2 pair ───────────────────────

    [Fact(DisplayName = "CreateTodoCommentAsync: acting comment stores AuthorId=managed and ActedById=helper (FD2)")]
    public async Task CreateTodoCommentAsync_WhileActing_StoresBothIds()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // The acting write seam needs a live grant carrying `comment` —
        // otherwise the write lane refuses (the seam re-checks the grant per
        // call).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var svc = new TodoCommentService(store, new AuthorizationService(store, userInfo), userInfo, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));
        await Plant(store, new TodoItem { Id = "acted-projects-todo", AuthorId = Helper, Title = "todo", Created = DateTimeOffset.UtcNow, Audience = null });

        var comment = await svc.CreateTodoCommentAsync(
            "acted-projects-todo", Helper, NoRoles, "a comment", null, null, TestContext.Current.CancellationToken);

        // The FD2 pair (ADR 0308 D4 as written): AuthorId = the managed account
        // (the author IS the managed person) and ActedById = the helper (recorded
        // as having acted).
        Assert.Equal(Managed, comment.AuthorId);
        Assert.Equal(Helper, comment.ActedById);

        var loaded = await LoadAsync<TodoComment>(store, comment.Id);
        Assert.Equal(Managed, loaded.AuthorId);
        Assert.Equal(Helper, loaded.ActedById);
    }

    [Fact(DisplayName = "CreateTodoCommentAsync: a narrowed grant without `comment` refuses + writes the delegation.resolve deny row")]
    public async Task CreateTodoCommentAsync_UntickedCommentAction_RefusesWithAuditRow()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // A narrowed grant: the helper may read but not comment — the unticked
        // action must refuse at the write seam (invariant C-4: the live grant
        // is re-resolved per call, never trusted from an earlier gate).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed,
            scope: [HelperScope.HelperActionId.Read]);
        var svc = new TodoCommentService(store, new AuthorizationService(store, userInfo), userInfo, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));
        await Plant(store, new TodoItem { Id = "acted-projects-todo", AuthorId = Helper, Title = "todo", Created = DateTimeOffset.UtcNow, Audience = null });

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => svc.CreateTodoCommentAsync(
                "acted-projects-todo", Helper, NoRoles, "a comment", null, null, TestContext.Current.CancellationToken));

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

    [Fact(DisplayName = "CreateTodoCommentAsync: no acting-as marker keeps ActedById null (the helper is themself)")]
    public async Task CreateTodoCommentAsync_WithoutSwitch_StoresNullActedById()
    {
        var store = await BootStoreAsync();
        var (userInfo, authz) = Services(store, actingAsOwnerId: null);
        var svc = new TodoCommentService(store, authz, userInfo, actingAs: new MutableActingAsContext(null), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!));
        await Plant(store, new TodoItem { Id = "acted-projects-todo", AuthorId = Helper, Title = "todo", Created = DateTimeOffset.UtcNow, Audience = null });

        var comment = await svc.CreateTodoCommentAsync(
            "acted-projects-todo", Helper, NoRoles, "a comment", null, null, TestContext.Current.CancellationToken);

        Assert.Equal(Helper, comment.AuthorId);
        Assert.Null(comment.ActedById);

        var loaded = await LoadAsync<TodoComment>(store, comment.Id);
        Assert.Null(loaded.ActedById);
    }

    // ── 2 — acting to-do create stores the FD2 pair ────────────────────────

    [Fact(DisplayName = "CreateTodoAsync: acting to-do create stores AuthorId=managed and ActedById=helper (FD2)")]
    public async Task CreateTodoAsync_WhileActing_StoresBothIds()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // The acting write seam needs a live grant carrying `post` (the to-do
        // create lane is a post-shaped authoring action) — otherwise the write
        // lane refuses (the seam re-checks the grant per call).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var svc = new TodoService(store, new AuthorizationService(store, userInfo), userInfo, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));

        var todo = await svc.CreateTodoAsync(Helper, NoRoles, new CreateTodoRequest
        {
            Title = "Acting to-do",
            Body = "acted body",
            Audience = null,
        }, TestContext.Current.CancellationToken);

        // The FD2 pair (ADR 0308 D4 as written): AuthorId = the managed account
        // and ActedById = the helper (recorded as having acted).
        Assert.Equal(Managed, todo.AuthorId);
        Assert.Equal(Helper, todo.ActedById);

        var loaded = await LoadAsync<TodoItem>(store, todo.Id);
        Assert.Equal(Managed, loaded.AuthorId);
        Assert.Equal(Helper, loaded.ActedById);
    }

    [Fact(DisplayName = "CreateTodoAsync: a narrowed grant without `post` refuses + writes the delegation.resolve deny row")]
    public async Task CreateTodoAsync_UntickedPostAction_RefusesWithAuditRow()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // A narrowed grant: the helper may read but not post — the unticked
        // action must refuse at the write seam (invariant C-4: the live grant
        // is re-resolved per call, never trusted from an earlier gate).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed,
            scope: [HelperScope.HelperActionId.Read]);
        var svc = new TodoService(store, new AuthorizationService(store, userInfo), userInfo, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            svc.CreateTodoAsync(Helper, NoRoles, new CreateTodoRequest
            {
                Title = "Acting to-do",
                Body = "acted body",
                Audience = null,
            }, TestContext.Current.CancellationToken));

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

    [Fact(DisplayName = "CreateTodoAsync: no acting-as marker keeps ActedById null (the helper is themself)")]
    public async Task CreateTodoAsync_WithoutSwitch_StoresNullActedById()
    {
        var store = await BootStoreAsync();
        var (userInfo, authz) = Services(store, actingAsOwnerId: null);
        var svc = new TodoService(store, authz, userInfo, actingAs: new MutableActingAsContext(null), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!));

        var todo = await svc.CreateTodoAsync(Helper, NoRoles, new CreateTodoRequest
        {
            Title = "Acting to-do",
            Body = "acted body",
            Audience = null,
        }, TestContext.Current.CancellationToken);

        Assert.Equal(Helper, todo.AuthorId);
        Assert.Null(todo.ActedById);

        var loaded = await LoadAsync<TodoItem>(store, todo.Id);
        Assert.Null(loaded.ActedById);
    }

    // ── 3 — acting board create stores the FD2 pair ────────────────────────

    [Fact(DisplayName = "CreateBoardAsync: acting board create stores AuthorId=managed and ActedById=helper (FD2)")]
    public async Task CreateBoardAsync_WhileActing_StoresBothIds()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // The acting write seam needs a live grant carrying `post` (the board
        // create lane is a post-shaped authoring action) — otherwise the write
        // lane refuses (the seam re-checks the grant per call).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var svc = new BoardService(store, new AuthorizationService(store, userInfo), userInfo, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));

        var board = await svc.CreateBoardAsync(Helper, NoRoles, new CreateBoardRequest
        {
            Title = "Acting board",
            Description = "acted body",
            Lanes = [],
            Audience = null,
        }, TestContext.Current.CancellationToken);

        // The FD2 pair (ADR 0308 D4 as written): AuthorId = the managed account
        // and ActedById = the helper (recorded as having acted).
        Assert.Equal(Managed, board.AuthorId);
        Assert.Equal(Helper, board.ActedById);

        var loaded = await LoadAsync<KanbanBoard>(store, board.Id);
        Assert.Equal(Managed, loaded.AuthorId);
        Assert.Equal(Helper, loaded.ActedById);
    }

    [Fact(DisplayName = "CreateBoardAsync: a narrowed grant without `post` refuses + writes the delegation.resolve deny row")]
    public async Task CreateBoardAsync_UntickedPostAction_RefusesWithAuditRow()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // A narrowed grant: the helper may read but not post — the unticked
        // action must refuse at the write seam (invariant C-4: the live grant
        // is re-resolved per call, never trusted from an earlier gate).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed,
            scope: [HelperScope.HelperActionId.Read]);
        var svc = new BoardService(store, new AuthorizationService(store, userInfo), userInfo, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            svc.CreateBoardAsync(Helper, NoRoles, new CreateBoardRequest
            {
                Title = "Acting board",
                Description = "acted body",
                Lanes = [],
                Audience = null,
            }, TestContext.Current.CancellationToken));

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

    [Fact(DisplayName = "CreateBoardAsync: no acting-as marker keeps ActedById null (the helper is themself)")]
    public async Task CreateBoardAsync_WithoutSwitch_StoresNullActedById()
    {
        var store = await BootStoreAsync();
        var (userInfo, authz) = Services(store, actingAsOwnerId: null);
        var svc = new BoardService(store, authz, userInfo, actingAs: new MutableActingAsContext(null), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!));

        var board = await svc.CreateBoardAsync(Helper, NoRoles, new CreateBoardRequest
        {
            Title = "Acting board",
            Description = "acted body",
            Lanes = [],
            Audience = null,
        }, TestContext.Current.CancellationToken);

        Assert.Equal(Helper, board.AuthorId);
        Assert.Null(board.ActedById);

        var loaded = await LoadAsync<KanbanBoard>(store, board.Id);
        Assert.Null(loaded.ActedById);
    }

    // ── 4 — acting project create stores the FD2 pair ──────────────────────

    [Fact(DisplayName = "CreateProjectAsync: acting project create stores AuthorId=managed and ActedById=helper (FD2)")]
    public async Task CreateProjectAsync_WhileActing_StoresBothIds()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // The acting write seam needs a live grant carrying `post` (the project
        // create lane is a post-shaped authoring action) — otherwise the write
        // lane refuses (the seam re-checks the grant per call).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var svc = new ProjectService(store, new AuthorizationService(store, userInfo), userInfo, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));

        var project = await svc.CreateProjectAsync(Helper, NoRoles, new CreateProjectRequest
        {
            Title = "Acting project",
            Description = "acted body",
            Audience = null,
        }, TestContext.Current.CancellationToken);

        // The FD2 pair (ADR 0308 D4 as written): AuthorId = the managed account
        // and ActedById = the helper (recorded as having acted).
        Assert.Equal(Managed, project.AuthorId);
        Assert.Equal(Helper, project.ActedById);

        var loaded = await LoadAsync<Project>(store, project.Id);
        Assert.Equal(Managed, loaded.AuthorId);
        Assert.Equal(Helper, loaded.ActedById);
    }

    [Fact(DisplayName = "CreateProjectAsync: a narrowed grant without `post` refuses + writes the delegation.resolve deny row")]
    public async Task CreateProjectAsync_UntickedPostAction_RefusesWithAuditRow()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // A narrowed grant: the helper may read but not post — the unticked
        // action must refuse at the write seam (invariant C-4: the live grant
        // is re-resolved per call, never trusted from an earlier gate).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed,
            scope: [HelperScope.HelperActionId.Read]);
        var svc = new ProjectService(store, new AuthorizationService(store, userInfo), userInfo, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            svc.CreateProjectAsync(Helper, NoRoles, new CreateProjectRequest
            {
                Title = "Acting project",
                Description = "acted body",
                Audience = null,
            }, TestContext.Current.CancellationToken));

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

    [Fact(DisplayName = "CreateProjectAsync: no acting-as marker keeps ActedById null (the helper is themself)")]
    public async Task CreateProjectAsync_WithoutSwitch_StoresNullActedById()
    {
        var store = await BootStoreAsync();
        var (userInfo, authz) = Services(store, actingAsOwnerId: null);
        var svc = new ProjectService(store, authz, userInfo, actingAs: new MutableActingAsContext(null), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!));

        var project = await svc.CreateProjectAsync(Helper, NoRoles, new CreateProjectRequest
        {
            Title = "Acting project",
            Description = "acted body",
            Audience = null,
        }, TestContext.Current.CancellationToken);

        Assert.Equal(Helper, project.AuthorId);
        Assert.Null(project.ActedById);

        var loaded = await LoadAsync<Project>(store, project.Id);
        Assert.Null(loaded.ActedById);
    }

    // ── 5 — acting goal create stores the FD2 pair ─────────────────────────

    [Fact(DisplayName = "CreateGoalAsync: acting goal create stores AuthorId=managed and ActedById=helper (FD2)")]
    public async Task CreateGoalAsync_WhileActing_StoresBothIds()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // The acting write seam needs a live grant carrying `post` (the goal
        // create lane is a post-shaped authoring action) — otherwise the write
        // lane refuses (the seam re-checks the grant per call).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var svc = new ProjectService(store, new AuthorizationService(store, userInfo), userInfo, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));

        var goal = await svc.CreateGoalAsync(Helper, NoRoles, new CreateGoalRequest
        {
            Title = "Acting goal",
            Description = "acted body",
            Audience = null,
        }, TestContext.Current.CancellationToken);

        // The FD2 pair (ADR 0308 D4 as written): AuthorId = the managed account
        // and ActedById = the helper (recorded as having acted).
        Assert.Equal(Managed, goal.AuthorId);
        Assert.Equal(Helper, goal.ActedById);

        var loaded = await LoadAsync<ProjectGoal>(store, goal.Id);
        Assert.Equal(Managed, loaded.AuthorId);
        Assert.Equal(Helper, loaded.ActedById);
    }

    [Fact(DisplayName = "CreateGoalAsync: a narrowed grant without `post` refuses + writes the delegation.resolve deny row")]
    public async Task CreateGoalAsync_UntickedPostAction_RefusesWithAuditRow()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // A narrowed grant: the helper may read but not post — the unticked
        // action must refuse at the write seam (invariant C-4: the live grant
        // is re-resolved per call, never trusted from an earlier gate).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed,
            scope: [HelperScope.HelperActionId.Read]);
        var svc = new ProjectService(store, new AuthorizationService(store, userInfo), userInfo, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            svc.CreateGoalAsync(Helper, NoRoles, new CreateGoalRequest
            {
                Title = "Acting goal",
                Description = "acted body",
                Audience = null,
            }, TestContext.Current.CancellationToken));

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

    [Fact(DisplayName = "CreateGoalAsync: no acting-as marker keeps ActedById null (the helper is themself)")]
    public async Task CreateGoalAsync_WithoutSwitch_StoresNullActedById()
    {
        var store = await BootStoreAsync();
        var (userInfo, authz) = Services(store, actingAsOwnerId: null);
        var svc = new ProjectService(store, authz, userInfo, actingAs: new MutableActingAsContext(null), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!));

        var goal = await svc.CreateGoalAsync(Helper, NoRoles, new CreateGoalRequest
        {
            Title = "Acting goal",
            Description = "acted body",
            Audience = null,
        }, TestContext.Current.CancellationToken);

        Assert.Equal(Helper, goal.AuthorId);
        Assert.Null(goal.ActedById);

        var loaded = await LoadAsync<ProjectGoal>(store, goal.Id);
        Assert.Null(loaded.ActedById);
    }

    // ── 6 — the no-seam default (legacy positional construction) ───────────

    [Fact(DisplayName = "All five Projects-family lanes: the no-seam default keeps ActedById null on every surface")]
    public async Task AllProjectsLanes_NoSeam_StoresNullActedById()
    {
        var store = await BootStoreAsync();
        var (userInfo, authz) = Services(store, actingAsOwnerId: null);
        // The legacy positional construction (no acting-as seam) — the default
        // no-marker posture on every Projects-family surface.
        var projects = new ProjectService(store, authz, userInfo, actingAs: new Kumunita.Core.Authorization.NoActingAsContext(), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!));
        var boards = new BoardService(store, authz, userInfo, actingAs: new Kumunita.Core.Authorization.NoActingAsContext(), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!));
        var todos = new TodoService(store, authz, userInfo, actingAs: new Kumunita.Core.Authorization.NoActingAsContext(), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!));
        var todoComments = new TodoCommentService(store, authz, userInfo, actingAs: new Kumunita.Core.Authorization.NoActingAsContext(), actingAuthorship: new Kumunita.Core.Authorization.ActingAuthorship(null, null!));
        await Plant(store, new TodoItem { Id = "acted-projects-todo", AuthorId = Helper, Title = "todo", Created = DateTimeOffset.UtcNow, Audience = null });

        var goal = await projects.CreateGoalAsync(Helper, NoRoles, new CreateGoalRequest { Title = "g", Audience = null }, TestContext.Current.CancellationToken);
        Assert.Null(goal.ActedById);

        var project = await projects.CreateProjectAsync(Helper, NoRoles, new CreateProjectRequest { Title = "p", Audience = null }, TestContext.Current.CancellationToken);
        Assert.Null(project.ActedById);

        var board = await boards.CreateBoardAsync(Helper, NoRoles, new CreateBoardRequest { Title = "b", Lanes = [], Audience = null }, TestContext.Current.CancellationToken);
        Assert.Null(board.ActedById);

        var todo = await todos.CreateTodoAsync(Helper, NoRoles, new CreateTodoRequest { Title = "t", Audience = null }, TestContext.Current.CancellationToken);
        Assert.Null(todo.ActedById);

        var comment = await todoComments.CreateTodoCommentAsync(
            "acted-projects-todo", Helper, NoRoles, "a comment", null, null, TestContext.Current.CancellationToken);
        Assert.Null(comment.ActedById);
    }

    // ── 7 — G07e: projects-family edit/delete resolve the editor (GD1) ────
    //
    // The plan row: an acting helper with a live `post` grant edits / deletes
    // the managed account's project, board and to-do; a grant narrowed to
    // `read` refuses the acting edit with exactly one `delegation.resolve`
    // Deny row; a to-do comment delete resolves the editor under a `comment`
    // grant (the lane exists — TodoCommentService.DeleteTodoCommentAsync).

    [Fact(DisplayName = "UpdateProjectAsync: acting in scope edits the managed account's project with Allow delegation rows")]
    public async Task UpdateProject_ActingInScope_ResolvesManagedEditorAndAudits()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // The acting write seam needs a live grant carrying `post` (GD1: `post`
        // covers projects) — otherwise the seam refuses.
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var svc = new ProjectService(store, new AuthorizationService(store, userInfo), userInfo, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));
        await Plant(store, new Project { Id = "g07e-proj", AuthorId = Managed, Title = "old title", Description = "old body", Created = DateTimeOffset.UtcNow });

        await svc.UpdateProjectAsync("g07e-proj", Helper, NoRoles, new UpdateProjectRequest
        {
            Title = "new title", Description = "new body",
        }, TestContext.Current.CancellationToken);

        var project = await LoadAsync<Project>(store, "g07e-proj");
        Assert.Equal("new title", project.Title);
        Assert.Equal("new body", project.Description);
        await AssertEditAuditRows(store, "g07e-proj", count: 1);
    }

    [Fact(DisplayName = "UpdateProjectAsync: a narrowed grant without `post` refuses with exactly one Deny row")]
    public async Task UpdateProject_UntickedPostAction_ThrowsWithSingleDenyRow()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // A narrowed grant: the helper may read but not post — the unticked
        // action must refuse at the write seam (invariant C-4).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed,
            scope: [HelperScope.HelperActionId.Read]);
        var svc = new ProjectService(store, new AuthorizationService(store, userInfo), userInfo, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));
        await Plant(store, new Project { Id = "g07e-refused-proj", AuthorId = Managed, Title = "unchanged", Description = "unchanged", Created = DateTimeOffset.UtcNow });

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            svc.UpdateProjectAsync("g07e-refused-proj", Helper, NoRoles, new UpdateProjectRequest
            {
                Title = "new title", Description = "new body",
            }, TestContext.Current.CancellationToken));

        Assert.Equal("unchanged", (await LoadAsync<Project>(store, "g07e-refused-proj")).Description);
        await AssertSingleDenyRow(store);
    }

    [Fact(DisplayName = "Update/DeleteBoardAsync: acting in scope edits and deletes the managed account's board with Allow delegation rows")]
    public async Task UpdateAndDeleteBoard_ActingInScope_ResolvesManagedEditorAndAudits()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var svc = new BoardService(store, new AuthorizationService(store, userInfo), userInfo, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));
        await Plant(store, new KanbanBoard { Id = "g07e-board", AuthorId = Managed, Title = "old title", Description = "old body", Created = DateTimeOffset.UtcNow });

        await svc.UpdateBoardAsync("g07e-board", Helper, NoRoles, new UpdateBoardRequest
        {
            Title = "new title", Description = "new body",
        }, TestContext.Current.CancellationToken);
        await svc.DeleteBoardAsync("g07e-board", Helper, NoRoles, TestContext.Current.CancellationToken);

        var board = await LoadAsync<KanbanBoard>(store, "g07e-board");
        Assert.Equal("new title", board.Title);
        Assert.True(board.IsDeleted);
        await AssertEditAuditRows(store, "g07e-board", count: 2);
    }

    [Fact(DisplayName = "Update/DeleteTodoAsync: acting in scope edits and deletes the managed account's to-do with Allow delegation rows")]
    public async Task UpdateAndDeleteTodo_ActingInScope_ResolvesManagedEditorAndAudits()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var svc = new TodoService(store, new AuthorizationService(store, userInfo), userInfo, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));
        await Plant(store, new TodoItem { Id = "g07e-todo", AuthorId = Managed, Title = "old title", Body = "old body", Created = DateTimeOffset.UtcNow });

        await svc.UpdateTodoAsync("g07e-todo", Helper, NoRoles, new UpdateTodoRequest
        {
            Title = "new title", Body = "new body",
        }, TestContext.Current.CancellationToken);
        await svc.DeleteTodoAsync("g07e-todo", Helper, NoRoles, TestContext.Current.CancellationToken);

        var todo = await LoadAsync<TodoItem>(store, "g07e-todo");
        Assert.Equal("new title", todo.Title);
        Assert.True(todo.IsDeleted);
        await AssertEditAuditRows(store, "g07e-todo", count: 2);
    }

    [Fact(DisplayName = "DeleteTodoCommentAsync: acting in scope with a `comment` grant soft-deletes the managed account's comment with an Allow row")]
    public async Task DeleteTodoComment_ActingInScope_SoftDeletesWithDelegationAudit()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // A `comment` grant (GD1: `comment` covers comments) — the comment
        // delete lane resolves the editor through it.
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var svc = new TodoCommentService(store, new AuthorizationService(store, userInfo), userInfo, actingAs: new MutableActingAsContext(Managed), actingAuthorship: NewSeam(store, Managed));
        await Plant(store, new TodoItem { Id = "g07e-comment-todo", AuthorId = Managed, Title = "todo", Created = DateTimeOffset.UtcNow });
        await Plant(store, new TodoComment { Id = "g07e-comment", TodoId = "g07e-comment-todo", AuthorId = Managed, Body = "to delete", Created = DateTimeOffset.UtcNow });

        var comment = await svc.DeleteTodoCommentAsync(
            "g07e-comment-todo", "g07e-comment", Helper, NoRoles, TestContext.Current.CancellationToken);

        Assert.NotNull(comment.DeletedAt);
        await AssertEditAuditRows(store, "g07e-comment", count: 1);
    }

    [Fact(DisplayName = "UpdateTodoAsync: not acting, the helper edits their own to-do without a delegation.edit row")]
    public async Task UpdateTodo_NotActing_EditsOwnWithoutDelegationAudit()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // No acting-as marker: the editor is the actor themself, nothing
        // delegated happened — no audit row (GD2).
        var svc = new TodoService(store, new AuthorizationService(store, userInfo), userInfo, actingAs: new MutableActingAsContext(null), actingAuthorship: NewSeam(store, null));
        await Plant(store, new TodoItem { Id = "g07e-own-todo", AuthorId = Helper, Title = "old title", Body = "old body", Created = DateTimeOffset.UtcNow });

        await svc.UpdateTodoAsync("g07e-own-todo", Helper, NoRoles, new UpdateTodoRequest
        {
            Title = "new title", Body = "new body",
        }, TestContext.Current.CancellationToken);

        var todo = await LoadAsync<TodoItem>(store, "g07e-own-todo");
        Assert.Equal("new body", todo.Body);
        await AssertNoEditAuditRows(store);
    }

    // ── shared helpers ──────────────────────────────────────────────────────

    /// <summary>The G07e edit-audit pin (GD2): the <c>delegation.edit</c>
    /// rows the seam wrote while resolving the editor — Outcome Allow, Via
    /// Delegation, actor = the helper, effective principal = the managed
    /// account, target = the item id.</summary>
    private static async Task AssertEditAuditRows(IDocumentStore store, string targetId, int count)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var read = store.QuerySession();
        var rows = await read.Query<AccessAudit>()
            .Where(a => a.Action == "delegation.edit" && a.TargetId == targetId)
            .ToListAsync(ct);
        Assert.Equal(count, rows.Count);
        Assert.All(rows, row =>
        {
            Assert.Equal(AccessOutcome.Allow, row.Outcome);
            Assert.Equal(AccessVia.Delegation, row.Via);
            Assert.Equal(Helper, row.ActorId);
            Assert.Equal(Managed, row.EffectivePrincipalId);
            Assert.Equal(targetId, row.TargetId);
        });
    }

    /// <summary>The G07e refusal pin: exactly one <c>delegation.resolve</c>
    /// Deny row and no <c>delegation.edit</c> row — the refusal is the seam's
    /// alone (no double-log, GD2).</summary>
    private static async Task AssertSingleDenyRow(IDocumentStore store)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var read = store.QuerySession();
        var rows = await read.Query<AccessAudit>()
            .Where(a => a.Action == "delegation.edit" || a.Action == "delegation.resolve")
            .ToListAsync(ct);
        var row = Assert.Single(rows);
        Assert.Equal("delegation.resolve", row.Action);
        Assert.Equal(AccessOutcome.Deny, row.Outcome);
        Assert.Equal(AccessVia.Delegation, row.Via);
        Assert.Equal(Helper, row.ActorId);
        Assert.Equal(Managed, row.EffectivePrincipalId);
    }

    private static async Task AssertNoEditAuditRows(IDocumentStore store)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var read = store.QuerySession();
        var rows = await read.Query<AccessAudit>()
            .Where(a => a.Action == "delegation.edit")
            .ToListAsync(ct);
        Assert.Empty(rows);
    }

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
            ProjectDocTypes.Configure(opts);
        });
        await store.Storage.Database.ApplyAllConfiguredChangesToDatabaseAsync(
            null, null, TestContext.Current.CancellationToken);
        return store;
    }

    /// <summary>Compose the service pair: <see cref="UserInfoService"/> +
    /// <see cref="AuthorizationService"/> (the acting-as marker is the mutable
    /// test context; a null owner is the no-switch default).</summary>
    private static (UserInfoService User, AuthorizationService Authz) Services(IDocumentStore store, string? actingAsOwnerId)
    {
        var userInfo = new UserInfoService(store);
        var authz = new AuthorizationService(store, userInfo, new MutableActingAsContext(actingAsOwnerId));
        return (userInfo, authz);
    }

    private static async Task Plant(IDocumentStore store, object document)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var w = store.OpenSession(new Marten.Services.SessionOptions());
        w.Store(document);
        await w.SaveChangesAsync(ct);
    }

    private static async Task<T> LoadAsync<T>(IDocumentStore store, string id) where T : class
    {
        var ct = TestContext.Current.CancellationToken;
        await using var r = store.QuerySession();
        var loaded = await r.LoadAsync<T>(id, ct);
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