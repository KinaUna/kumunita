using Kumunita.Core;
using Kumunita.Core.Identity;
using Kumunita.Core.Tests;
using Kumunita.Core.UserInfo;
using Marten;
using Xunit;
using AccessAudit = Kumunita.Core.Authorization.AccessAudit;
using AccessOutcome = Kumunita.Core.Authorization.AccessOutcome;
using AccessVia = Kumunita.Core.Authorization.AccessVia;
using ActingAuthorship = Kumunita.Core.Authorization.ActingAuthorship;
using AuthorizationFeature = Kumunita.Core.Authorization.AuthorizationFeature;
using IActingAuthorship = Kumunita.Core.Authorization.IActingAuthorship;
using IActingAsContext = Kumunita.Core.Authorization.IActingAsContext;

// The test namespace deliberately does NOT nest under Kumunita.Core.Tests.Authorization:
// a test namespace named `Authorization` shadows the Kumunita.Core.Authorization
// namespace for sibling test files (CS0234), so this file aliases the Core
// types instead. The file lives beside them on disk.
namespace Kumunita.Core.Tests;

/// <summary>
/// The <see cref="IActingAuthorship"/> seam's unit tests (IMPROVE-SOCIETY
/// fix round, plan FD3): the one shared Core seam that resolves the acting-as
/// author pair and enforces the live grant's scope via
/// <see cref="IUserInfoService.CanActForAsync"/> (ADR 0308 D3/D4/D9). The
/// four tests pin the contract the write lanes conform to:
/// <list type="number">
/// <item>resolve path 1 — not acting ⇒ <c>(actor, null)</c>;</item>
/// <item>resolve path 2 — acting, in scope ⇒ <c>(managed, helper)</c>
/// (ADR 0308 D4 as written: the managed account is the author, the helper is
/// recorded as having acted);</item>
/// <item>resolve path 3 — acting, out of scope ⇒
/// <see cref="UnauthorizedAccessException"/> + the refusal audit row;</item>
/// <item>the editor seam (<c>ResolveEditorAsync</c>, G07a GD1/GD2) — not
/// acting returns the actor; acting in scope returns the managed account +
/// an Allow <c>delegation.edit</c> row; acting out of scope throws with
/// exactly one Deny row.</item>
/// </list>
/// Same harness shape as <c>ActedByIdWriteLaneTests</c>: a fresh scratch
/// Postgres DB per test, Marten store bootstrapped with the features + doc
/// registrations, applied via <c>ApplyAllConfiguredChangesToDatabaseAsync</c>.
/// </summary>
public class ActingAuthorshipTests(PostgresFixture fixture)
{
    private const string Helper = "u-helper-authorship";
    private const string Managed = "u-managed-authorship";

    // ── 1 — not acting: (actor, null) ──────────────────────────────────────

    [Fact(DisplayName = "ResolveAsync: no acting-as marker resolves (actor, null) — the helper is themself")]
    public async Task ResolveAsync_NoMarker_ResolvesActorNull()
    {
        var store = await BootStoreAsync();
        var seam = NewSeam(store, actingAsOwnerId: null);

        var pair = await seam.ResolveAsync(Helper, HelperScope.HelperActionId.Post, default);

        Assert.Equal(Helper, pair.AuthorId);
        Assert.Null(pair.ActedById);
    }

    [Fact(DisplayName = "ResolveAsync: marker equal to the actor resolves (actor, null) — the pair never diverges")]
    public async Task ResolveAsync_MarkerNamesTheActor_ResolvesActorNull()
    {
        var store = await BootStoreAsync();
        var seam = NewSeam(store, actingAsOwnerId: Helper);

        var pair = await seam.ResolveAsync(Helper, HelperScope.HelperActionId.Post, default);

        Assert.Equal(Helper, pair.AuthorId);
        Assert.Null(pair.ActedById);
    }

    // ── 2 — acting, in scope: (managed, helper) ────────────────────────────

    [Fact(DisplayName = "ResolveAsync: acting with a live in-scope grant resolves (managed, helper) — ADR 0308 D4 as written")]
    public async Task ResolveAsync_ActingInScope_ResolvesManagedHelper()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // The helper grant: owner = the managed account, delegate = the helper,
        // scope = the fixed preset (ADR 0308 D3). The action is in scope.
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var seam = NewSeam(store, actingAsOwnerId: Managed);

        var pair = await seam.ResolveAsync(Helper, HelperScope.HelperActionId.Post, default);

