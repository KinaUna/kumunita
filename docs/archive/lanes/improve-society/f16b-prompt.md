---
id: f16b-prompt
title: "Prompt: IMPROVE-SOCIETY F16b — the data-rights request seam"
tier: archive
kind: plan
status: proposed
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-fix.md
  - docs/adr/0308-managed-accounts-and-helpers.md
lane: improve-society-fix
updated: 2026-12-20
landed: 4f2a5b83
---

> **Abstract:** copy-ready prompt for a fresh-context agent implementing
> IMPROVE-SOCIETY **F16b** — FD7 part 1 of the data-rights seam: a new
> `ManagedDataRequest` doc and two `IManagedAccountService` methods
> (`RequestDataActionAsync`, `CompleteDataActionAsync`) so a helper or
> guardian can ask a GlobalAdmin to export or delete a managed account's
> data, and the admin runs it. Core only — no views (F16c). **Who is it
> for:** the next coding agent of the fix round. **When to read the
> rest:** when starting F16b — read this whole file, then the plan's
> "Rules for every F unit" section.

# Fresh-context prompt: IMPROVE-SOCIETY F16b

You are working in the Kumunita repository (`.NET 10`; Marten +
Wolverine; server-rendered Razor). Start from `development` and **note
the commit you start from** — F16a landed as `97c17757`, stamped as
`336dd566`. Your baseline is whatever `development` is at the time you
start; say so in the commit body.

