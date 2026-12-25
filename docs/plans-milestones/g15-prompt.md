---
id: g15-prompt
title: "Prompt: IMPROVE-SOCIETY round 4 — G15, close verification and code-ratchet debt"
tier: living
kind: plan
status: proposed
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society-g-remediation.md
  - docs/adr/0308-managed-accounts-and-helpers.md
  - docs/philosophy/in-code.md
  - docs/dev/testing-and-ci.md
  - docs/archive/lanes/improve-society/improve-society-handoff-notes.md
lane: improve-society
updated: 2026-12-25
---

> **Abstract:** copy-ready prompt for the next clean-slate agent. G12–G14
> landed: render and write resolution are separated, in-scope helpers can
> edit through the UI with exactly one `delegation.edit` Allow row, and the
> **G08 scheduled reminder** is fixed (one opt-in line) and proven to reach
> the helper's Mailpit mailbox on a running instance. What remains in round 4
> is **G15 — the verification and code-ratchet debt**: the fast loop still has
> four failing steps (`web`, `docs`, `code`, `devx`) that are carried reds,
> and the known/new annotation, the code-size and boundary-edge growth, and
> the rendered-HTML evidence for the no-id/no-label behaviour all need to be
> closed. This prompt implements **G15 only**. **G16 (the close docs +
> re-cold-read) is a separate clean-slate prompt** — do not improvise it.
> **Who is it for:** the agent starting the G15 unit.
> **When to read the rest:** the whole file is short — read it, then the
> "Read first" list.

# IMPROVE-SOCIETY round 4 — G15: the loop must have no unexplained red, and the ratchet must be clean or explicitly excused

You are working in the Kumunita repository (`.NET 10`; Marten + Wolverine;
server-rendered Razor). Start from `development`; **note the commit you start
from** in the commit body (G14 closed at `2c0b5490`, plans at `9bd3a14e`).
The governing lens is
[`docs/philosophy/in-code.md`](../philosophy/in-code.md): the ratchet only
goes down, and a red must be **explained** (first-red + owner) or **fixed** —
never silently rebaselined.

The plan is
[`plan-improve-society-g-remediation.md`](plan-improve-society-g-remediation.md)
(§ G15). This prompt implements **G15 only**. **G16 is out of scope.**

> **Decision caveat.** A carried red is **not** a defect you may hide. Proving
> it pre-existing (against the baseline + `tools/known-reds.json`) is a
> *different* outcome from fixing it, and the close requires the distinction
> to be recorded. If fixing a red means changing a ceiling or a shipped
> behaviour, **stop and surface it** (the split/contract process or an ADR
> reason), do not quietly raise the bar.

## The gap (why this unit exists)

G14 closed the reminder seam but explicitly left the debt to G15. At the G14
starting commit (`c2e6b35c`) — and still now — `pwsh tools/check.ps1 -Fast`
fails on **four steps, all carried**:

- **`web` / `core`** — the known-red test suites (the `tools/known-reds.json`
  ledger lists their first-red commits + owner lane).
- **`code`** — the size/boundary ratchet at ~93 violations, including the
  pre-existing `EventReminderService.SendRemindersAsync` line-ceiling
  (151 > 80) and cyclomatic (41 > 15) drift.
- **`docs` / `devx`** — `code-map` is stale (regenerate it) and the
  `lane-codes-ratchet` reads **12240 vs a floor of 12231** (shrink-only) —
  red at the G14 start, i.e. drift accumulated since the 12231 baseline was
  set.

The known/new annotation that prints "new" for any failing id not in the
ledger needs to be **reliable for every reported failure shape**, and the
no-id/no-label erasure behaviour is currently pinned by **source-only**
view-model tests, not rendered-HTML evidence. G15 closes these without a
silent rebaseline.

## Read first (only these, plus the plan's G15 + the philosophy file)

- `tools/check.ps1` and `tools/known-reds.json` — how the fast loop reports
  and annotates reds, and what is already claimed as carried. Reproduce the
  current `pwsh tools/check.ps1 -Fast` output **before** changing anything,
  and record it.
- The ratchet definitions: `tools/code/code-check.ps1` (the code-size /
  boundary-edge ceilings), `tools/devx/devx-check.ps1` +
  `tools/devx/devx-baseline.json` (the `lane-codes-ratchet` floor and the
  `code-map` freshness rule), and the comment rule in
  [`docs/philosophy/in-code.md`](../philosophy/in-code.md) (§ the ratchet /
  the split / the comment).
