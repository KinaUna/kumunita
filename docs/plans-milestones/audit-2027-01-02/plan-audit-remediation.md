---
id: plan-audit-remediation
title: "Plan: audit remediation — every error and warning at development eb1d8b1e"
tier: living
kind: plan
status: current
audiences: [developer, agent, platform-maintainer]
related:
  - docs/DOCS-CONVENTIONS.md
  - docs/dev/testing-and-ci.md
  - docs/adr/0004-data-persistence-and-schema-evolution.md
  - docs/adr/0006-module-boundary-contracts.md
  - docs/adr/0307-developer-feedback-loop.md
  - docs/philosophy/in-code.md
lane: audit-2027-01-02
updated: 2027-01-02
---

> **Abstract:** a lane of 16 units (plus one verification unit) that resolves
> every build, compilation, test, gate, and runtime warning/error found in the
> 2027-01-02 audit of `development` @ `eb1d8b1e`. Each unit is a self-contained
> cold-start prompt sized for a ~50K-token clean-slate agent; units are
> file-disjoint within a wave and sequenced so the `tools/known-reds.json`
> ledger and the `code-baseline.json` ratchet only move at the end.
> **Who is it for:** the orchestrator dispatching units, and each unit's
> clean-slate agent.
> **When to read the rest:** before dispatching any unit; a unit agent reads
> only its own prompt plus this register's §Rules.

# Plan: audit remediation (2027-01-02)

Measured from `development` `eb1d8b1e` (2027-01-02), the K99 close plus the
KD2 revision. Evidence: the audit run of `pwsh tools/check.ps1` on that head
(build PASS, tsc PASS, devx/ux/society PASS; web 2 failed, core 7 failed,
docs 4 gates failed, code 91 violations — every failure annotated `[known]`,
zero `[new]`), a non-incremental `dotnet build` (0 errors, 195 unique
warnings), and a live compose run (`/health` 200, E2E 1 passed / 1 skipped by
design).

## What is *not* in scope

- The one E2E skip: `signup_verify_login` skips because the ADR 0050 signup
  gate is closed — an operator action, not a defect. No unit opens the gate.
- The one runtime warning: `Hosting.Diagnostics[15]` "Overriding HTTP_PORTS
  '8080'…" — the Dockerfile sets `ASPNETCORE_URLS=http://+:8080` and the
  base image sets `HTTP_PORTS`; benign and identical in production. No unit.
- `tools/known-reds.json` shape entries whose first-red is honestly
  "unknown" — units fix code, not provenance. Ledger edits happen only in
  A16 (removing proved-green entries) and A15 (ratchet re-baseline).
- Any feature work. `git status` must be clean at every unit's start and end.

## Decisions

| # | Decision | Status |
|---|---|---|
| R1 | **Zero-warning build**: every unit must leave `dotnet build` with 0 warnings in the files it touches; A99 proves 0 overall. Do not add `TreatWarningsAsErrors` in this lane — it is a separate decision once the tree is clean. | decided (plan) |
| R2 | **No gate loosening**: ceilings in `code-baseline.json` never rise via a bare `--tighten`; `--tighten` runs exactly once, in A15, after every code fix, and only *lowers* entries or drops stale ones. Boundary edges are fixed by moving the reference (ADR 0006), not by baselining growth. | decided (plan) |
| R3 | **Fix the data, not the test** for translation parity — except A01's test-harness skip of the `_unreviewed.json` array, which is the test's own bug (it deserializes bookkeeping as a surface). | decided (plan) |
| R4 | **DataClass gate**: the 13 unhandled types are already handled by `DeleteCoreAsync` (its numbered steps, cited in their `[DataClass]` reasons) but absent from the three `HandledTypes` sets the IS24 gate reads. Fix = register them in the correct eraser set *and* prove the underlying delete still runs; no second deletion path. | decided (plan) |
| R5 | **NU1903**: bump the Identity pin to the newest 10.0.x (`10.0.16` at audit time — re-check NuGet at unit start; never go to 11.x). | decided (plan) |
| R6 | **Units are file-disjoint within a wave** (see §Waves). Two units that touch the same file are never in the same wave. | decided (plan) |
| R7 | **Ledger discipline**: A01–A14 never edit `tools/known-reds.json`. A15 re-baselines the code ratchet; A16 removes only test ids proved green in the unit's own focused run. | decided (plan) |

## Rules for every unit

- One unit, one commit (squash nothing in; the prompt names the commit shape).
  Conventional commit with an em dash, e.g.
  `fix(core): … — <detail>`. Use `git commit -F <file>`, never inline `-m`.
