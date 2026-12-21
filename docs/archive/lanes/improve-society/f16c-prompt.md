---
id: f16c-prompt
title: "Prompt: IMPROVE-SOCIETY F16c — request and act in the app"
tier: archive
kind: plan
status: proposed
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-fix.md
  - docs/adr/0308-managed-accounts-and-helpers.md
lane: improve-society-fix
updated: 2026-12-20
landed: 0abc54e9
---

> **Abstract:** copy-ready prompt for a fresh-context agent implementing
> IMPROVE-SOCIETY **F16c** — FD7 part 3: the Web surface over the F16b
> Core seam (banner-menu requests, the admin queue, confirm-step
> completion) plus the `ManagedDataRequest` erasure/export wiring F16b
> left open. **Who is it for:** the next coding agent of the fix
> round. **When to read the rest:** when starting F16c — read this
> whole file, then the plan's "Rules for every F unit" section.

# Fresh-context prompt: IMPROVE-SOCIETY F16c

You are working in the Kumunita repository (`.NET 10`; Marten +
Wolverine; server-rendered Razor). Start from `development` and
**note the commit you start from** — F16b landed as `4f2a5b83`,
stamped as `70ed0249`. Your baseline is whatever `development` is at
the time you start; say so in the commit body.

The plan is
[`plan-improve-society-fix.md`](plan-improve-society-fix.md).
**F01–F06, F08–F16b are landed (F07 was dropped — FD5).** Your unit
is F16c (plan's units table, F16c row, FD7 line 59). It depends on
**F16b** (landed): `IManagedAccountService.RequestDataActionAsync`
and `CompleteDataActionAsync` exist — read their XML docs; do not
re-implement them. Do not touch F13's missing units, F17's docs, or
the Core seam's behavior.

## What changes (plan F16c row — FD7 part 3)

A helper/guardian asks in the app; a GlobalAdmin acts in the app.
Core already does the work and the audit — this unit is the surface
plus the one Core follow-up F16b recorded.

- **Banner menu** — `Views/Shared/_LayoutNotices.cshtml` (the acting
  banner, lines 37+): two POST actions under the switch-back form —
  "Request a copy of / deletion of {name}'s data" — posting to a new
  Web action that calls `RequestDataActionAsync(callerId,
  ActingAsOwnerId, kind)` and flashes the outcome. The banner is the
  acting surface, so the owner is the acting-as owner — never a
  caller-supplied id. A refusal (e.g. acting-as went stale) flashes
  an error, not a 500. Confirm step for Delete (the resident-delete
  confirm precedent) — Export needs none.
- **Admin queue** — `ManagedAccountsController` + 
  `Views/ManagedAccounts/AdminManagedAccounts.cshtml` (the plan row
  says `Views/AdminManagedAccounts/*`; the real path is
  `Views/ManagedAccounts/`): list **open (Pending)** data requests
  with "Download export" / "Delete account" actions behind a confirm
  step. `CompleteDataActionAsync` needs a Web-side read of Pending
  requests — add a read to `IManagedAccountService` if none exists
  (the `GetPendingRequestsAsync` precedent; one method, one commit).
  Download export: `CompleteDataActionAsync`'s `Archive` stream →
  `File(stream, "application/zip", …)`; Delete: completion only.
  Both `[Authorize(Roles = Roles.GlobalAdmin)]`; the seam's gate is
  defense in depth, not the only check. Invalid transitions flash
  an error, never a 500.
- **Erasure + export of `ManagedDataRequest` itself** (F16b's
  recorded follow-up): block 17 in `ResidentAccountRowsEraser`
  (next after `PseudonymizeManagedAccountRequestsAsync`), in the
  block 16 shape — `RequestedById == resident` → pseudonymize
  (`RequestedById` → `deleted:{id}`, row kept); `ManagedAccountId ==
  resident` → delete (delete first, as block 16). Add
  `typeof(ManagedDataRequest)` to `HandledTypes`. Export:
  `ExportScope.Never` — do **not** add it to
  `UserScopeInventory` (that would fail
  `EveryResidentExportType_IsInUserScopeInventory` in reverse: the
  SecGate eraser gate is the one that goes green here). Update the
  `ManagedDataRequest` doc comment if the erasure shape needs
  stating.
- **Localization**: all new strings in en/de/fr/da. Add the keys to
  `en.json` first, then translate — never leave a key en-only.

## Test-first rule

Write the tests **first** and watch them fail, then make them green.
A render test for a view, an integration test from request → admin
completion. Minimum:

- end-to-end: helper requests Export via the banner action → admin
  downloads → the response is the managed account's archive (non-empty
  `*.kumunita` bytes); the row is decided and the audit trail kept.