- The G09a/G09b no-id / no-"via"-label tests (grep `ViaHelperLabel`, `Byline`,
  `ActedById` under `tests/`) — the source-only pins that G15 item 4 must
  back with rendered-HTML evidence.
- The G14 handoff entry (the
  [`improve-society-handoff-notes.md`](../archive/lanes/improve-society/improve-society-handoff-notes.md)
  § The G14 round) — the carried-reds ledger and the out-of-scope findings
  G14 recorded for G15 to own.

## The contract to land (G15)

1. **Every red explained or fixed.** Compare the live gate output against the
   recorded baseline and `tools/known-reds.json`. **Fix** any
   lane-introduced regression. For anything you classify as carried, **prove
   the first-red** (pickaxe the introducing commit; verify against a baseline
   worktree run) and confirm it has a `firstRed` + `ownerLane` entry — do not
   just assume it. A red that has no verifiable first-red and no owner is
   **not** done.
2. **The annotation is trustworthy.** Make the known/new annotation reliable
   for **every** reported failure shape (web, core, code, docs, devx — not
   only the suite-based ones). Prove it: deliberately break a test so a *new*
   red appears and is labelled "new", confirm the message names it, then
   revert the breakage. Record the evidence.
3. **The ratchet is clean or explicitly excused.** Address the code-size and
   boundary-edge growth (e.g. the `SendRemindersAsync` ceiling/CC drift, the
  `lane-codes-ratchet` floor drift) **without silently rebaselining**: either
   split the code through the repository's split/contract process, or record
   an explicit ADR reason for the exception. Regenerate the code map so the
   `docs` step is fresh.
4. **The no-id / no-label claim is real HTML.** Replace or supplement the
   G09a source-only label pins with rendered-HTML evidence: the erased
   helper's post renders with its text kept, `ActedById` tombstoned, and
   **neither a raw id nor a "via" label in the actual HTML**. Keep the
   view-model tests for affordance posture, but do **not** present them as
   rendered-page verification.

## Implement (evidence first)

1. **Snapshot the baseline.** Run `pwsh tools/check.ps1 -Fast` (and the full
   `pwsh tools/check.ps1`) at the starting commit; save the per-step failure
   list. This is your before-state.
2. **Classify each red.** For every reported failure: is it (a) a
   lane-introduced regression — fix it; or (b) a carried red — prove its
   first-red and owner. No red leaves the loop "unexplained".
3. **Close the annotation gap** (item 2) with the deliberate-breakage
   experiment, on each failure shape.
4. **Close the ratchet** (item 3) by split/contract or an ADR-reasoned
   exception, then regenerate the code map.
5. **Prove the rendered HTML** (item 4) against a running instance, not a
   view-model.

## Scope guard

- **In:** the gate/annotation tooling (`tools/check.ps1`, the ratchet
  definitions), `tools/known-reds.json` (first-red/owner entries), the
  code-size/boundary splits or their ADR-excuse, the code-map regeneration,
  and the rendered-HTML evidence for the no-id/no-label behaviour.
- **Out (do not do in this unit):** G16 (the close docs, ADR 0308 update,
  `WhatsNew`/`Milestones` close flips, the re-cold-read), any **silent**
  rebaseline (a rebaseline needs a split or an ADR reason, recorded), and any
  `// TODO ❓` the owner must answer.

## Done when

- The fast loop has **no unexplained or unannotated red**: every known red has
  a verifiable first-red/owner entry, and any red you fixed is no longer red.
- The known/new annotation is proven reliable (the deliberate-breakage
  experiment shows a new red labelled "new", across the failure shapes).
- The ratchet is **clean or carries an explicit, documented exception**
  (split or ADR reason), and the code map is fresh.
- The no-id / no-label behaviour is verified against **actual rendered HTML**,
  not only source-level view-model pins.
- `dotnet build Kumunita.slnx -c Debug` succeeds; `pwsh tools/check.ps1 -Fast`
  is cleaner than the starting commit or fully explains every remaining red;
  run the full `pwsh tools/check.ps1` before claiming the close is unblocked.

No step in this prompt authorizes a silent rebaseline, a skipped known red,
or a shipped claim before G16's integrated cold read.