- Read first: `AGENTS.md`, then the unit's own prompt, then the prompt's
  "Read first" list. Nothing else is needed; if you find yourself reading
  broadly, re-read the prompt's scope boundary.
- The exit gate in the prompt is the definition of done. Run it exactly as
  written. If it fails for a reason outside your file set, **stop and report**
  — do not widen scope.
- "Pre-existing" claims are proved against `tools/known-reds.json`, never
  asserted. A failure your unit introduces that is not in the ledger is a
  defect, even if it looks environmental.
- Keep both Python gates honest in every commit message:
  `python3 tools/society/society-measure.py --check` and
  `python3 tools/ux/ux-measure.py --check` (exit codes recorded).
- Never `git add` files outside your prompt's write list. `git status --short`
  before committing must show only those files.
- Work on `development` only. If `development` has moved past `eb1d8b1e`,
  re-verify the prompt's ground truth against the new head before editing;
  if a line reference is stale, locate the code by symbol, not by number.

## The units

| # | Unit | Prompt | Writes (disjoint) | Depends | Done when |
|---|---|---|---|---|---|
| A01 | Translation harness + fr gap | `a01-translation-harness-prompt.md` | `tests/Kumunita.Core.Tests/EmbeddedResourceParityTests.cs`, `src/Kumunita.Core/Localization/Keys/fr/validation.json` | — | `EmbeddedResourceParityTests` + `EveryEnKeyExistsInLanguage` green; fr has `validation.community_not_enabled` |
| A02 | Unreviewed lists + U04 | `a02-unreviewed-lists-prompt.md` | `src/Kumunita.Core/Localization/Keys/{de,fr,da}/_unreviewed.json` (regenerated) | A01 | `Generated_Lists_Cover_The_En_Universe` + `U04_Completeness_100Percent_ForDeFrDa` + `FrValues` parity green |
| A03 | DataClass export inventory | `a03-dataclass-export-inventory-prompt.md` | `src/Kumunita.Core/Portability/UserScopeInventory.cs` | — | `EveryResidentExportType_IsInUserScopeInventory` green |
| A04 | DataClass eraser registration | `a04-dataclass-erasers-prompt.md` | `src/Kumunita.Core/Identity/Resident{ContentEraser,ThreadPseudonymizer,AccountRowsEraser}.cs` | — | `EveryDeleteOrPseudonymizeType_IsHandledByAnEraser` green |
| A05 | Identity pin bump (NU1902/NU1903) | `a05-identity-pin-prompt.md` | `src/Kumunita.Core/Kumunita.Core.csproj` | — | No `NU1902`/`NU1903` warnings; build green |
| A06 | Source nullability (src) | `a06-source-nullability-prompt.md` | `src/Kumunita.Core/UserInfo/ManagedAccountService.cs`, `src/Kumunita.Web/Services/KioskItemCatalog.cs`, `src/Kumunita.Web/Controllers/{ReportsMineController,ManagedAccountsController,PostsController}.cs`, `src/Kumunita.Web/Views/Shared/{_LayoutNotices,_ViaHelper}.cshtml` | — | No `CS8602/8604/8714/9113/0108/0105` from `src/` |
| A07 | Web-tests nullability + misc | `a07-web-tests-nullability-prompt.md` | `tests/Kumunita.Web.Tests/Authorization/EditorSubject{WriteLaneTests,Batch2Tests}.cs`, `tests/Kumunita.Web.Tests/UserInfo/ActingAsControllerTests.cs`, `tests/Kumunita.Web.Tests/Identity/DeletionDueHandlerTests.cs`, `tests/Kumunita.Web.Tests/Notifications/NotificationsControllerTests.cs`, `tests/Kumunita.Web.Tests/Kiosk/KioskControllerTests.cs` | — | No `CS8602/8604/8620/8123` in `Kumunita.Web.Tests` |
| A08 | Core-tests warnings | `a08-core-tests-warnings-prompt.md` | `tests/Kumunita.Core.Tests/Identity/{DeletionSchedulerTests,ManagedAccountUpgradeLaneTests}.cs`, `tests/Kumunita.Core.Tests/InstanceStatus/{ConfigWarningsPolicyTests,InstanceStatusServiceTests}.cs`, `tests/Kumunita.Core.Tests/Identity/InvitationServiceTests.cs`, `tests/Kumunita.Core.Tests/Kiosk/KioskLinkServiceTests.cs`, `tests/Kumunita.Core.Tests/UserInfo/ActingAsGrantResolutionTests.cs` | — | No `CS8602/8604` or `xUnit2012/2013` in `Kumunita.Core.Tests` |
| A09 | xUnit1051: Core tests (half 1) | `a09-xunit1051-core-prompt.md` | `tests/Kumunita.Core.Tests/Authorization/ActingAuthorshipTests.cs`, `tests/Kumunita.Core.Tests/Identity/DeletionSchedulerTests.cs`, `tests/Kumunita.Core.Tests/Identity/InvitationServiceTests.cs`, `tests/Kumunita.Core.Tests/Identity/ResidentInviteSettingTests.cs`, `tests/Kumunita.Core.Tests/Notifications/IdentityServiceStorageRequestTests.cs`, `tests/Kumunita.Core.Tests/Posts/ActedByIdWriteLaneTests.cs` | A08 | No `xUnit1051` in those 6 files |
| A10 | xUnit1051: Web tests | `a10-xunit1051-web-prompt.md` | the 13 `tests/Kumunita.Web.Tests/**` files listed in the prompt | A07 | No `xUnit1051` in `Kumunita.Web.Tests` |
| A11 | ADR 0304 trim + index | `a11-adr0304-index-prompt.md` | `docs/adr/0304-email-invitations.md`, `docs/adr/README.md` | — | docs-check gates 3 + improve-check `b` green |
| A12 | Archive front-matter + stamping | `a12-archive-stamping-prompt.md` | 17 front-matter-less files + 50 tier-stamping files under `docs/archive/` | — | docs-check gates 1 + 6 green |
| A13 | Broken links (archive + living) | `a13-broken-links-prompt.md` | the 22 link-bearing files listed in the prompt | A11 | docs-check gate 4 green |
| A14a | Code-gate size splits (Core) | `a14a-core-size-prompt.md` | `src/Kumunita.Core/**` files/methods listed in the prompt | — | `code-check` reports no Core size violations for those files/methods |
| A14b | Code-gate size splits (Web) | `a14b-web-size-prompt.md` | `src/Kumunita.Web/**` files/methods listed in the prompt | — | `code-check` reports no Web size violations for those files/methods |
| A15a | Code-gate boundary fixes | `a15a-code-boundary-prompt.md` | `src/**` seam files only — no baseline edits | A14a, A14b | `code-check` reports no boundary violations |
| A15b | Code-gate allowlist + single tighten | `a15b-tighten-prompt.md` | `tools/code/code-baseline.json`, `tools/code/CodeMetrics/Program.cs` (CS8600 only) | A14a, A14b, A15a | `code-check` exits 0 |
| A16 | Ledger prune | `a16-ledger-prune-prompt.md` | `tools/known-reds.json` | A01–A15b | Ledger lists only ids still red; `check.ps1` shows no `[new]` |
| A99 | Final verification | `a99-final-verification-prompt.md` | no writes (report only) | A16 | Full loop + live stack + E2E per §Definition of Done |

