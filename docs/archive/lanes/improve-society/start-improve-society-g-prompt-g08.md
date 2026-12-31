---
id: start-improve-society-g-prompt-g08
title: "Prompt: IMPROVE-SOCIETY round 3 — next unit (G08)"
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
> G07g (`31a7d873`); implement **G08 only** — the event-reminder unit (GD3):
> a managed account's reminders go to its **active helpers**, labelled
> "for {name}", instead of the `.invalid` address. Stop after G08.

# Start prompt — IMPROVE-SOCIETY round 3, next unit (G08)

Start from `development` at `31a7d873` (the G07g close) and record that
commit in the commit body. The round is measured from `19b31b0f`.
G07a–G07g are done: the seam (`6fc1b809`), posts/replies (`a4cc5bea`),
group posts (`344224bb`), events + announcements (`7494ec65`), projects
family (`73fc9c97`), Web batch 1 (`773c7e82`), Web batch 2 (`31a7d873`).
The **Core** seam pattern is established — do not re-derive it.

Read the plan's **GD3, the G08 row, and Rules**, then only these files:

- `docs/archive/lanes/improve-society/plan-improve-society-g.md` — the plan row + rules.
- `src/Kumunita.Core/Events/EventReminderService.cs` (~120-230) — the
  reminder staging lane to change.
- `src/Kumunita.Core/UserInfo/IUserInfoService.cs` — `GetActiveHelpersAsync`
  (the helper set the reminders go to; if it does not exist yet, that is a
  Core addition for this unit, pinned by its own test).
- The F12a/F12b "for {name}" label shape: `NotificationService.cs` + the
  `ActingAsController` / acting-as display lanes (GD3 follows FD6's copy
  shape — replicate, don't invent).
- A reminder test that crosses the seam, written first and seen failing:
  the G07d/G07e seam-test harness (`ActingAuthorshipTests.cs` or the
  `EventService` acting tests) is the idiom to replicate.

## The unit (G08 — event reminders reach the helper)

1. `EventReminderService` **skips `Profile.IsManaged` recipients** and, for
   each, stages **one reminder per active helper** (`GetActiveHelpersAsync`),
   labelled **"for {name}"** (the FD6 copy shape). The managed recipient
   itself is never mailed — no `.invalid` staging.
2. The no-double-send key carries **`:for:{helperId}`** so each helper's
   staging is independently idempotent (re-run stages nothing new).
3. Not-acting stays exactly as today: an unmanaged account's reminders are
   unchanged (the thin-token default, ADR 0308 D9).
4. Do not touch anything else — G09a and later are not this unit.

## Tests — write first, see them failing

- An event Ingrid RSVPed Going **via helper** → the reminder is staged to
  the **helper**, labelled "for {name}"; **none** to Ingrid's `.invalid`
  address.
- Re-run the staging → nothing new is staged (the `:for:{helperId}` key).
- Not acting → unchanged posture (no regression pin).

## Rules

- One commit, ≤ ~5 files plus tests; gates unchanged
  (`pwsh tools/check.ps1 -Fast`) — the web/docs/code/devx failures are
  pre-existing; prove any *new* red pre-existing on `31a7d873`
  (baseline-worktree trick: `git worktree add /tmp/... 31a7d873`, run the
  same gate, diff) and record its first-red commit. The code gate's
  controller line-count growth is a known, pre-existing shape — report,
  don't rebaseline.
- A `// TODO ❓` is asked, not decided.
- Core tests:
  `dotnet exec tests/Kumunita.Core.Tests/bin/Debug/net10.0/Kumunita.Core.Tests.dll -class "…"`
  (some classes need the flat namespace `Kumunita.Core.Tests.<Class>`).

**Commit message:** `feat(events): G08 — a managed account's reminders reach its helpers (GD3)`

## Stop and report

Report the changed services, test results, gate results, commit hash, and
open questions. **Do not start G09a or any later unit.**