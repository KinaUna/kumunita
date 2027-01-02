---
id: a16-ledger-prune-prompt
title: "A16 — prune the known-reds ledger to proved-green entries"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md
  - docs/dev/testing-and-ci.md
lane: audit-2027-01-02
updated: 2027-01-02
---

> **Abstract:** cold-start prompt for unit A16 — remove from
> `tools/known-reds.json` only the test ids proved green by the units
> that fixed them, and the gate shapes now passing. **Who is it for:**
> a clean-slate agent with a ~50K-token window. **When to read the
> rest:** you are dispatched A16 only, after A01–A15 have landed.

# A16 — ledger prune

You are picking up unit **A16** of the audit-remediation lane in
`/home/agent/projects/kumunita`, on branch `development`, measured from
`eb1d8b1e`. This unit runs **after A01–A15**. The contract is
[`plan-audit-remediation.md`](plan-audit-remediation.md) — read its
§Rules and **Decision R7** first.

**Read first, in order:**

1. `AGENTS.md` (repo root).
2. `docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md` (§Rules, R7).
3. `tools/known-reds.json` — the whole file (8 `reds` entries + the
   `stepShapes` sections for `docs` and `code`).
4. `tools/check.ps1` — how the ledger is consumed (the `[known]`/`[new]`
   annotation logic, so you edit the right fields).

## Ground truth (verified 2027-01-02)

- The ledger's 8 `reds` entries are the 9 failing test runs (the two
  `EmbeddedResourceParityTests` entries cover de/fr/da parameterizations;
  the `SentryBreadcrumbPiiTests` entry is a flake watch that was green
  in 4/4 isolated runs at `f5ba1adf`).
- A01/A02 fixed the 5 core entries' root causes; A03/A04 fixed the 2
  web entries. The `SentryBreadcrumbPiiTests` entry is **not** fixed by
  any unit in this lane — remove it only if your own focused run proves
  it green, and record the run; otherwise leave it.
- The `stepShapes` `docs` and `code` sections describe gate failure
  *categories*, not individual tests. Remove a shape only when the
  corresponding gate step is green in your own full-loop run. Keep any
  shape whose gate still fails.

## What to do

1. Run `pwsh tools/check.ps1` once, fully. Record which `[known]`
   lines still appear and which are gone.
2. Remove from `reds` only entries whose test id did **not** appear as
   `[known]` (or `[FAIL]`) in that run. For each removal, update the
   file's top-level `comment` to record the prune date and the units
   that fixed them. Never remove an entry on faith — if the run did not
   cover the id, run the focused suite first.
3. Prune `stepShapes` entries only for gate steps that passed in the
   same full-loop run. Keep the `comment` explaining the shape
   semantics.
4. If any `[new]` failure appears, stop and report — do not edit the
   ledger to hide it.

## Exit gate (run exactly this, in order)

```bash
pwsh tools/check.ps1
```

The loop must show no `[new]` lines, and every `[known]` line must
correspond to a ledger entry that still exists. Also run
`python3 tools/society/society-measure.py --check` and
`python3 tools/ux/ux-measure.py --check`; record both exit codes in the
commit message.

## Commit

One commit, only `tools/known-reds.json`:

```
chore: prune the known-reds ledger to ids still red after the audit-remediation fixes — …
```

When done, hand back. (A99 then verifies the lane as a whole.)
