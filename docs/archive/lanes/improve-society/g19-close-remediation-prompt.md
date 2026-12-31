---
id: g19-close-remediation
title: "Prompt — G19, finish the round-4 remediation close"
tier: archive
kind: plan
status: done
audiences: [developer, agent]
related: [
    "docs/archive/lanes/improve-society/plan-improve-society-g-remediation.md",
    "docs/archive/lanes/improve-society/plan-improve-society-g.md",
    "docs/archive/lanes/improve-society/g17-flaky-acting-seam-prompt.md",
    "docs/archive/lanes/improve-society/g18-prompt.md",
    "docs/adr/0308-managed-accounts-and-helpers.md",
    "docs/archive/lanes/improve-society/improve-society-handoff-notes.md",
    "docs/philosophy/in-code.md",
    "docs/dev/testing-and-ci.md",
    "tools/known-reds.json"
]
lane: improve-society
updated: 2026-12-30
---

> **Abstract:** copy-ready prompt for a clean-slate agent to finish the remaining
> round-4 remediation close: stabilize the named acting-seam test flake and make
> the plan, ADR, handoff and gate evidence agree. G12–G16 and the G18 ratchet
> cleanup are already recorded as landed; do not reopen their functional scope.
> **Who is it for:** the agent assigned the final remediation close.
> **When to read the rest:** before changing the acting-seam tests or claiming
> the remediation plan is complete.

# G19 prompt — finish the remediation close without hiding a red

You are working in the Kumunita repository (`.NET 10`; Marten + Wolverine;
server-rendered Razor). Start from `development`; record the actual commit you
start from in the commit body. The expected starting point is the landed G18
commit (`c2437775`), but verify it rather than assuming it.

The governing rule is `docs/philosophy/in-code.md`: *a red must be explained
(first-red + owner) or fixed — never silently rebaselined*. The close is a record
of what is true, not a claim that every gate is green.

> **Decision caveat.** This is a close/stabilization unit, not a new capability.
> G12–G15 delivered the managed-helper workflows, G16 recorded the live close,
> and G18 resolved the two deferred ratchet debts. Your job is to finish the
> remaining G17 test-stabilization item and reconcile the close documentation.
> Do not redo the landed authorization, reminder, erasure or ratchet work.

## What is actually left

The current record contains three different kinds of state; keep them distinct:

1. **Shipped behavior:** the G16 handoff says the live re-cold-read passed. Treat
   that as the existing evidence for the integrated workflows, not as a reason
   to rewrite them.
2. **A named test follow-up:** G16's full run had seven carried core reds plus
   `ActedByIdWriteLaneTestsBatch2.CreateAnnouncementCommentAsync_WhileActing_StoresBothIds`
   (display name: `CreateAnnouncementCommentAsync: acting comment stores
   AuthorId=managed and ActedById=helper (FD2)`). It was investigated as flaky,
   not proven to be a product regression. The G17 prompt describes the work; its
   presence does not prove that G17 landed.
3. **A documentation mismatch:** the remediation plan's body says “shipped and
   closed at G16,” while its front matter still says `status: proposed`, and its
   decision table still contains owner-confirmation/open-investigation wording.
   ADR 0308 also still describes the two ratchet exceptions as current even
   though G18 retired them.

The target is a clean, evidence-backed close. If the remaining flake cannot be
resolved in this scope, do not call the plan fully complete: record the evidence,
root cause or blocker, owner and next action, and leave the close honestly held.
Do not mark the plan done merely to make the documentation consistent.

## Read first

Read these, plus anything they explicitly link to:

- `AGENTS.md`, `README.md`, `docs/dev/branch-flow.md`, and
  `docs/DOCS-CONVENTIONS.md` — repository shape, branch flow and documentation
  rules.
- `docs/archive/lanes/improve-society/plan-improve-society-g-remediation.md` — the plan whose
  close you are finishing, including its verification matrix and DoD.