        // The FD2 pair: while acting, AuthorId = the managed account and
        // ActedById = the helper. This is the shape the write lanes conform to.
        Assert.Equal(Managed, pair.AuthorId);
        Assert.Equal(Helper, pair.ActedById);
    }

    // ── 3 — acting, out of scope: refusal + audit row ──────────────────────

    [Fact(DisplayName = "ResolveAsync: acting with a narrowed grant lacking the action refuses + writes the delegation.resolve deny row")]
    public async Task ResolveAsync_ActingOutOfScope_ThrowsAndAudits()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // A narrowed grant: the helper may read but not post — the unticked
        // action must refuse at the write seam (invariant C-4: the live grant
        // is re-resolved per call, never trusted from an earlier gate).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed,
            scope: [HelperScope.HelperActionId.Read]);
        var seam = NewSeam(store, actingAsOwnerId: Managed);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => seam.ResolveAsync(Helper, HelperScope.HelperActionId.Post, default));

        // The refusal's record (audit-by-default): CanActForAsync's posture —
        // one delegation.resolve row, Outcome Deny, Via Delegation, targetKind
        // "delegation_grant". Asserted from a fresh query session so the row is
        // the committed one, not an in-flight buffer.
        await using var read = store.QuerySession();
        var ct = TestContext.Current.CancellationToken;
        var rows = await read.Query<AccessAudit>()
            .Where(a => a.Action == "delegation.resolve")
            .ToListAsync(ct);
        Assert.Single(rows);
        Assert.Equal(AccessOutcome.Deny, rows[0].Outcome);
        Assert.Equal(AccessVia.Delegation, rows[0].Via);
        Assert.Equal(Helper, rows[0].ActorId);
        Assert.Equal(Managed, rows[0].EffectivePrincipalId);
    }

    [Fact(DisplayName = "ResolveAsync: acting with no live grant at all refuses + writes the delegation.resolve deny row")]
    public async Task ResolveAsync_ActingWithoutGrant_ThrowsAndAudits()
    {
        var store = await BootStoreAsync();
        // No grant created — the marker names an account the helper holds no
        // standing for (no marker ⇒ no grant, ADR 0308 D9; a marker naming
        // an ungoverned account refuses the same way).
        var seam = NewSeam(store, actingAsOwnerId: Managed);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => seam.ResolveAsync(Helper, HelperScope.HelperActionId.Post, default));

        await using var read = store.QuerySession();
        var ct = TestContext.Current.CancellationToken;
        var rows = await read.Query<AccessAudit>()
            .Where(a => a.Action == "delegation.resolve")
            .ToListAsync(ct);
        Assert.Single(rows);
        Assert.Equal(AccessOutcome.Deny, rows[0].Outcome);
        Assert.Equal(AccessVia.Delegation, rows[0].Via);
    }

    // ── 4 — the editor seam (G07a, GD1/GD2) ───────────────────────────────

    [Fact(DisplayName = "ResolveEditorAsync: not acting returns the actor unchanged (no audit row — nothing delegated happened)")]
    public async Task ResolveEditorAsync_NotActing_ReturnsActor()
    {
        var store = await BootStoreAsync();
        var seam = NewSeam(store, actingAsOwnerId: null);

        var editor = await seam.ResolveEditorAsync(
            Helper, HelperScope.HelperActionId.Post, "post-1");

        Assert.Equal(Helper, editor);

        // No audit row: no delegation happened (GD2).
        await using var read = store.QuerySession();
        var rows = await read.Query<AccessAudit>()
            .Where(a => a.Action == "delegation.edit")
            .ToListAsync();
        Assert.Empty(rows);
    }

    [Fact(DisplayName = "ResolveEditorAsync: acting in scope returns the managed account + one Allow delegation.edit audit row (GD1/GD2)")]
    public async Task ResolveEditorAsync_ActingInScope_ReturnsManagedAndAudits()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // The helper grant: owner = the managed account, delegate = the
        // helper, scope = the fixed preset (post is in scope, ADR 0308 D3).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var seam = NewSeam(store, actingAsOwnerId: Managed);

        var editor = await seam.ResolveEditorAsync(
            Helper, HelperScope.HelperActionId.Post, "post-42");

        // GD1: the editor is the managed account (the helper edits as the
        // managed person), not the helper themself.
        Assert.Equal(Managed, editor);

        // GD2: the Allow audit row — actor = the helper, effective principal
        // = the managed account, target = the item id, Via Delegation.
        await using var read = store.QuerySession();
        var rows = await read.Query<AccessAudit>()
            .Where(a => a.Action == "delegation.edit")
            .ToListAsync();
        Assert.Single(rows);
        Assert.Equal(AccessOutcome.Allow, rows[0].Outcome);
        Assert.Equal(AccessVia.Delegation, rows[0].Via);
        Assert.Equal(Helper, rows[0].ActorId);
        Assert.Equal(Managed, rows[0].EffectivePrincipalId);
        Assert.Equal("post-42", rows[0].TargetId);
    }

    [Fact(DisplayName = "ResolveEditorAsync: acting out of scope throws, with exactly one Deny row (CanActForAsync's refusal — no double log)")]
    public async Task ResolveEditorAsync_ActingOutOfScope_ThrowsWithSingleDenyRow()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // A narrowed grant: the helper may read but not post — unticking the
        // `post` action removes the right to change posts (GD1).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed,
            scope: [HelperScope.HelperActionId.Read]);
        var seam = NewSeam(store, actingAsOwnerId: Managed);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => seam.ResolveEditorAsync(
                Helper, HelperScope.HelperActionId.Post, "post-42"));

        // CanActForAsync's refusal row is the **only** row — the seam does
        // not re-log on the deny path (GD2's "do not double-log").
        await using var read = store.QuerySession();
        var rows = await read.Query<AccessAudit>()
            .Where(a => a.Action == "delegation.resolve"
                   || a.Action == "delegation.edit")
            .ToListAsync();
        Assert.Single(rows);
        Assert.Equal(AccessOutcome.Deny, rows[0].Outcome);
        Assert.Equal(AccessVia.Delegation, rows[0].Via);
        Assert.Equal(Helper, rows[0].ActorId);
        Assert.Equal(Managed, rows[0].EffectivePrincipalId);
    }

    // ── 5 — the render path (render resolution must not audit the edit) ──
    //
    // ADR 0308 D1 as proposed — owner confirmation at close: the
    // render / Web pre-gate resolves the editor through the existing scope-
    // enforcing <c>ResolveAsync</c> (editor = the pair's AuthorId) — the
    // side-effect-free path — while the mutation keeps
    // <c>ResolveEditorAsync</c> as the <b>one</b> place a <c>delegation.edit</c>
    // Allow row is written (GD2). These pins hold that split: the same
    // scope-enforcement and refusal posture, but zero edit audit on the
    // render path.

    [Fact(DisplayName = "Render: not acting resolves the actor and writes no audit row of any kind")]
    public async Task Render_NotActing_ReturnsActor_NoAuditRow()
    {
        var store = await BootStoreAsync();
        var seam = NewSeam(store, actingAsOwnerId: null);

        // The render path = the scope-enforcing ResolveAsync (editor = the
        // pair's AuthorId, ADR 0308 D1): it is the side-effect-free
        // half of the seam by construction.
        var pair = await seam.ResolveAsync(Helper, HelperScope.HelperActionId.Post, default);

        Assert.Equal(Helper, pair.AuthorId);

        // No audit row of any kind: nothing delegated happened (GD2).
        await using var read = store.QuerySession();
        var rows = await read.Query<AccessAudit>()
            .ToListAsync();
        Assert.Empty(rows);
    }

    [Fact(DisplayName = "Render: acting in scope resolves the managed account and writes no delegation.edit Allow row")]
    public async Task Render_ActingInScope_ReturnsManaged_NoEditAuditRow()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var seam = NewSeam(store, actingAsOwnerId: Managed);

        var pair = await seam.ResolveAsync(Helper, HelperScope.HelperActionId.Post, default);

        Assert.Equal(Managed, pair.AuthorId);

        // The render must not audit the edit (GD2's audit belongs to the
        // mutation's ResolveEditorAsync): no delegation.edit row, and no
        // resolve row — an in-scope resolution is not a refusal. (The
        // delegation.grant row from the harness setup is not part of the pin.)
        await using var read = store.QuerySession();
        var rows = await read.Query<AccessAudit>()
            .Where(a => a.Action == "delegation.edit"
                   || a.Action == "delegation.resolve")
            .ToListAsync();
        Assert.Empty(rows);
    }

    [Fact(DisplayName = "Render: acting out of scope throws, with exactly one delegation.resolve Deny row and no edit row")]
    public async Task Render_ActingOutOfScope_ThrowsWithDenyRowOnly()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed,
            scope: [HelperScope.HelperActionId.Read]);
        var seam = NewSeam(store, actingAsOwnerId: Managed);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => seam.ResolveAsync(Helper, HelperScope.HelperActionId.Post, default));

        // The refusal row is CanActForAsync's (the only row); the render path
        // contributes no delegation.edit row of its own.
        await using var read = store.QuerySession();
        var rows = await read.Query<AccessAudit>()
            .Where(a => a.Action == "delegation.resolve"
                   || a.Action == "delegation.edit")
            .ToListAsync();
        Assert.Single(rows);
        Assert.Equal(AccessOutcome.Deny, rows[0].Outcome);
        Assert.Equal("delegation.resolve", rows[0].Action);
    }

    [Fact(DisplayName = "Render and mutation: same editor for the same input; only the mutation writes the Allow row")]
    public async Task RenderAndMutation_SameEditor_OnlyMutationAudits()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var seam = NewSeam(store, actingAsOwnerId: Managed);

        var renderEditor = (await seam.ResolveAsync(
            Helper, HelperScope.HelperActionId.Post, default)).AuthorId;
        var mutationEditor = await seam.ResolveEditorAsync(
            Helper, HelperScope.HelperActionId.Post, "post-42");

        // Same editor for the same input (GD1 — the managed account is the
        // editor on both paths).
        Assert.Equal(Managed, renderEditor);
        Assert.Equal(mutationEditor, renderEditor);

        // Exactly one Allow row, and it is the mutation's (actor = the
        // helper, effective principal = the managed account, target = the
        // item id): the render contributed zero (GD2).
        await using var read = store.QuerySession();
        var rows = await read.Query<AccessAudit>()
            .Where(a => a.Action == "delegation.edit")
            .ToListAsync();
        Assert.Single(rows);
        Assert.Equal(AccessOutcome.Allow, rows[0].Outcome);
        Assert.Equal(AccessVia.Delegation, rows[0].Via);
        Assert.Equal(Helper, rows[0].ActorId);
        Assert.Equal(Managed, rows[0].EffectivePrincipalId);
        Assert.Equal("post-42", rows[0].TargetId);
    }

    [Fact(DisplayName = "Render then mutation: yields exactly one Allow row (the render contributed zero)")]
    public async Task RenderThenMutation_ExactlyOneAllowRow()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var seam = NewSeam(store, actingAsOwnerId: Managed);

        // One change, as the Web drives it: the render/pre-gate resolves the
        // editor side-effect-free, then the mutation's lane resolves it and
        // writes the audit.
        await seam.ResolveAsync(Helper, HelperScope.HelperActionId.Post, default);
        var editor = await seam.ResolveEditorAsync(
            Helper, HelperScope.HelperActionId.Post, "post-7");

        Assert.Equal(Managed, editor);

        // The render contributed zero rows: exactly one Allow row in total,
        // shaped as the mutation's (GD2 — the mutation is the audit owner).
        await using var read = store.QuerySession();
        var rows = await read.Query<AccessAudit>()
            .Where(a => a.Action == "delegation.edit")
            .ToListAsync();
        Assert.Single(rows);
        Assert.Equal(AccessOutcome.Allow, rows[0].Outcome);
        Assert.Equal(AccessVia.Delegation, rows[0].Via);
        Assert.Equal(Helper, rows[0].ActorId);
        Assert.Equal(Managed, rows[0].EffectivePrincipalId);
        Assert.Equal("post-7", rows[0].TargetId);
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
            CoreDocTypes.Configure(opts);
            PostDocTypes.Configure(opts);
        });
        await store.Storage.Database.ApplyAllConfiguredChangesToDatabaseAsync(
            null, null, TestContext.Current.CancellationToken);
        return store;
    }

    /// <summary>Compose the seam over the live services: a real
    /// <see cref="UserInfoService"/> (the grant rows + refusal audit posture
    /// come from it, not from a substitute) and the mutable acting-as marker.</summary>
    private static IActingAuthorship NewSeam(IDocumentStore store, string? actingAsOwnerId)
    {
        var userInfo = new UserInfoService(store);
        return new ActingAuthorship(new MutableActingAsContext(actingAsOwnerId), userInfo);
    }

    /// <summary>The mutable acting-as marker for the tests: the managed account
    /// the helper acts for (null = no switch — the thin-token default).</summary>
    private sealed class MutableActingAsContext(string? actingAsOwnerId) : IActingAsContext
    {
        public string? ActingAsOwnerId { get; set; } = actingAsOwnerId;

        public void SetActingAs(string? ownerId) => ActingAsOwnerId = ownerId;
    }
}