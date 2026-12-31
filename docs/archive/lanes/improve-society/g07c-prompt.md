---
id: g07c-prompt
title: "Prompt: IMPROVE-SOCIETY round 3 — group-post edit/delete (G07c)"
tier: archive
kind: plan
status: done
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-g.md
  - docs/archive/lanes/improve-society/g07b-prompt.md
  - docs/adr/0308-managed-accounts-and-helpers.md
lane: improve-society
updated: 2026-12-22
---

> **Abstract:** copy-ready prompt for the next clean-slate agent. Start after
> G07b (`a4cc5bea`); implement **G07c only** in the group-post lane. Resolve
> the editor through the G07a seam, keep each author comparison inline, add
> seam-crossing tests, and stop.

# G07c — group-post edit/delete

Start from `development` at `a4cc5bea` (or the actual current G07b baseline)
and record that commit in the commit body. The round is measured from
`19b31b0f`.

Read the plan's **GD1/GD2, G07c row, and Rules**, then only these files:

- `src/Kumunita.Core/Authorization/IActingAuthorship.cs` and `ActingAuthorship.cs`.
- `src/Kumunita.Core/Posts/GroupPostService.cs`.
- `tests/Kumunita.Core.Tests/Posts/GroupPostServiceTests.cs` and
  `ActedByIdWriteLaneTests.cs` for the test harness and audit assertions.
- The “Round-3 consequences” section of `docs/adr/0308-managed-accounts-and-helpers.md`.

## The unit

At each author-only **group-post edit/delete** site in `GroupPostService`:

1. Resolve the editor with `ResolveEditorAsync(actorId, actionId, targetId, ct)`;
   use `post` for group posts. Use `reply` only for a group-reply lane that
   actually exists in this service.
2. Keep the comparison inline in the method body:
   `string.Equals(doc.AuthorId, editor, StringComparison.Ordinal)`.
3. Leave create/read/moderator lanes, `ResolveActedByIdFallback`, and the shared
   `PostService` reply lanes alone. Shared reply edit/delete was migrated in
   G07b; do not duplicate it or invent missing delete methods.
4. Delete only a wrapper orphaned in this file; do not change other services.

## Tests — write first, see them failing

1. Acting helper with a live `post` grant edits and deletes the managed account's
   group post; assert one Allow `delegation.edit` row per change, with actor =
   helper, effective principal = managed account, and target = item id.
2. A grant narrowed to `read` refuses the edit and writes exactly one
   `delegation.resolve` Deny row.
3. Not acting, the helper edits their own group post with no `delegation.edit`
   row.

Add a group-reply test only if such a lane is present; otherwise report that
shared replies are already covered by G07b.

## Rules

- One commit, ≤ ~5 files plus tests; gates unchanged (`pwsh tools/check.ps1 -Fast`).
- Keep the comparison inline. A `// TODO ❓` is asked, not decided.
- Prove any new red pre-existing on `19b31b0f` and record its first-red commit.
- Core tests: `dotnet exec tests/Kumunita.Core.Tests/bin/Debug/net10.0/Kumunita.Core.Tests.dll -class "…"`.

**Commit message:** `feat(posts): G07c — group-post edit/delete resolves the editor (GD1)`

## Stop and report

Report the changed sites, test results, gate results, commit hash, and open
questions. **Do not start G07d or any later unit.**