- `docs/archive/lanes/improve-society/plan-improve-society-g.md` — the original round-3 plan;
  G16 requires its status, inventory scope and DoD to agree with delivered work.
- `docs/archive/lanes/improve-society/g17-flaky-acting-seam-prompt.md` and
  `docs/archive/lanes/improve-society/g18-prompt.md` — the follow-up contracts and scope
  guards. Do not treat either prompt as evidence of implementation.
- `docs/archive/lanes/improve-society/improve-society-handoff-notes.md` — the
  G15, G16 and G18 entries and their exact gate/cold-read evidence.
- `docs/adr/0308-managed-accounts-and-helpers.md` — the accepted managed-account
  decisions, GD1/GD2 and the round-4 consequences.
- `tests/Kumunita.Core.Tests/Posts/ActedByIdWriteLaneTestsBatch2.cs`,
  `tests/Kumunita.Core.Tests/Posts/ActedByIdWriteLaneTests.cs`, and
  `tests/Kumunita.Core.Tests/PostgresFixture.cs` — the flaky test, its stable
  sibling and the shared database harness.
- `tools/check.ps1`, `tools/known-reds.json`,
  `tools/code/code-check.ps1`, and `tools/devx/devx-check.ps1` — how the loop
  annotates reds and how ratchet changes are constrained.
- `docs/dev/testing-and-ci.md` — the supported in-process test execution and the
  known xunit.v3/`dotnet test` discovery problem.

## Work unit 1 — establish the baseline and diagnose the flake

1. Record `git status --short`, `git rev-parse HEAD`, and the starting commit in
   your notes. Preserve existing untracked prompt files; do not overwrite or
   delete them.
