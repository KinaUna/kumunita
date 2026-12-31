---
id: start-improve-society-g-prompt-g07g
title: "Prompt: IMPROVE-SOCIETY round 3 — next unit (G07g)"
tier: archive
kind: plan
status: done
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-g.md
  - docs/adr/0308-managed-accounts-and-helpers.md
lane: improve-society
updated: 2026-12-23
---

> **Abstract:** copy-ready prompt for the next clean-slate agent. Start after
> G07f (`773c7e82`); implement **G07g only** — the Web batch-2 render unit
> (events, announcements, projects family show Edit/Delete while acting), fed
> by the **existing** one shared `EditorSubject` Web helper — never a new
> per-controller copy. Stop after G07g.

# Start prompt — IMPROVE-SOCIETY round 3, next unit (G07g)

Start from `development` at `773c7e82` (the G07f close) and record that
commit in the commit body. The round is measured from `19b31b0f`.
G07a–G07f are done: the seam (`6fc1b809`), posts/replies (`a4cc5bea`),
group posts (`344224bb`), events + announcements (`7494ec65`), projects
family (`73fc9c97`), Web batch 1 (`773c7e82`). The **Core** pattern is
established — do not re-derive it, and do not touch Core services in this
unit.

Read the plan's **GD1/GD2, the G07g row, and Rules**, then only these files:

- `docs/archive/lanes/improve-society/plan-improve-society-g.md` — the plan row + rules.
- `src/Kumunita.Web/Security/EditorSubject.cs` — the **one** shared helper
  G07f landed (`For` = marker-only posture, `ForAsync` = the
  grant-bearing shape through `IActingAuthorship.ResolveEditorAsync`).
  Reuse it — **never a per-controller copy**.
- The batch-2 controllers (the G07g row's "Read first"):
  `EventController.cs`, `AnnouncementController.cs` (+ `.Comments.cs`),
  and the projects family (`ProjectsController.cs`, `ProjectsBaseController.cs`,
  `BoardsController.cs`, `GoalsController.cs`, `TodosController.cs`) — find
  the exact sites: `grep -rn "AuthorId == actor" src/Kumunita.Web/Controllers`.
- How G07f fed the batch-1 detail pages:
  `git show 773c7e82 -- src/Kumunita.Web/Controllers/PostsController.cs` —
  replicate the posture (resolve the editor once per action; only the
  write-posture flags move), don't invent a new shape.
- `tests/Kumunita.Web.Tests/Authorization/EditorSubjectTests.cs` — the
  harness the G07f pins use (incl. the `PostgresFixture` scratch-store boot
  idiom for the real-`PostService` lanes); replicate, don't invent.

## The unit (G07g — Web batch 2: events, announcements, projects family)

1. Feed each batch-2 controller's author-only render flags
   (`IsAuthor` / `CanEdit` on the event, announcement, project, board,
   goal, todo view models) from the **existing** `EditorSubject` helper —
   same posture as G07f: acting as Ingrid shows Edit/Delete on Ingrid's
   items and hides the helper's own; the reverse when not acting.
2. Action ids follow GD1: events/announcements/projects/boards/to-dos →
   `post`; announcement comments and todo comments → `comment`. Use the
   closed `HelperScope.HelperActionId` constants, never free strings.
3. Read/visibility lanes stay actor-scoped unless the read answers "may the
   helper see what the managed person wrote" — decide per site, do not widen
   scope beyond the plan row.
4. Do not touch anything else — G08 and later are not this unit. No Core
   changes: if a Core lane looks wrong from the Web, that is a finding to
   report, not a fix to make here.

## Tests — write first, see them failing

Render tests per the plan row, replicating the G07f harness: acting as
Ingrid, her event / announcement / project / board / goal / todo shows
Edit/Delete; the helper's own doesn't (and vice versa when not acting).
The comment lane (`comment`) gets its own pin.

## Rules

- One commit, ≤ ~5 files plus tests; gates unchanged
  (`pwsh tools/check.ps1 -Fast`) — the web/docs/code failures are pre-existing;
  prove any *new* red pre-existing on `773c7e82` (baseline-worktree trick:
  `git worktree add /tmp/... 773c7e82`, run the same gate, diff) and record
  its first-red commit. The code gate compares against `origin/development` —
  the controller line-count growth G07f already flagged there is a known,
  pre-existing shape; if G07g grows it further, report, don't rebaseline.
- A `// TODO ❓` is asked, not decided.
- Core tests:
  `dotnet exec tests/Kumunita.Core.Tests/bin/Debug/net10.0/Kumunita.Core.Tests.dll -class "…"`
  (some classes need the flat namespace `Kumunita.Core.Tests.<Class>`).

**Commit message:** `feat(web): G07g — batch-2 shows Edit/Delete while acting (events, announcements, projects family)`

## Stop and report

Report the changed controllers/views/helper use, test results, gate results,
commit hash, and open questions. **Do not start G08 or any later unit.**
