---
id: start-improve-society-g-prompt-g09b
title: "Prompt: IMPROVE-SOCIETY round 3 — next unit (G09b)"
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
> G09a (`2585b170`); implement **G09b only** — erasure pseudonymizes
> `ActedById` (GD4). Stop after G09b.

# Start prompt — IMPROVE-SOCIETY round 3, next unit (G09b)

Start from `development` at `2585b170` (the G09a commit on top of the
prompt-docs commit `91e8605a`, which sits on the G08 close `d44a32e6`) and
record that commit in the commit body. The round is measured from `19b31b0f`.
G07a–G09a are done: the seam (`6fc1b809`), posts/replies (`a4cc5bea`), group
posts (`344224bb`), events + announcements (`7494ec65`), projects family
(`73fc9c97`), Web batch 1 (`773c7e82`), Web batch 2 (`31a7d873`), event
reminders to helpers (`d44a32e6`), the via-label's no-fallback contract
(`2585b170`). The pattern is established — do not re-derive it.

Read the plan's **GD4, GD5, the G09b row, and Rules**, then only these files:

- `docs/archive/lanes/improve-society/plan-improve-society-g.md` — the plan row + rules.
- `src/Kumunita.Core/Identity/IdentityService.AccountOps.cs` — the erasure
  path (`DeleteAccountAsync`, ~300-380): the field-level pass goes beside
  `PseudonymizeAuditRowsAsync`.
- `grep -rln "ActedById" src/Kumunita.Core --include=*.cs` — every Core doc
  type that carries the marker; the pass must cover each one, and the new
  reflection test fails if a new Core type gains `ActedById` without being
  covered.
- The G09a commit `2585b170` (`git show 2585b170`) — the label half of GD4
  is already landed: no profile means no label. G09b is the storage half.

## The unit (G09b — erasure pseudonymizes `ActedById`)

1. A field-level pass in `DeleteAccountAsync`, beside
   `PseudonymizeAuditRowsAsync` and **outside** the per-row `HandledTypes`
   registry, rewrites `ActedById == erased` to the erasure tombstone on every
   doc type that carries it.
2. A reflection test pins that every `ActedById` property in Core is covered
   by the pass — it fails if a new Core type gains `ActedById` without being
   added to the pass.
3. The approver fields on the consent and data-request records
   (`ManagedAccountRequest`'s approving admin, `ManagedDataRequest.DecidedById`)
   are **not** touched (GD5 — decided by Per, 2026-12-22: they stay as audit
   retention, consistent with FD7; only the requester is pseudonymized).
4. Do not touch anything else — G10, G11, G99 and the label gate are not this
   unit. G09a's `ViaHelperLabel.IsViaHelper` gate stays untouched.

## Tests — write first, see them failing

- Erase a helper → the post written as the managed account keeps its text,
  its `ActedById` is the erasure tombstone, and the label renders nothing
  (no profile resolves for a tombstoned id).
- The reflection coverage test fails when a Core type carries `ActedById`
  without being in the pass's coverage (prove by pinning the current set).

## Rules

- One commit, ≤ ~5 files plus tests; gates unchanged
  (`pwsh tools/check.ps1 -Fast`) — the web/docs/code/devx failures are
  pre-existing; prove any *new* red pre-existing on `2585b170`
  (baseline-worktree trick: `git worktree add /tmp/... 2585b170`, run the
  same gate, diff) and record its first-red commit. The code gate's
  controller line-count growth and the boundary-violation set are known,
  pre-existing shapes — report, don't rebaseline.
- A `// TODO ❓` is asked, not decided.
- Core tests run against Postgres via the existing fixture; the reflection
  coverage test needs no database.

**Commit message:** `feat(identity): G09b — erasure pseudonymizes ActedById (GD4)`

## Stop and report

Report the changed files, test results, gate results, commit hash, and
open questions. **Do not start G10 or any later unit.**