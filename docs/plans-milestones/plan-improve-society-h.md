---
id: plan-improve-society-h
title: "Plan: IMPROVE-SOCIETY round 5 — check-in as the managed person, and gates that can't drift"
tier: living
kind: plan
status: proposed
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/improve-society-handoff-notes.md
  - docs/adr/0308-managed-accounts-and-helpers.md
  - docs/adr/0307-developer-feedback-loop.md
lane: improve-society
updated: 2026-12-31
---

> **Abstract:** the fifth round of IMPROVE-SOCIETY scale A. A third
> independent verification of `development` @ `d3483303` found R1–R5
> fixed and two seam-level items left. (N1) A helper can borrow an
> inventory item for a managed person but can never return it. (N2) The
> UX gate has been red since `c2e6b35c` (`bare_status` 725 > 721) without
> any handoff noticing, because CI runs `ux-measure.py` report-only and
> `tools/check.ps1` runs neither Python gate. A lane-owned test red
> (`SecurityTxtResponseTests`, red since it was added in `31b1d2d6`) is
> carried in the known-red ledger. Five small units close them; one open
> decision (HD2) sits at H03. **Who is it for:** whoever picks up an `H`
> unit, and the cold reader at H99. **When to read the rest:** the Rules,
> then your unit's row and prompt.

# Plan: IMPROVE-SOCIETY round 5

Measured from `development` `d3483303` (2026-12-31). The evidence is in
the project doc `claude/improve-society-verification-r3.md`.

## Decisions

| # | Decision | Status |
|---|---|---|
| HD1 | Returning a borrowed item is covered by GD1. The action that created the open checkout (`inventory.checkout`) covers closing it. While acting, `CheckInAsync`'s holder branch resolves the editor through `ResolveEditorAsync` and compares it inline with `open.BorrowerId` / `item.CurrentHolderId`. The creator and GlobalAdmin branches are unchanged | follows GD1 (Per, 2026-12-22) |
| HD2 | `// TODO ❓` Should the UX gate **enforce** (`ux-measure.py --check`) in CI, as the society gate already does? And should `tools/check.ps1` gain `ux` and `society` steps, mirroring CI? | **open — H03** |
| HD3 | The four refusals `c2e6b35c` added (`EventController`, `GroupsController`, `PostsController ×2`) are security pre-gate refusals in actions that already refuse the same way. Re-base `bare_status` 721 → 725 with one reason line per site, following the G06 re-base precedent (718 → 721) | follows the G06 precedent |

## Rules for every H unit

The fix round's and round 3's rules apply unchanged
([round 3 rules](../../archive/lanes/improve-society/plan-improve-society-g.md#rules-for-every-g-unit-one-place--prompts-link-here)):

- one commit
- ≤ ~5 files plus tests
- a test that crosses the seam it fixes, written first and seen failing
- a `// TODO ❓` is asked, not decided
- "pre-existing" must be proved against the ledger

One addition: **report every gate.** Each unit's commit message and any
handoff section lists the exit code of `society-measure.py --check` **and**
`ux-measure.py --check`. A red that is not reported counts as a defect,
whoever caused it.

## The units

| # | Unit | Read first | Depends | Done when |
|---|---|---|---|---|
| H01a | **Check-in as the managed person** (HD1, Core): `CheckInAsync`'s holder branch resolves the editor (`HelperActionId.InventoryCheckout`) and compares it inline; the private plain-identity `IsAuthorAsync` is replaced by inline comparisons and its comment corrected (GD1 does cover check-in) | `Inventory/InventoryService.cs` (checkout ~440-470, check-in ~495-535, the private helper ~560-570); `Authorization/ActingAuthorship.cs` (`ResolveEditorAsync`) | — | test: helper borrows as Ingrid, then returns as Ingrid → open checkout closed, one Allow `delegation.edit` row; `inventory.checkout` unticked → refused; not acting → helper can't return Ingrid's loan |
| H01b | **"Return" shows while acting** (Web): the inventory detail page's check-in action uses the shared `EditorSubject` helper for its holder test | `Controllers/InventoryController.cs` (~500-560 and the detail action); `Security/EditorSubject.cs`; `Views/Inventory/Detail.cshtml` | H01a | render test: acting as Ingrid, her loan shows Return; not acting, it doesn't |
| H02 | **Re-base `bare_status` 721 → 725** (HD3): one reason line per site in the baseline's `generated_from`, naming `c2e6b35c` and the action | `tools/ux/ux-baseline.json`; `git show c2e6b35c -- src/Kumunita.Web/Controllers` | — | `ux-measure.py --check` exits 0 |
| H03 | **Gates that can't drift** (HD2, after Per's answer): per the answer, make the CI UX step run `--check`, and/or add `ux` and `society` steps to `tools/check.ps1` (after `devx`, tools `python3`, documented in the header's step list, ADR 0307 amended if the step set changes) | `.github/workflows/ci.yml:78-96`; `tools/check.ps1` (header 12-34, steps ~300-340); ADR 0307 D3 | H02 | a deliberately raised count fails the chosen place(s); the header lists the new steps |
| H04 | **Fix the lane-owned red** `SecurityTxtResponseTests.SecurityTxt_ReturnsValidFields`, red since `31b1d2d6`: run it, read which assertion fails, fix the controller (or the test, if it pins something RFC 9116 doesn't require; say which in the commit), and remove its entry from `tools/known-reds.json` | `tests/Kumunita.Web.Tests/SecurityTxtResponseTests.cs`; the security.txt controller (`grep -rn "security.txt" src/Kumunita.Web/Controllers`); `tools/known-reds.json` | — | test green; ledger entry removed; `check.ps1` shows no NEW REDS |
| H99 | **Cold read** on a running instance: a helper, acting as Ingrid, borrows an item and returns it (audited); with `inventory.checkout` unticked, the return is refused; `/.well-known/security.txt` serves valid fields; both Python gates exit 0 in the place(s) HD2 chose; a short re-walk of round 3's journeys (edit as Ingrid, reminder to the helper, erasure leaves no id) | the handoff's G16 section | all | handoff section appended; held close if anything fails |

Order: H01a → H01b, and H02 → H03 (after HD2), H04 any time, then H99.

## Definition of Done

1. A helper acting as a managed person can return what they borrowed for them, within scope and audited, and sees the Return action (tests plus H99).
2. `ux-measure.py --check` and `society-measure.py --check` exit 0 and run where HD2 says, so a raised count fails without anyone remembering to look.
3. `SecurityTxtResponseTests` is green and gone from the ledger.
4. The H99 cold read passes, or the close is honestly held.