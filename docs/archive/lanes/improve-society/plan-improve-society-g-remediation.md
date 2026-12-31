---
id: plan-improve-society-g-remediation
title: "Follow-up: IMPROVE-SOCIETY round 3 — restore the integrated managed-helper workflows"
tier: archive
kind: plan
status: done
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-g.md
  - docs/archive/lanes/improve-society/improve-society-handoff-notes.md
  - docs/adr/0308-managed-accounts-and-helpers.md
  - docs/philosophy/in-code.md
  - docs/dev/testing-and-ci.md
  - docs/dev/razor-verification.md
lane: improve-society
updated: 2026-12-30
---

> **Abstract:** the follow-up to round 3 after its held G99 cold read. The
> Core editor seam, reminder redirect and erasure work are present, but Web
> pre-gates still block acting edits, render-only resolution can write edit
> audit rows, and some verification and documentation claims do not match the
> running system. **Who is it for:** the developer or agent assigned the next
> remediation round. **When to read the rest:** before changing managed-helper
> authorization, reminder delivery, verification tooling or the close docs.

# Follow-up plan: restore the integrated managed-helper workflows

**Status:** shipped and closed at **G16 (2026-12-26)** — G12–G15 delivered the
behaviour and closed the verification debt, and the G16 re-cold-read (the live
in-scope edit/delete + its single `delegation.edit` Allow row, the event-edit
pre-gate, the not-acting control, and the render-writes-no-Allow-row invariant)
passed on a running instance. This plan does not supersede
[`plan-improve-society-g.md`](plan-improve-society-g.md).
The review baseline was `development` `d505af16`; G15 closed at `019bd62f` and
G16 started from there.

## Why this round exists

The original plan correctly targeted the seams between identity, delegation,
authorization, rendering, side effects and erasure. The remaining failures are
integration failures rather than a reason to rewrite those parts:

- `PostsController.Edit`, `GroupsController.EditGroupPost` and
  `EventController.EditGet`/`EditPost`/`Delete` still compare or check the raw
  actor before the service's editor seam can authorize the action.
- Detail/list rendering calls the same `ResolveEditorAsync` path used for
  writes, which appends a `delegation.edit` Allow row even though no edit
  occurred.
- The G08 reminder redirect has service-level coverage, but the real scheduled
  tick and Mailpit delivery remain unproven.
- `pwsh tools/check.ps1 -Fast` is red, and the code ratchet reports lane-related
  growth as well as carried failures. A red set cannot be called complete
  merely because selected entries appear in `tools/known-reds.json`.
- The G09a test is a structural source pin, not the requested rendered-HTML
  test; the plan and ADR also need a final parity pass.

The governing lens is [`in-code.md`](../../../philosophy/in-code.md): public contracts
are permanent integration cost, semantic seams need integration tests, audit is
a feedback loop, and a component's green tests do not prove the whole workflow.

## Decisions needed before implementation

| # | Decision | Proposed default | Status |
|---|---|---|---|
| D1 | How render-only editor resolution differs from write resolution | One shared, side-effect-free resolution path for affordances and Web pre-gates; preserve live-grant enforcement and the chosen denial posture, but never emit `delegation.edit` for a render or a refused edit | **accepted** (G16 close; ADR 0308 round-4 consequences — render writes no Allow row, proven by the G16 re-cold-read) |
| D2 | Who owns the successful edit's audit commit | The mutation's service owns exactly one `delegation.edit` Allow row with both ids; controller/render probes do not append it, and refused or invalid attempts do not append an Allow row | **accepted** (G16 close; ADR 0308 round-4 consequences — the single-allow-row contract held on the live instance) |
| D3 | Scope of the remaining plain `InventoryService.IsAuthorAsync` | Keep inventory edit/borrow behavior unchanged; narrow the round-3 wording instead of adding an unrelated inventory delegation lane | **accepted** (G16 close — inventory edit/borrow behavior unchanged; no inventory delegation lane added) |
| D4 | The reminder tick dead-letter | Diagnose the scheduled handler and environment first; change G08 recipient logic only if evidence shows a product defect | **resolved** (G14 — the tick fires; no G08 recipient-logic change was needed; ADR 0308 round-4 consequences) |
| D5 | How to close the requested render-test gap | Use real rendered HTML on the running instance; add a reusable render harness only if it serves multiple surfaces and earns its integration cost | **accepted** (G15/G16 — rendered-HTML tests pin the no-id/no-`via` contract; no reusable harness was added) |

Record accepted decisions in ADR 0308 or the relevant ADR, not only in this
plan. A `// TODO ❓` in code remains a question for the owner. **All five
rows are recorded in ADR 0308's round-4 consequences section (G16/G19).**

## Work units

### G12 — Separate render resolution from mutation auditing

**Depends on:** D1 and D2.

1. Read `IActingAuthorship`, `ActingAuthorship`, `EditorSubject`, the controller
   `ResolveEditorForRenderAsync` wrappers and the existing audit tests.
2. Introduce the smallest shared contract that lets render/Web pre-gates resolve
   the editor without writing an edit audit row. Keep the actual mutation's
   authorization and audit ownership explicit; do not copy policy into each
   controller.
3. Preserve the actor/managed-account distinction, live-grant checks, ordinal
   author comparison and fail-closed denial behavior.
4. Write tests first for: not acting, acting in scope, acting out of scope,
   render-without-audit, and no duplicate audit when a controller pre-gate and
   the service both participate in one mutation.