- Delete: admin completes → managed account gone, audit trail kept.
- erasure: erase requester → row kept, `RequestedById` tombstoned;
  erase managed account → row gone; `HandledTypes` contains the type
  (the SecGate eraser gate now passes for it).
- guard: a non-admin cannot reach the completion actions (the
  `[Authorize]` gate); the banner action refuses a caller not
  acting as that owner.

Web tests boot like the existing `ManagedAccountsController` tests
(read `tests/Kumunita.Web.Tests/` for the harness); erasure tests
mirror `DeleteAccountRowsTests`.

## Rules (from the plan — they apply to every F unit)

- Start from `development`, note the commit you started from, **one
  commit per unit** (plus the docs(plans) prompt commit, if you add
  one — the F16a/F16b precedent is to commit this prompt file first,
  then the fix, then the landed stamp).
- **≤ ~5 files plus tests.** Read only the files named here (+ the
  plan's units table row and FD7). No scope creep into F13/F17.
- **Cite ADRs in code comments, never unit codes.** Run
  `pwsh tools/devx/devx-check.ps1` and keep it green; regenerate
  `docs/dev/code-map.md` if a new test file moves the map.
- **Open questions are asked, not decided.** A `// TODO ❓` is a
  question for Per: stop at it and ask.
- Gates: `pwsh tools/check.ps1 -Fast` red set identical to baseline
  (stash and re-run, don't assume — compare violation SETS, not exit
  codes); `python3 tools/society/society-measure.py --check` and
  `python3 tools/ux/ux-measure.py --check` exit 0.

## Files to read first

- `docs/archive/lanes/improve-society/plan-improve-society-fix.md` — F16c row
  (≈line 113) and FD7 (≈line 59).
- `src/Kumunita.Core/UserInfo/IManagedAccountService.cs:120-210` —
  the F16b seam's XML docs (`RequestDataActionAsync`,
  `CompleteDataActionAsync`, `ManagedDataRequestCompletion`).
- `src/Kumunita.Core/UserInfo/ManagedDataRequest.cs` — the doc +
  its `[DataClass]` (F16b's erasure decision, in the reason).
- `src/Kumunita.Core/Identity/ResidentAccountRowsEraser.cs:65-90,
  416-460` — `HandledTypes` and block 16 (the erasure precedent).
- `src/Kumunita.Web/Views/Shared/_LayoutNotices.cshtml:37-70` —
  the acting banner (anti-forgery + return-URL shape).
- `src/Kumunita.Web/Controllers/ManagedAccountsController.cs` —
  the GlobalAdmin queue (`[Authorize(Roles = Roles.GlobalAdmin)]`,
  `GetPendingRequestsAsync` call site).
- `src/Kumunita.Web/Views/ManagedAccounts/AdminManagedAccounts.cshtml`
  — the queue view.
- `tests/Kumunita.Core.Tests/Identity/DeleteAccountRowsTests.cs` —
  the erasure-test shape; `tests/Kumunita.Core.Tests/UserInfo/ManagedDataRequestLaneTests.cs`
  — the seam tests (mirror the boot).

## Done when

1. Banner actions create Pending requests for the acting-as owner;
   the admin queue lists Pending data requests and completes them
   (export downloads the archive; delete removes the account), both
   behind a confirm step, admin-gated.
2. Erasing a requester pseudonymizes `ManagedDataRequest.RequestedById`;
   erasing a managed account deletes its rows; the SecGate eraser
   gate passes for this type; export stays `Never`.
3. New keys exist in en/de/fr/da.
4. The end-to-end and erasure tests are green and failed before
   the fix.
5. `pwsh tools/check.ps1 -Fast` red set identical to baseline; both
   measure gates exit 0; `tools/devx/devx-check.ps1` green.

## Commit

    fix(web): request and act on managed data rights in the app (IMPROVE-SOCIETY F16c)

Write the message to a file and commit with `git commit -F <file>`
(never inline `-m` with a long body). In the body: the commit you
started from, the surfaces covered, how the test failed before the
fix, and the erasure wiring's shape.

After the commit, stamp this file's front matter `landed: <hash>`
and commit that stamp (the lane's convention). Then consult the
plan's "Suggested order" for the next unit (F13, the six missing
units) — its prompts are separate files; do not start it here.
