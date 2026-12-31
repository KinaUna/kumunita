---
id: g07b-prompt
title: "Prompt: IMPROVE-SOCIETY round 3 — posts and replies edit/delete (G07b)"
tier: archive
kind: plan
status: done
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-g.md
  - docs/archive/lanes/improve-society/start-improve-society-g-prompt.md
  - docs/adr/0308-managed-accounts-and-helpers.md
lane: improve-society
updated: 2026-12-22
---

> **Abstract:** copy-ready prompt for the next clean-slate agent of
> IMPROVE-SOCIETY round 3. G07a (commit `6fc1b809`) landed the editor
> seam: `IActingAuthorship.ResolveEditorAsync(actorId, actionId, targetId)`.
> This prompt implements **G07b only** — the `PostService` posts and
> replies edit/delete lanes resolve the editor (`post` / `reply`), with
> the comparison kept **inline** for the decision-free-read gate. Later
> units (G07c and on) are separate clean-slate prompts. **Who is it for:**
> the agent that continues round 3. **When to read the rest:** the whole
> file is short — read it, then only the "Read first" list below.

# IMPROVE-SOCIETY round 3 — G07b: posts and replies edit/delete

You are working in the Kumunita repository (`.NET 10`; Marten +
Wolverine; server-rendered Razor). Start from `development`, which
includes G07a (`6fc1b809`); **note the commit you start from** in the
commit body. The round is measured from `19b31b0f`.

The plan is
[`plan-improve-society-g.md`](plan-improve-society-g.md). The Decisions
table (GD1–GD5) and the Rules section are binding; this prompt
implements **G07b only**. If G07b needs a change beyond its scope
(`PostService` + tests), stop and ask; do not improvise a later unit
(G07c is group posts — a different service).

## Read first (only these, plus the plan's Rules)

- `src/Kumunita.Core/Authorization/IActingAuthorship.cs` and `ActingAuthorship.cs` — the G07a seam you consume: `ResolveEditorAsync` returns the actor (not acting), the managed account + an Allow `delegation.edit` row (acting, in scope), or throws (acting, out of scope — the `CanActForAsync` Deny row is the only row).
- `src/Kumunita.Core/Posts/PostService.cs` — grep `IsAuthorAsync`: the four author-only call sites (post edit, reply edit, post delete, reply delete) plus the now-orphaned private wrapper. The write-lane `SEC-READ:` comments mark the load+compare sites.
- `tests/Kumunita.Core.Tests/Posts/ActedByIdWriteLaneTests.cs` — the harness to mirror (fresh scratch Postgres per test, real `UserInfoService`, `CreateGrantAsync` with a narrowed `scope:`).
- `tests/Kumunita.Core.Tests/Authorization/ActingAuthorshipTests.cs` — the G07a seam tests: the exact Allow/Deny row assertions to reuse.
- The "Round-3 consequences" section of [`docs/adr/0308-managed-accounts-and-helpers.md`](../../../adr/0308-managed-accounts-and-helpers.md) — GD1/GD2 as decided.
- The plan's G07b row and the Rules.

## The unit — G07b: posts and replies resolve the editor (GD1)

At every author-only site in `PostService` that guards a **post** or
**reply** edit or delete (the four `IsAuthorAsync` call sites):

- **Pick the action (GD1):** `post` for the post sites, `reply` for the
  reply sites — the action that created the item covers changing it.
- **Resolve the editor first:**
  `var editor = await _actingAuthorship.ResolveEditorAsync(actorId, <action>, <item id>, ct);`
  — it enforces the live grant's scope per call (invariant C-4), writes
  the Allow row when acting in scope, and throws when acting out of
  scope.
- **Then compare inline:**
  `if (!string.Equals(post.AuthorId, editor, StringComparison.Ordinal)) throw ...`
  The decision must be **visible in the method body** — the
  decision-free-read gate goes red if a public read lane hides its
  decision behind a helper call (the F03 trap). `editor` may be the
  actor or the managed account; the comparison itself never changes.
- **Delete `PostService`'s private `IsAuthorAsync` wrapper** once the
  four sites are migrated — grep proves it (no `IsAuthorAsync` left in
  `PostService.cs`). The same-named private wrappers in the *other*
  services (`EventService`, `AnnouncementService`, `ProjectsStore`,
  `InventoryService`) are theirs — G07d/G07e migrate them; leave them.
- Do **not** touch the moderator lanes (`HidePostAsync` /
  `RemovePostAsync`), the write lanes, or `ResolveActedByIdFallback`
  (G10 owns the fallbacks).

**Tests (write first, see them failing, then make them pass)** — extend
`ActedByIdWriteLaneTests.cs` (or a sibling in
`tests/Kumunita.Core.Tests/Posts/`):

1. Acting as Ingrid (managed), a live grant carrying `post` → the
   helper edits Ingrid's post (text changes) and deletes it; one
   `delegation.edit` Allow row per change (actor = helper, effective
   principal = Ingrid, target = the item id).
2. Same for a **reply** (action `reply`): edit and delete, audited.
3. Grant narrowed to `read` (`post` unticked) → the acting helper's
   post edit throws; exactly one Deny row (`delegation.resolve`) —
   unticking the action removes the right (GD1).
4. Regression: **not acting**, the helper edits a post authored by the
   helper → allowed, and **no** `delegation.edit` row (nothing
   delegated happened).

## Rules (from the plan — non-negotiable)

- One commit, ≤ ~5 files plus tests.
- The test crosses the seam it fixes, written first and seen failing.
- Gates unchanged: `pwsh tools/check.ps1 -Fast`. The web/docs/code reds
  were already proven pre-existing on `19b31b0f` during G07a (recorded
  in `6fc1b809`); the Core suite carries seven pre-existing
  localization reds (universe count 2955 vs 2950) — same set, none in
  your files. Any **new** red must be proved pre-existing on
  `19b31b0f` with the first-red commit recorded before you claim it.
- The author-only comparison stays **inline** (decision-free-read gate).
- A `// TODO ❓` is asked, not decided.
- Core tests: `dotnet exec tests/Kumunita.Core.Tests/bin/Debug/net10.0/Kumunita.Core.Tests.dll -class "…"` (xunit.v3 in-process runner; single-dash `-class`; `dotnet test` hits a discovery bug on this machine).

**Commit message shape:** `feat(posts): G07b — post and reply edit/delete resolve the editor (GD1)`

## Stop and report

When G07b is done: report what changed (the four sites + the deleted
wrapper), the test results (the four seam tests), the gate results, the
commit hash, and any open questions. **Do not start G07c or any later
unit** — each is its own clean-slate prompt.