**Done when:** rendering and pre-gate resolution cannot emit
`delegation.edit`; a real successful mutation emits exactly one Allow row with
actor = helper, effective principal = managed account and target = item; denial
paths emit no Allow row.

### G13 — Align Web write pre-gates with the service editor

**Depends on:** G12.

1. Update the raw-actor pre-gates in `PostsController`,
   `GroupsController` and `EventController`, including the affected reply
   lanes where they apply.
2. Feed them the shared editor resolution; leave the service as the authoritative
   write gate. Preserve each lane's existing 403/404 posture and immutability
   rules.
3. Cross the actual controller-to-service seam in tests: an acting helper can
   open and submit the edit form, and can delete where the lane already allows
   it. Include a narrowed-grant refusal and a not-acting control case.

**Done when:** an in-scope helper can edit/delete the managed person's post and
event through the UI; an out-of-scope action is refused without changing the
item; the helper's own content does not become editable merely because the
acting marker is set.

### G14 — Prove the scheduled reminder reaches the helper

**Depends on:** none after the current G08 code is understood; can run in
parallel after G12.

1. Reproduce the `EventReminderTick` dead-letter and capture the handler,
   schedule and service-location evidence.
2. Exercise the real `EventReminderHandler` adapter, then the running job and
   Mailpit. Determine whether the failure is sandbox-specific or a handler
   wiring defect before changing recipient logic.
3. Verify one reminder per active helper, the "for {name}" inbox shape, no
   managed `.invalid` recipient, and no duplicate staging on a re-run.

**Done when:** the scheduled path fires and the helper receives the reminder in
the running instance, or the remaining environment/product question has an
explicit owner, evidence and next action. The service-level tests alone are not
enough.

### G15 — Close verification and code-ratchet debt

**Depends on:** G13; G14 may proceed independently.

1. Compare the current gate output with the recorded baseline and
   `tools/known-reds.json`; fix lane-introduced regressions rather than hiding
   them. Prove any carried red against the baseline before calling it
   pre-existing.
2. Make known/new annotation reliable for every reported failure shape. Prove
   with a deliberately broken test that a new red is labelled "new", then revert
   the breakage.
3. Address the code-size and boundary-edge growth without silently rebaselining
   ceilings. Use the repository's split/contract process or an explicit ADR
   reason where an exception is justified; regenerate the code map.
4. Replace or supplement G09a's source-only label pins with rendered-HTML
   evidence. Keep view-model tests for affordance posture, but do not present
   them as rendered-page verification.

**Done when:** the fast loop has no unexplained or unannotated red, every known
red has a verifiable first-red/owner entry, the ratchet is either clean or has
an explicit documented exception, and the no-id/no-label behavior is verified
against actual HTML.

### G16 — Synchronize the close documentation and repeat the cold read

**Depends on:** G12–G15.

1. Update ADR 0308 with the accepted D1–D5 outcomes and correct its stale
   related link to the archived fix-round plan.
2. Reconcile the original G-plan's status, scope wording (including inventory),
   and Definition of Done with the delivered behavior. Update the handoff with
   evidence, not implementation claims.
3. If and only if the work ships, perform the normal close flip: version history
   and its head-pin, status/architecture notes, ADR index and any required
   named-lane/README updates. Leave milestone order unchanged for a named lane.
4. Repeat the G99 live cold read: in-scope edits/deletes and their audit rows,
   narrowed-grant refusal, reminder delivery, erasure/no-label behavior, and the
   fix-round regression journeys.

**Done when:** docs and code agree, the close flip is complete only if shipped,
and the final cold read passes or is honestly held with a named owner and next
action.

## Verification matrix

Each relevant unit must record evidence at the seam it changed:

| Scenario | Required observable result |
|---|---|
| Acting helper, in-scope post/event edit | Form opens and submission succeeds; item changes; exactly one successful `delegation.edit` Allow row plus the feature's normal audit |
| Acting helper, narrowed grant | Action refused; item unchanged; no `delegation.edit` Allow row; required refusal audit retained |
| Not acting, helper's own item | Existing behavior unchanged; no delegation audit introduced |
| Detail/list render | Affordance matches the actual write posture; no `delegation.edit` row produced by the read |
| Scheduled reminder | Helper receives email/inbox copy labelled for the managed person; none staged to `.invalid`; re-run stages nothing new |
| Helper erasure | Post text remains, `ActedById` is tombstoned, and neither raw id nor “via” label renders |

## Close review and Definition of Done

- The complete controller → service → persistence → audit path works in scope;
  failure paths are exercised, not inferred from view-model flags.
- Render and write concerns are separated; audit rows describe real decisions
  and changes, with no duplicate or read-only Allow entries.
- Contracts and audit ownership are documented in the ADR; no silent
  cross-module assumptions or ceiling changes remain.
- `dotnet build Kumunita.slnx -c Debug` succeeds; focused seam tests pass;
  `pwsh tools/check.ps1 -Fast` has no new/unexplained red; both measurement
  checks exit 0. Run the full `pwsh tools/check.ps1` before claiming a clean
  close.
- The three philosophy tests are recorded: closed-loop? handoff? part-vs-whole?
  The close also names at least one FACES face strengthened (expected:
  **Coherent**, **Stable**, or **Adaptive**) and one consumed.

No unit in this plan authorizes a silent rebaseline, a skipped known red, or a
shipped claim before the integrated cold read.