The plan is
[`plan-improve-society-fix.md`](plan-improve-society-fix.md).
**F01–F06, F08–F16a are landed (F07 was dropped — FD5).** Your unit is
F16b (plan's units table, F16b row, FD7 line 59), and it depends on
**F16a** (landed — `ManagedAccountRequest` now pseudonymizes with the
requester, and `ApproveAsync` stamps `ManagedAccountId`). Do not touch
F16c's views/controllers, F13's missing units, or any localization
file.

## What changes (plan F16b row — FD7 part 1)

A GlobalAdmin carries out export or deletion on request: the helper,
a guardian or the person asks in the app; both the request and the
action are audited; D3 stays intact (a helper never exports or
deletes).

- **New doc `ManagedDataRequest`** (in `UserInfo/`, beside
  `ManagedAccountRequest.cs`): `Id`, `Kind` (`Export` / `Delete`),
  `ManagedAccountId`, `RequestedById`, `Status`, `DecidedById`,
  requested/decided dates, and a `[DataClass]` row. Follow the
  `ManagedAccountRequest` doc shape (enum + sealed class, surrogate
  `Id`, resolve stamps, doc comment citing ADR 0308). Register it in
  `CoreDocTypes` — one `opts.Schema.For<ManagedDataRequest>()` line,
  no unique index (one row per request; re-requests are new rows).
  **Decide the `[DataClass]` with care:** the row is the record that a
  data right was exercised, so the SecGate gate
  (`DataClassCoverageTests`) will demand exactly one eraser handle it
  if the erasure is `Delete`/`Pseudonymize`. F16c wires the erasure
  and export of this type; for F16b pick the erasure that matches the
  consent-record precedent (pseudonymize the requester, keep the
  record under audit retention) and **state the choice and its
  F16c follow-up in the commit body** — do not leave the gate red
  without recording it as a known F16c item.
- **`IManagedAccountService.RequestDataActionAsync`**: the caller
  must be an **active helper** (`IUserInfoService.CanActForAsync`
  with the data-action id) **or the guardian** (an active
  `GuardianLink` for the pair). Note: `IGuardianService` has **no
  active-link read seam** today — the delete-child lane queries
  `GuardianLink` directly in its gate session, and
  `ManagedAccountService` already queries docs directly; follow
  whichever of those shapes fits, and say which in the commit body
  (adding a read seam to `IGuardianService` is in scope only if it
  is cleaner than a direct query). Non-helper/non-guardian →
  refused (`UnauthorizedAccessException`, the grant-seam refusal
  shape).
  Lands one `ManagedDataRequest` row (Pending) + one audit row in one
  commit (invariant C-3).
- **`IManagedAccountService.CompleteDataActionAsync(adminId)`**:
  completes a Pending request as a GlobalAdmin — **GlobalAdmin gate
  first** (`IIdentityService.RequireGlobalAdminAsync` precedent; a
  helper calling it is refused even if they requested it). Export:
  run `IUserPortabilityService.ExportAsync(managedAccountId, ct)`
  and return the `Stream` to the admin. Delete:
  `IIdentityService.DeleteAccountAsync(managedAccountId, adminId)`.
  Marks the row decided (decided-by/at + status) + one audit row per
  step. A non-Pending request is an invalid transition
  (`InvalidOperationException`, the approve/decline precedent).
  Return type: a result carrying the `Stream` for Export and nothing
  for Delete (design the shape; keep it one call — the Web F16c
  renders from it).

**Correction to the plan row:** it names `IPortabilityService.ExportAsync`,
but the resident-scoped seam is **`IUserPortabilityService`** —
`ExportAsync(string residentSubjectId, CancellationToken) → Task<Stream>`,
registered transiently in `Portability/DependencyInjection.cs`.
`PortabilityService` is the operator-scope archive; do not use it.
Note also that `UserPortabilityService.ExportAsync` itself emits one
`portability.export` audit row with `Via = Owner` — your own
`managed-account.data-action.*` rows are the seam's record on top of
that; do not suppress the export's row.

**DI:** `ManagedAccountService` is built by a factory in
`UserInfo/DependencyInjection.cs:38`. Add the new seams
(`IUserPortabilityService`, and anything else you need) there, and
pass them as constructor parameters — keep the existing parameter
order and append.

## Test-first rule

Write the tests **first** and watch them fail on the current gate,
then make them green. Put them in a new
`tests/Kumunita.Core.Tests/UserInfo/ManagedDataRequestLaneTests.cs`,
booting like `ManagedAccountRequestLaneTests` (its two-store boot —
approve lane crosses both stores; the harness at the file's tail is
the template). Minimum coverage:

- helper requests → admin completes → audit rows for request and
  completion, row decided; Export returns a non-empty stream for the
  managed account.
- non-helper (and non-guardian) request refused.
- helper cannot complete (GlobalAdmin gate).
- Delete completion runs the deletion: the managed account is gone.
- a resolved request cannot be completed again.

A request-then-complete flow through the real seams is the seam-
crossing test; a model-only test does not count as Done.

## Rules (from the plan — they apply to every F unit)

- Start from `development`, note the commit you started from, **one
  commit per unit** (plus the docs(plans) prompt commit, if you add
  one — the F12c/F12d/F15/F16a precedent is to commit this prompt
  file first, then the fix, then the landed stamp).
- **≤ ~5 files plus tests.** Read only the files named here (+ the
  plan's units table row and FD7). No scope creep into F16c/F13.
- **Cite ADRs in code comments, never unit codes.** The lane-code
  ratchet is `tools/devx/devx-check.ps1` — run it and keep it green.
  Existing lane codes in these files are already counted by the
  shrink-only floor; do not add new ones.
- **Open questions are asked, not decided.** A `// TODO ❓` is a
  question for Per: stop at it and ask.
- Gates: `pwsh tools/check.ps1 -Fast` red set identical to baseline
  (stash and re-run, don't assume — compare violation SETS, not exit
  codes); `python3 tools/society/society-measure.py --check` and
  `python3 tools/ux/ux-measure.py --check` exit 0.

## Files to read first

- `docs/archive/lanes/improve-society/plan-improve-society-fix.md` — F16b row
  (≈line 113) and FD7 (≈line 59).
- `src/Kumunita.Core/UserInfo/IManagedAccountService.cs` — the
  interface (all existing members; append yours at the end).
- `src/Kumunita.Core/UserInfo/ManagedAccountService.cs` — the
  approve/decline state-machine + audit-row shape.
- `src/Kumunita.Core/UserInfo/ManagedAccountRequest.cs` — the doc
  shape + the F16a `ManagedAccountId` link.
- `src/Kumunita.Core/Portability/UserPortabilityService.cs:32-70,
  514-560` — `IUserPortabilityService.ExportAsync` and its
  `portability.export` audit row.
- `src/Kumunita.Core/Identity/IdentityService.AccountOps.cs:186-215`
  — `DeleteAccountAsync`'s GlobalAdmin gate; `src/Kumunita.Core/CoreDocTypes.cs`
  — the `ManagedAccountRequest` registration (≈line 98).
- `src/Kumunita.Core/UserInfo/IUserInfoService.cs:48-130` —
  `GetActiveGrantAsync`, `GetActiveHelpersAsync`, `CanActForAsync`
  (the helper test); `src/Kumunita.Core/UserInfo/DependencyInjection.cs:38-50`
  — the `ManagedAccountService` factory.
- `tests/Kumunita.Core.Tests/UserInfo/ManagedAccountRequestLaneTests.cs`
  — the boot + approve-lane test shape to mirror.

## Done when

1. `ManagedDataRequest` exists, registered, with a `[DataClass]`
   whose erasure choice is recorded in the commit body.
2. `RequestDataActionAsync` refuses non-helpers/non-guardians and
   lands row + audit in one commit; `CompleteDataActionAsync`
   gates on GlobalAdmin, runs Export (returns the stream) or Delete,
   marks decided + audits per step, and rejects re-completion.
3. The new lane tests are green and failed before the fix.
4. `pwsh tools/check.ps1 -Fast` red set identical to baseline; both
   measure gates exit 0; `tools/devx/devx-check.ps1` green.

## Commit

    fix(core): the data-rights request seam — helpers ask, admins act (IMPROVE-SOCIETY F16b)

Write the message to a file and commit with `git commit -F <file>`
(never inline `-m` with a long body). In the body: the commit you
started from, the surfaces covered, how the test failed before the
fix, and the `ManagedDataRequest` `[DataClass]` decision.

After the commit, stamp this file's front matter `landed: <hash>`
and commit that stamp (the lane's convention). Then consult the
plan's "Suggested order" for the next unit (F16c, request-and-act in
the app) — its prompt is a separate file; do not start it here.
