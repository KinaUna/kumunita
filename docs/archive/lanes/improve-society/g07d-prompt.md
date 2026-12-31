---
id: g07d-prompt
title: "Prompt: IMPROVE-SOCIETY round 3 — events & announcements edit/cancel/delete (G07d)"
tier: archive
kind: plan
status: done
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-g.md
  - docs/archive/lanes/improve-society/g07c-prompt.md
  - docs/adr/0308-managed-accounts-and-helpers.md
lane: improve-society
updated: 2026-12-22
---

> **Abstract:** copy-ready prompt for the next clean-slate agent. Start after
> G07c (`344224bb`); implement **G07d only** — the events and announcements
> edit/cancel/delete sites resolve the editor through the G07a seam, each
> author comparison stays inline, add seam-crossing tests, and stop.

# G07d — events & announcements edit/cancel/delete

Start from `development` at `344224bb` (the actual current G07c baseline)
and record that commit in the commit body. The round is measured from
`19b31b0f`.

Read the plan's **GD1/GD2, the G07d row, and Rules**, then only these files:

- `src/Kumunita.Core/Authorization/IActingAuthorship.cs` and `ActingAuthorship.cs`.
- `src/Kumunita.Core/Events/EventService.cs` (five `IsAuthorAsync` sites at
  ~392/468/1040/1156/1204 + the private wrapper at ~1411) and
  `EventService.Group.cs`.
- `src/Kumunita.Core/Announcements/AnnouncementService.cs` (sites at
  ~268/607 + the wrapper at ~1096) and `AnnouncementService.Comments.cs`
  (site at ~230).
- `tests/Kumunita.Core.Tests/Posts/ActedByIdWriteLaneTests.cs` for the
  seam-crossing test harness and audit assertions; an Events or
  Announcements test class for the service-construction shape.
- The "Round-3 consequences" section of `docs/adr/0308-managed-accounts-and-helpers.md`.

## The unit

At each author-only **event / announcement / comment edit, cancel, or
delete** site:

1. Resolve the editor with `ResolveEditorAsync(actorId, actionId, targetId, ct)`
   — the G07b/G07c pattern:
   `var editor = await (_actingAuthorship?.ResolveEditorAsync(actorId,
   HelperScope.HelperActionId.<Action>, doc.Id) ?? Task.FromResult(actorId)).ConfigureAwait(false);`
   Use `post` for events and announcements (GD1: `post` covers posts, events,
   announcements, projects, boards and to-dos) and `comment` for the
   announcement comment. Both services **already hold the optional
   `IActingAuthorship` seam** (the create lanes resolve the pair through it —
   `EventService.cs:99`, `AnnouncementService.cs:87`); reuse that field, add
   no new constructor parameter.
2. Keep the comparison inline in the method body:
   `string.Equals(doc.AuthorId, editor, StringComparison.Ordinal)` — the
   private `IsAuthorAsync` wrappers in these files must not survive this unit
   if they are author-only identity copies; delete the wrapper only when every
   call site in that file has been converted (grep before and after).
3. Leave read/visibility lanes (the `IsAuthorAsync` uses that gate *reads*,
   e.g. `EventService.cs:392`, `AnnouncementService.cs:268` — decide per
   site whether the read wants the editor or the actor; a read lane that
   answers "may the helper see what the managed person wrote" needs the
   editor too, but do not widen scope beyond the plan row).
4. Do not touch `InventoryService` / `ProjectsStore` wrappers — those are
   G07e.

## Tests — write first, see them failing

1. Acting helper with a live `post` grant edits (and deletes/cancels where a
   lane exists) the managed account's event and announcement; assert one
   Allow `delegation.edit` row per change, with actor = helper, effective
   principal = managed account, and target = item id.
2. A grant narrowed to `read` refuses the acting edit and writes exactly one
   `delegation.resolve` Deny row.
3. Comment edit under a `comment` grant resolves the editor (or reports that
   no comment-edit lane exists in these files — invent nothing; the
   `AnnouncementService.Comments.cs` site at ~230 is the candidate).

## Rules

- One commit, ≤ ~5 files plus tests; gates unchanged (`pwsh tools/check.ps1 -Fast`)
  — the web/docs/code failures are pre-existing on `a4cc5bea`; prove any *new*
  red pre-existing on `19b31b0f` and record its first-red commit.
- Keep the comparison inline. A `// TODO ❓` is asked, not decided.
- Core tests: `dotnet exec tests/Kumunita.Core.Tests/bin/Debug/net10.0/Kumunita.Core.Tests.dll -class "…"`.

**Commit message:** `feat(events,announcements): G07d — event/announcement edit/cancel/delete resolves the editor (GD1)`

## Stop and report

Report the changed sites, test results, gate results, commit hash, and open
questions. **Do not start G07e or any later unit.**