2. Build first: `dotnet build Kumunita.slnx -c Debug` must have zero errors.
3. Reproduce the named test under the conditions described by G16: run it in
   isolation and under the full core suite load. Use the test runner's supported
   filtering syntax after checking the runner help; do not assume VSTest
   `--filter` works with this xunit.v3 project, and do not use the known-broken
   `dotnet test` discovery path as a substitute for the repository's `dotnet
   exec` workflow.
4. Capture the exact test id/display name, failure output, and the runs that pass
   and fail. Establish the first-red with Git history/pickaxe where possible;
   distinguish evidence from the earlier G16 investigation.
5. Diagnose before editing. Compare the batch-2 harness with batch 1, inspect
   `PostgresFixture`, and look for database isolation, connection lifetime,
   schema-application timing, or order-dependent audit assertions. Do not infer
   a root cause from the test name alone.

## Work unit 2 — stabilize the test without changing the contract

- Prefer the smallest test-harness/isolation fix supported by the evidence.
  Change `PostgresFixture` only if the shared-fixture cause is actually shown.
- Preserve the FD2 pair: `AuthorId`/`UserId`/the relevant owner id remains the
  managed account and `ActedById` remains the helper. Preserve the live-grant
  check, exactly one successful `delegation.edit` Allow row, and the refusal
  behavior. Do not weaken an assertion, add a retry that hides the failure, or
  change expected audit semantics to make the test pass.
- If you change test behavior, write or adjust the seam-crossing test first and
  record the before/after result. A flaky before-state may not fail every run;
  record that honestly rather than manufacturing a failure.
- Run the affected `ActedByIdWriteLaneTests*` family and then the core suite.
  The goal is no new/unexplained red from this unit. Do not add the named flake
  to `tools/known-reds.json` just to silence the annotation.
- If the evidence shows a real product defect rather than a test-isolation
  problem, stop and surface it with the failing seam and owner; do not fix it by
  changing the shipped authorization contract in this unit.

## Work unit 3 — reconcile the close documentation and ADR

Use the delivered code and the G16/G18 evidence, not the wording of an old plan,
as the source of truth.

1. **ADR 0308:** record the accepted D1–D5 outcomes in the appropriate ADR
   consequences section, including the inventory scope (D3) and the rendered-HTML
   evidence choice (D5). Update stale statements about the two ratchet exceptions
   so they no longer claim G18 left them open. Do not silently revise the
   managed-account or authorization decisions; append a dated, evidence-backed
   consequence instead.
2. **Remediation plan:** make its front matter, body status, decision table and
   DoD agree with the outcome you can actually prove. Replace stale
   “owner confirmation needed”/“open investigation” rows with the accepted
   outcome and evidence, or leave an explicit held item with an owner and next
   action. Do not write “all checks pass” if any check remains red.
3. **Original G plan:** make only the reconciliation G16 requires — status,
   inventory scope and Definition of Done — and keep its relationship to the
   remediation plan accurate. Do not rewrite its historical findings.
4. **Handoff and register:** add a new dated G19/final-close entry to the existing
   handoff with the starting commit, root cause, fix or hold, exact gate results,
   and any remaining owner. Update `docs/plans-milestones/README.md` and any
   required ADR/index status links. Follow the documentation conventions and the
   archive-freeze rules; do not create unrelated archive history.
5. **Do not repeat the G16 close flip.** G16 already recorded the version and
   roadmap close. Do not touch `Milestones.cs`, `WhatsNew.cs`, or
   `WhatsNewTests`; any correction to that flip is a separate owner decision.

## Work unit 4 — verify and close honestly

1. Run the focused tests affected by your changes, then
   `pwsh tools/check.ps1 -Fast` and the full `pwsh tools/check.ps1`. Record the
   per-step results, not just the final exit code. The full core suite is slow;
   let it finish and report its actual result.
2. Compare the full failure set with the starting commit. Fix any regression you
   introduced. Every remaining red must be either fixed or explicitly explained
   with its first-red/owner evidence; a known red remains a red even when the
   ledger annotates it as `[known]`.
3. Run the documentation, code and devx checks as part of the full loop. Do not
   lower a ceiling, raise a baseline, regenerate a code map unnecessarily, or add
   a known-red entry to make the output look cleaner.
4. The G16 live cold read is the existing integrated evidence if your changes are
   test/documentation only. If you change production code, repeat the affected
   live journey(s) and record the observation; do not claim a new cold read from
   unit tests alone.
5. Record the three philosophy checks (closed-loop, handoff, part-vs-whole) and
   the FACES consequence for this close, or explicitly carry forward the G16
   record if nothing in this unit changes those conclusions.

## Scope guard

- **In:** the `ActedByIdWriteLaneTests*` family, `PostgresFixture` only when the
  evidence names it, the remediation/original G plans, ADR 0308, the existing
  handoff/register close entries, and a known-red entry only when a carried red
  genuinely requires one with proof and an owner.
- **Out:** new functional scope; changes to `IActingAuthorship` or the FD2 pair
  shape; unrelated inventory delegation; changes to `EventReminderService`
  (G18 landed); changes to `Milestones.cs`, `WhatsNew.cs` or `WhatsNewTests`;
  silent baseline raises; and new entries in `tools/known-reds.json` used to hide
  a failure.

## Done when

- The named acting-seam test is deterministic under the focused and full-suite
  runs, or the close is explicitly held with the evidence, root cause/blocker,
  owner and next action. A held item must not be presented as a completed fix.
- The FD2 author/acting pair and audit behavior remain unchanged; focused seam
  tests pass and `dotnet build Kumunita.slnx -c Debug` has zero errors.
- The remediation plan, original G plan, ADR 0308, handoff and register agree on
  status, scope and remaining work; D1–D5 outcomes and the G18 ratchet outcome
  are recorded without stale “current exception” language.
- The full `pwsh tools/check.ps1` has been run and every new failure is gone.
  Every remaining red is listed with its known/carried evidence and owner; no
  silent rebaseline or skipped failure was used to claim a clean close.
- The handoff records the starting commit, diagnosis, changes, verification and
  any held item. The commit body names the starting commit.

If any of these conditions cannot be met, stop with a precise held-close report
rather than flipping the plan to done. Suggested commit message for a completed
unit: `test(core): stabilize acting-seam tests and finish remediation close (ADR 0308)`.
