---
id: g16-prompt
title: "Prompt: IMPROVE-SOCIETY round 4 — G16, the close documentation and the re-cold-read"
tier: archive
kind: plan
status: done
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-g-remediation.md
  - docs/adr/0308-managed-accounts-and-helpers.md
  - docs/philosophy/in-code.md
  - docs/dev/testing-and-ci.md
  - docs/archive/lanes/improve-society/improve-society-handoff-notes.md
lane: improve-society
updated: 2026-12-25
---

> **Abstract:** copy-ready prompt for the next clean-slate agent. G12–G15
> landed: render and write resolution are separated, in-scope helpers can edit
> through the UI with exactly one `delegation.edit` Allow row, the **G08
> scheduled reminder** fires and is proven to reach the helper's Mailpit mailbox
> on a running instance, and the verification debt is closed — the fast loop has
> **no unexplained or unannotated red**, the known/new annotation is proven
> reliable, the ratchet is clean or carries an explicit documented `adr:` reason
> (code `devx` PASSES), and the no-id/no-`via`-label contract is pinned by
> **rendered-HTML** tests, not source pins alone. What remains is **G16 — the
> close documentation and the re-cold-read**: bring the ADR, the plan's status,
> and the handoff into agreement with what shipped, do the normal close flip if
> the work ships, and repeat the live cold read. **This is the last unit of
> round 4.** **Who is it for:** the agent starting the G16 unit.
> **When to read the rest:** the whole file is short — read it, then the
> "Read first" list.

# IMPROVE-SOCIETY round 4 — G16: docs and code must agree, the close flip only if shipped, and the cold read must pass or be honestly held

You are working in the Kumunita repository (`.NET 10`; Marten + Wolverine;
server-rendered Razor). Start from `development`; **note the commit you start
from** in the commit body (G15 closed at `019bd62f`; the round-4 plan and the
G12–G15 prompts are at `9bd3a14e` / `cb6ca6a4`). The governing lens is
[`docs/philosophy/in-code.md`](../../../philosophy/in-code.md): this is a close unit,
so the rule that governs it is **the close is a record of what is true, not a
claim** — docs and code must agree, the flip happens only if the work ships, and
the cold read must pass or be honestly held with a named owner.

The plan is
[`plan-improve-society-g-remediation.md`](plan-improve-society-g-remediation.md)
(§ G16). This prompt implements **G16 only** — the final unit of round 4.

> **Decision caveat.** G16 records the close; it does not open new scope. If the
> re-cold-read or the doc reconciliation surfaces a **real defect** (a broken
> seam, a missing audit row, a rendered label where there should be none), do
> **not** paper over it in the docs and do **not** start a new lane — stop,
> surface it, and name the owner. A held close with a named owner and next
> action is a legitimate outcome; a shipped claim that the cold read has not
> earned is not.

## The gap (why this unit exists)

G12–G15 delivered the behaviour and closed the verification debt, but the
documentation does not yet agree with it. Concretely, still open at the G16
start:

- **ADR 0308 is not reconciled with the delivered behaviour.** It records the
  accepted D1–D5 outcomes, but the round-4 remediation (G12–G15) changed how
  render resolution, write resolution, and the reminder tick actually behave;
  the ADR also carries a **stale related link** to the archived fix-round plan
  that the live round-4 plan has superseded. Its `related:` list still points at
  `plan-improve-society-fix.md` / `plan-improve-society-g.md`.
- **The round-4 plan's status, scope wording (including the inventory), and
  Definition of DoD have not been reconciled with what shipped.** G16 records
  the outcome against the delivered behaviour.
- **The close flip has not been done.** `WhatsNew.cs` (the version history, ADR
  [0110](../../../adr/0110-platform-versioning-and-whats-new.md), pinned by
  `WhatsNewTests.cs`) and `Milestones.cs` (the canonical home-page roadmap,
  pinned by `MilestonesTests.cs`) do not yet carry this lane's shipped version;
  the status/architecture notes and the ADR index may need the named-lane
  updates. The flip is conditional on the work actually shipping.
- **The live cold read has not been repeated against the delivered round-4
  code.** The G99 cold read (the live-instance walk, recorded in the handoff at
  the F99/G99 entries) predates the G12–G15 remediation and must be repeated.

## Read first (only these, plus the plan's G16 + the philosophy file)

- `docs/adr/0308-managed-accounts-and-helpers.md` — the decisions D1–D5 (and the
  D8/D9/GD1 extensions) it records; where the round-4 changes land against them,
  and the stale `related:` link to fix.
