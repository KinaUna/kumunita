---
id: g07e-prompt
title: "Prompt: IMPROVE-SOCIETY round 3 — projects family edit/delete (G07e)"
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