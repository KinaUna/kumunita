---
id: start-improve-society-g-prompt-g11
title: "Prompt: IMPROVE-SOCIETY round 3 — next unit (G11)"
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
> G10 (`294daa14`); implement **G11 only** — move the known-red list from
> agent memory into `tools/known-reds.json` (R5) and make `tools/check.ps1`
> flag any red not in the ledger as "new". Stop after G11.

# Start prompt — IMPROVE-SOCIETY round 3, next unit (G11)

Start from `development` at `294daa14` (the G10 commit — the nine
`ResolveActedByIdFallback` fallbacks deleted, `IActingAuthorship` a required
ctor argument in the nine services) and record that commit in the commit
body. The round is measured from `19b31b0f`. G07a–G10 are done: the seam
(`6fc1b809`), posts/replies (`a4cc5bea`), group posts (`344224bb`), events +
announcements (`7494ec65`), projects family (`73fc9c97`), Web batch 1
(`773c7e82`), Web batch 2 (`31a7d873`), event reminders to helpers
(`d44a32e6`), the via-label's no-fallback contract (`2585b170`), erasure
pseudonymizing `ActedById` (`8fa19be4`), the fallback deletion (`294daa14`).
The pattern is established — do not re-derive it.

Read the plan's **the G11 row and Rules**, then only these files:

- `docs/archive/lanes/improve-society/plan-improve-society-g.md` — the G11 row + rules
  (incl. the "pre-existing must be proved" rule).
- `tools/check.ps1` — the gate loop whose output you will extend.
- The handoff note's "Known reds" section
  (`docs/archive/lanes/improve-society/improve-society-handoff-notes.md`) —
  the list being moved into the repo.
- The current red set on `development` — run `pwsh tools/check.ps1 -Fast`
  first and record what actually fails today (do not assume the memory list
  is current; it has mislabelled lane regressions twice — that is the R5
  finding).

## The unit (G11 — known reds in the repo)

1. Create `tools/known-reds.json`: every known red with **test id,
   first-red commit, owner lane**. Seed it by running the reds on
   `19b31b0f` (baseline-worktree trick: `git worktree add /tmp/...
   19b31b0f`, run the same gate, diff) — each entry's first-red commit is
   the commit where it first went red, proved, not assumed.
2. Extend `tools/check.ps1` to read the ledger and print any red **not** in
   it as **"new"**. Keep the gate's existing exit semantics unchanged —
   the ledger annotates output, it does not gate (that is G99's call).
3. Do not touch anything else — G99 (the cold read) is not this unit.

## Tests — write first, see them failing

- A deliberately broken (or filtered-in fake) test shows as "new" in the
  gate output — that is the row's done-when; prove it, then revert the
  breakage.
- Every ledger entry carries a first-red commit that resolves (`git log` /
  `git show` it); an entry without one is a plan question, not a guess.

## Rules

- One commit, ≤ ~5 files plus tests; gates unchanged
  (`pwsh tools/check.ps1 -Fast`) — the web/docs/code/devx failures are
  pre-existing; prove any *new* red pre-existing on `294daa14` (same
  worktree trick) and record its first-red commit. Report, don't rebaseline.
- A `// TODO ❓` is asked, not decided.
- **Lane-code ratchet:** new code comments cite the ADR number (ADR 0308),
  never a raw unit code — the devx `lane-codes-ratchet` gate is shrink-only.

**Commit message:** `refactor(tools): G11 — the known-red ledger lands in the repo (R5)`

## Stop and report

Report the changed files, test results, gate results, commit hash, and
open questions. **Do not start G99 or any later unit.**