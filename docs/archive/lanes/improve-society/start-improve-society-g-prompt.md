---
id: start-improve-society-g-prompt
title: "Prompt: IMPROVE-SOCIETY round 3 — continue the G07 units (next: G07e)"
tier: archive
kind: plan
status: done
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-g.md
  - docs/archive/lanes/improve-society/g07d-prompt.md
  - docs/adr/0308-managed-accounts-and-helpers.md
lane: improve-society
updated: 2026-12-23
---

> **Abstract:** copy-ready prompt for the next clean-slate agent. Start after
> G07d (`7494ec65`); implement **G07e only** — the projects family
> (`ProjectsStore.IsAuthorAsync` callers: projects, boards, to-dos,
> `TodoCommentService`) resolves the editor through the G07a seam, each author
> comparison stays inline, the wrapper is deleted only when every caller is
> converted, add seam-crossing tests, and stop.

# G07e — projects family edit/delete

Start from `development` at `7494ec65` (the current G07d baseline) and record
that commit in the commit body. The round is measured from `19b31b0f`.
G07a–G07d are done: the seam (`6fc1b809`), posts/replies (`a4cc5bea`),
group posts (`344224bb`), events + announcements (`7494ec65`). The pattern is
established — replicate it exactly; do not re-derive it.

Read the plan's **GD1/GD2, the G07e row, and Rules**, then only these files:

- `src/Kumunita.Core/Authorization/IActingAuthorship.cs` and
  `ActingAuthorship.cs` (the seam — `ResolveEditorAsync` semantics).
- `src/Kumunita.Core/Projects/ProjectsStore.cs` (the `IsAuthorAsync` wrapper
  at ~100-135 and **every** caller — grep first: projects, boards and to-dos
  live across several services) and `src/Kumunita.Core/Projects/TodoCommentService.cs`.
- One migrated reference for the exact pattern: `Posts/PostService.cs` (G07b)
  or `Events/EventService.cs` (G07d) — copy the resolve line and the inline
  comparison verbatim, comments included.
- `tests/Kumunita.Core.Tests/Projects/ActedByIdWriteLaneTestsProjects.cs` for
  the seam-crossing harness and audit assertions;
  `tests/Kumunita.Core.Tests/Posts/ActedByIdWriteLaneTestsBatch2.cs` (G07d's
  seven tests) for the test shapes.
- The "Round-3 consequences" section of
  `docs/adr/0308-managed-accounts-and-helpers.md`.

## The unit

At each author-only **project / board / to-do / to-do-comment edit or delete**
site:

1. Resolve the editor with the G07b–G07d pattern:
   `var editor = await (_actingAuthorship?.ResolveEditorAsync(actorId,
   HelperScope.HelperActionId.<Action>, doc.Id) ?? Task.FromResult(actorId)).ConfigureAwait(false);`
   Use `post` for projects, boards and to-dos (GD1: `post` covers posts,
   events, announcements, projects, boards and to-dos) and `comment` for the
   to-do comment. The services **already hold the optional `IActingAuthorship`
   seam** where their create lanes resolve the pair through it — reuse that
   field, add no new constructor parameter. Where a service holds no seam yet
   (grep `_actingAuthorship` to find out), the no-seam fallback keeps
   compiling — report it as an open question, do not change a constructor on
   your own.