- `docs/archive/lanes/improve-society/plan-improve-society-g-remediation.md` — the G16 unit,
  the verification matrix, and the close review / Definition of DoD this unit
  must satisfy.
- `src/Kumunita.Web/WhatsNew.cs` and `src/Kumunita.Web/Milestones.cs` — the
  close-flip surfaces (the version history head and the canonical roadmap), and
  their pin tests `WhatsNewTests.cs` / `MilestonesTests.cs`.
- The **G15 handoff entry** (the
  [`improve-society-handoff-notes.md`](improve-society-handoff-notes.md)
  § The G15 round) — the delivered behaviour and the two `adr:` ratchet
  exceptions G15 recorded, so the close records evidence, not implementation
  claims.
- The **G99 cold read** (the same handoff, § The G99 cold read) — the
  live-instance walk G16 must repeat: the seam scenarios and the findings it
  held.

## The contract to land (G16)

1. **Reconcile ADR 0308 with the accepted D1–D5 outcomes.** Make the ADR state
   what the code now does after the G12–G15 remediation, and fix its stale
   `related:` link to the archived fix-round plan (it should point at the live
   round-4 plan, not the superseded fix-round plan).
2. **Reconcile the round-4 plan.** Bring its status, scope wording (including
   the inventory), and Definition of DoD into agreement with the delivered
   behaviour. Update the handoff with **evidence** (what the gates show, what
   the cold read observed), not implementation claims.
3. **The close flip — if and only if the work ships.** Perform the normal
   close: the version history and its head-pin (`WhatsNew.cs` + `Milestones.cs`
   and their pin tests), the status/architecture notes, the ADR index, and any
   required named-lane / README updates. **Leave milestone order unchanged for a
   named lane** (no renumber). If the work does not ship, the flip does not
   happen — record that honestly instead.
4. **Repeat the G99 live cold read** against the delivered code: in-scope
   edit/delete and their audit rows; narrowed-grant refusal; reminder delivery;
   the erasure/no-`via`-label behaviour; and the fix-round regression journeys.

## Implement (evidence first)

1. **Read the delivered state.** The G15 handoff entry, the round-4 plan, and
   ADR 0308, in that order. Note exactly where docs and code disagree.
2. **Reconcile the ADR and the plan** (items 1–2), recording evidence.
3. **Do the close flip** (item 3) only if the work ships; run the pin tests
   (`WhatsNewTests`, `MilestonesTests`) so the new version/roadmap order is
   green.
4. **Repeat the cold read** (item 4) on a running instance, scenario by
   scenario against the plan's verification matrix.
5. **Run the gates** before claiming the close: `dotnet build Kumunita.slnx
   -c Debug` succeeds, and the full `pwsh tools/check.ps1` (not just `-Fast`)
   is run and the remaining reds are the known/annotated set G15 established.

## Scope guard

- **In:** the close documentation (ADR 0308, the round-4 plan's status/scope/DoD,
  the handoff evidence), the conditional close flip (`WhatsNew.cs`,
  `Milestones.cs`, their pin tests, status/architecture notes, the ADR index,
  named-lane / README updates), and the re-cold-read evidence.
- **Out (do not do in this unit):** any new functional scope (this is a close
  unit, not a feature unit); any new lane (a real defect is surfaced and named,
  not opened here); a close flip that claims a shipped state the cold read has
  not earned; and a renumbering of the milestone order for a named lane.

## Done when

- Docs and code agree: ADR 0308 records the accepted D1–D5 outcomes and its
  related links are correct; the round-4 plan's status, scope (including
  inventory), and DoD match the delivered behaviour.
- The close flip is complete **only if shipped** (version history + head-pin,
  status/architecture, ADR index, named-lane/README), and the pin tests pass;
  or the close is honestly held with a named owner and next action.
- The final cold read **passes**, or is honestly held with a named owner and
  next action — recorded in the handoff as evidence, not a claim.
- `dotnet build Kumunita.slnx -c Debug` succeeds; the full
  `pwsh tools/check.ps1` has been run and the remaining reds are the
  known/annotated set G15 established (no new, unexplained red).
- The three philosophy tests are recorded (closed-loop? handoff? part-vs-whole?),
  and the close names at least one FACES face strengthened (expected:
  **Coherent**, **Stable**, or **Adaptive**) and one consumed.

No step in this prompt authorizes a silent rebaseline, a skipped known red, a
close flip that outruns the cold read, or a shipped claim before the integrated
cold read.