## Waves (parallel-safe groups)

```
Wave 1:  A01  A03  A04  A05  A06  A11            (disjoint; A01 must land before A02)
Wave 2:  A02  A07  A08  A12                     (A02 after A01; A08 before A09)
Wave 3:  A09  A10  A13                          (A09 after A08; A10 after A07; A13 after A11)
Wave 4:  A14a  A14b                             (disjoint Core/Web; both reshape files the gate measures)
Wave 5:  A15a                                   (alone — seam moves only, no baseline)
Wave 6:  A15b                                   (alone — sole --tighten; touches the baseline)
Wave 7:  A16                                    (ledger only, after all fixes)
Wave 8:  A99                                    (read-only verification)
```

## Definition of Done (lane close)

1. `pwsh tools/check.ps1` exits 0 — all nine steps PASS, no `[new]`, no `[known]`.
2. `dotnet build Kumunita.slnx -c Debug --no-incremental` — 0 warnings, 0 errors.
3. `npm --prefix src/Kumunita.Web run build` (`tsc`) exits 0.
4. Live stack: `docker compose up -d` from a fresh `app` container, `/health` 200,
   app logs show no `error`/`fail` lines; E2E: `post_write` passes,
   `signup_verify_login` skips only on the closed ADR 0050 gate.
5. `tools/known-reds.json` contains no entries (or only entries with fresh
   first-red proof and a named owner lane — any survivor needs Per's call).
6. `tools/code/code-baseline.json` was re-tightened exactly once (A15b) with
   every new/raised entry carrying an `adr:` reason; `code-check` exits 0.
7. The lane moves to `docs/archive/lanes/audit-2027-01-02/` at close, stamped
   `tier: archive`, and `docs/plans-milestones/README.md` is updated in the
   same commit.