2. Keep the comparison inline in the method body:
   `string.Equals(doc.AuthorId, editor, StringComparison.Ordinal)`.
   `ProjectsStore.IsAuthorAsync` is `protected` and shared — delete it only
   when **every** caller has been converted (grep before and after; if a caller
   lives outside this unit's files, leave the wrapper and say so).
3. Read/visibility lanes stay actor-scoped unless the read answers "may the
   helper see what the managed person wrote" — decide per site, do not widen
   scope beyond the plan row.
4. Do not touch anything else — G07f/G07g are Web units, not this one.

## Tests — write first, see them failing

1. Acting helper with a live `post` grant edits/deletes the managed account's
   project, board and to-do; assert one Allow `delegation.edit` row per change,
   with actor = helper, effective principal = managed account, and target =
   item id.
2. A grant narrowed to `read` refuses the acting edit and writes exactly one
   `delegation.resolve` Deny row.
3. To-do comment delete under a `comment` grant resolves the editor (or reports
   that no such lane exists — invent nothing).

## Rules

- One commit, ≤ ~5 files plus tests; gates unchanged
  (`pwsh tools/check.ps1 -Fast`) — the web/docs/code failures are pre-existing;
  prove any *new* red pre-existing on `19b31b0f` and record its first-red
  commit. The code gate compares against `origin/development`: if a migrated
  method's cc grows by the `??` token, raise its baseline entry **with an
  `adr:` reason** (G07d precedent: `tools/code/code-baseline.json`).
- Keep the comparison inline. A `// TODO ❓` is asked, not decided.
- Core tests:
  `dotnet exec tests/Kumunita.Core.Tests/bin/Debug/net10.0/Kumunita.Core.Tests.dll -class "…"`
  (note: some classes need the flat namespace `Kumunita.Core.Tests.<Class>`,
  not the file's nested one).

**Commit message:** `feat(projects): G07e — project/board/todo/comment edit/delete resolves the editor (GD1)`

## Stop and report

Report the changed sites, test results, gate results, commit hash, and open
questions. **Do not start G07f or any later unit.**

---

<!-- Historical: the original G07a start prompt (round 3's first unit, done at 6fc1b809). Kept below for the record. -->

> **Abstract:** copy-ready prompt for the first clean-slate agent of
> IMPROVE-SOCIETY round 3. The round-2 verification found every
> round-1 finding fixed, plus three seam gaps; GD1 (decided 2026-12-22)
> sets the rule: a helper acting as the managed person may edit and
> delete what was written as that person, within the grant's scope.
> This prompt implements **G07a only** — the editor seam and the ADR
> amendment — and stops. Later units (G07b and on) are separate
> clean-slate prompts, one per unit. **Who is it for:** the agent that
> starts round 3. **When to read the rest:** the whole file is short —
> read it, then only the "Read first" list below.

# Start IMPROVE-SOCIETY round 3 — G07a

You are working in the Kumunita repository (`.NET 10`; Marten +
Wolverine; server-rendered Razor). Start from `development` and
**note the commit you start from** in the commit body; the round is
measured from `19b31b0f`.

The plan is
[`plan-improve-society-g.md`](plan-improve-society-g.md). The Decisions
table (GD1–GD5) and the Rules section are binding; this prompt
implements **G07a only**. If G07a needs a change beyond its scope
(the seam + tests + ADR), stop and ask; do not improvise a later unit.

## Read first (only these, plus the plan's Rules)

- `src/Kumunita.Core/Authorization/ActingAuthorship.cs` and `IActingAuthorship.cs` — the seam you extend.
- `src/Kumunita.Core/Identity/UserInfoService.cs`, `CanActForAsync` (~lines 200–270) — the existing acting/scope/audit-row shape you mirror.
- `tests/Kumunita.Core.Tests/.../ActingAuthorshipTests.cs` — the test file you extend.
- [`docs/adr/0308-managed-accounts-and-helpers.md`](../../../adr/0308-managed-accounts-and-helpers.md) — the ADR you amend.
- The plan's G07a row and GD1/GD2 rows.

## The unit — G07a: editor seam + ADR (GD1, GD2)

Add `ResolveEditorAsync(actorId, actionId, targetId)` to
`IActingAuthorship`/`ActingAuthorship`:

- **Not acting** → returns the actor unchanged (no audit row needed —
  nothing delegated happened).
- **Acting and in scope** → returns the **managed account** and writes
  an **Allow** audit row: `delegation.edit`, actor = helper, effective
  principal = managed account, target = the item id.
- **Acting and out of scope** → throws, leaving the `CanActForAsync`
  refusal row as the only row (do not double-log).

Then:

- **Delete `IsAuthorAsync` or redefine it** to call the new seam — no
  plain-identity copy of the comparison left behind (grep proves it).
- **Amend ADR 0308** with GD1 and GD2 (status: GD1 decided, GD2
  proposed-follows-GD1), including the "unticking the action removes
  the right to change items with it" consequence.

**Tests (write first, see them failing, then make them pass):**

1. Not acting → `ResolveEditorAsync` returns the actor.
2. Acting in scope → returns the managed account **and** an Allow
   audit row with both ids and the target.
3. Acting out of scope → throws, and exactly one Deny row exists.

## Rules (from the plan — non-negotiable)

- One commit, ≤ ~5 files plus tests.
- The test crosses the seam it fixes, written first and seen failing.
- Gates unchanged: `pwsh tools/check.ps1 -Fast` green before you call
  it done. If a red appears, prove it pre-existing on `19b31b0f`
  (record the first-red commit) before claiming it.
- The author-only comparisons in later lanes must stay **inline** —
  G07a does not touch lanes, but do not introduce any helper that
  hides a decision from the method body (decision-free-read gate).
- A `// TODO ❓` is asked, not decided.

**Commit message shape:** `feat(authorization): G07a editor seam — ResolveEditorAsync with audit rows (GD1/GD2)`

## Stop and report

When G07a is done: report what changed, the test results (the three
seam tests), the gate results, the commit hash, and any open
questions. **Do not start G07b or any later unit** — each is its own
clean-slate prompt.
