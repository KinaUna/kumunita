---
id: start-improve-society-g-prompt-g10
title: "Prompt: IMPROVE-SOCIETY round 3 — next unit (G10)"
tier: archive
kind: plan
status: done
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-g.md
  - docs/adr/0308-managed-accounts-and-helpers.md
lane: improve-society
updated: 2026-12-24
---

> **Abstract:** copy-ready prompt for the next clean-slate agent. Start after
> G09b (`8fa19be4`); implement **G10 only** — delete the nine dead
> `ResolveActedByIdFallback` fallbacks (R4): make `IActingAuthorship` a
> required constructor argument in the nine services. Stop after G10.

# Start prompt — IMPROVE-SOCIETY round 3, next unit (G10)

Start from `development` at `8fa19be4` (the G09b commit on top of the
prompt-docs commit `55912ce1`, which sits on the G09a commit `2585b170`) and
record that commit in the commit body. The round is measured from `19b31b0f`.
G07a–G09b are done: the seam (`6fc1b809`), posts/replies (`a4cc5bea`), group
posts (`344224bb`), events + announcements (`7494ec65`), projects family
(`73fc9c97`), Web batch 1 (`773c7e82`), Web batch 2 (`31a7d873`), event
reminders to helpers (`d44a32e6`), the via-label's no-fallback contract
(`2585b170`), erasure pseudonymizing `ActedById` (`8fa19be4`). The pattern is
established — do not re-derive it.

Read the plan's **GD1, the G10 row, and Rules**, then only these files:

- `docs/archive/lanes/improve-society/plan-improve-society-g.md` — the plan row + rules.
- `grep -rn ResolveActedByIdFallback src` — every fallback site to delete.
  The plan row says nine; the F02 count finding recorded **9 definition
  sites in 9 files** (PostService, GroupPostService, AnnouncementService
  partial, EventService, EventRsvpGuardianService, InventoryService,
  MessagingService, GroupMessagingService, ProjectsStore) — verify against
  the current tree; do not assume the count.
- One of the landed fallback services (e.g.
  `src/Kumunita.Core/Posts/PostService.cs`) — the shape to replicate across
  the family: the optional `IActingAuthorship?` ctor param, the
  `ResolveActedByIdFallback` private, and the "seam is null" branches.
- The G07b–G07e commits (`a4cc5bea`, `344224bb`, `7494ec65`, `73fc9c97`)
  — the write-lane shape each service already has; do not re-derive it.

## The unit (G10 — delete the nine fallbacks)

1. Make `IActingAuthorship` a **required** constructor argument in the nine
  services that still carry the no-seam posture; delete each
  `ResolveActedByIdFallback` and the "seam is null" branches. The seam
  (`IActingAuthorship` / `ActingAuthorship`) already exists and is DI-
  registered — only the per-service fallback copies go.
2. Update the test constructions that pass `null` for the seam (the write-
  lane test harnesses construct services directly — they must supply a real
  `ActingAuthorship` now; the `ActedByIdWriteLaneTests*` files are the
  precedent). If the change exceeds ~5 files, split **by service family**
  (posts/replies, group posts, events/announcements, projects family,
  messaging) — still one commit if it stays coherent.
3. Do not touch anything else — G11 (the known-red ledger) and G99 (the cold
  read) are not this unit. The `ActedById` write lanes' behaviour is
  unchanged: a resolved pair is recorded exactly as today.

## Tests — write first, see them failing

- After the ctor change, every service's acting-as write lane still records
  the FD2 pair (`AuthorId` = the managed account, `ActedById` = the helper)
  — the existing `ActedByIdWriteLaneTests*` suites are the proof; they must
  stay green, and a service whose seam was previously null-tested now refuses
  to construct without one (or the test supplies the seam — follow whichever
  the plan row's "tests green" implies).
- A grep pin: `ResolveActedByIdFallback` finds **zero** hits in `src` (the
  plan row's done-when). Add the pin as a structural source test in the
  house idiom if the harness allows it; otherwise record the grep in the
  commit body.

## Rules

- One commit, ≤ ~5 files plus tests; gates unchanged
  (`pwsh tools/check.ps1 -Fast`) — the web/docs/code/devx failures are
  pre-existing; prove any *new* red pre-existing on `8fa19be4`
  (baseline-worktree trick: `git worktree add /tmp/... 8fa19be4`, run the
  same gate, diff) and record its first-red commit. The code gate's
  controller line-count growth and the boundary-violation set are known,
  pre-existing shapes — report, don't rebaseline.
- A `// TODO ❓` is asked, not decided.
- Core tests run against Postgres via the existing fixture; the reflection
  coverage test (`ActedByIdCoverageTests`, added by G09b) needs no database
  and must stay green.
- **Lane-code ratchet:** new code comments cite the ADR number (ADR 0308),
  never a raw unit code — the devx `lane-codes-ratchet` gate is
  shrink-only.

**Commit message:** `refactor(identity): G10 — delete the nine ActedById fallbacks (R4)`

## Stop and report

Report the changed files, test results, gate results, commit hash, and
open questions. **Do not start G11 or any later unit.**