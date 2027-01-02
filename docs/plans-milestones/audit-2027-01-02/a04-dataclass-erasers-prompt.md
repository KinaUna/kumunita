---
id: a04-dataclass-erasers-prompt
title: "A04 — register the 13 DeleteCoreAsync-handled types in the eraser HandledTypes sets"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md
  - docs/adr/0298-data-classes-in-code.md
  - docs/SECURITY.md
lane: audit-2027-01-02
updated: 2027-01-02
---

> **Abstract:** cold-start prompt for unit A04 — the SecGate eraser
> coverage test fails on 13 types that `DeleteCoreAsync` already handles
> but the three erasers' `HandledTypes` sets do not list; register each
> in the correct set and prove the delete still runs.
> **Who is it for:** a clean-slate agent with a ~50K-token window.
> **When to read the rest:** you are dispatched A04 only.

# A04 — DataClass eraser registration

You are picking up unit **A04** of the audit-remediation lane in
`/home/agent/projects/kumunita`, on branch `development`, measured from
`eb1d8b1e`. The contract is
[`plan-audit-remediation.md`](plan-audit-remediation.md) — read its
§Rules first, especially **Decision R4**.

**Read first, in order:**

1. `AGENTS.md` (repo root).
2. `docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md` (§Rules, R4).
3. `tests/Kumunita.Web.Tests/SecGate/DataClassCoverageTests.cs` — the
   whole file; note the `HandledTypes` counting helper, the
   `NoHandledType_IsMarkedKeep` disjointness assertion, and the
   `EveryDeleteOrPseudonymizeType_IsHandledByAnEraser` test (~line 84).
4. The three erasers' `HandledTypes` sets:
   `src/Kumunita.Core/Identity/ResidentContentEraser.cs:56`,
   `src/Kumunita.Core/Identity/ResidentThreadPseudonymizer.cs:75`,
   `src/Kumunita.Core/Identity/ResidentAccountRowsEraser.cs:65` — read
   each file's class doc first; the sets have a documented meaning
   ("the types this seam erases").
5. `IdentityService.DeleteCoreAsync` in
   `src/Kumunita.Core/Identity/IdentityService.AccountOps.cs:312` — the
   numbered steps. The `[DataClass]` reasons of the 13 types cite its
   step numbers (e.g. "already handled by `DeleteCoreAsync` (step 6)").
6. The 13 types' `[DataClass]` attributes (grep each class name):
   `AccessAudit`, `EmailDeadLetter`, `InventoryCheckout`, `KioskPlaylist`,
   `SuppressedAddress`, `Report`, `ComponentMembership`, `GroupInvitation`,
   `GroupJoinRequest`, `GroupMembership`, `GuardianLink`,
   `ModeratorAssignment`, `Profile`.

## Ground truth (verified 2027-01-02 at `eb1d8b1e`)

- Every `Erasure.Delete` / `Erasure.Pseudonymize` `[DataClass]` row must
  appear in **exactly one** of the three `HandledTypes` sets. 13 rows
  appear in none (handlers-count 0). Their `[DataClass]` reasons say
  they are "already handled by `DeleteCoreAsync` (step N)" — the delete
  exists; the gate's spec list is stale.
- The split is by seam, not by kind: `ResidentContentEraser` = authored
  content rows; `ResidentThreadPseudonymizer` = messaging threads
  (currently only `Message`, `GroupMessage`, `GroupMessagingInvitation`);
  `ResidentAccountRowsEraser` = identity/account-adjacent rows. Place
  each type in the set whose class doc describes its seam. **Do not**
  default everything into one set.
- Two traps: (a) `Profile`'s reason says "the IS24 gate checks the
  agreement, not a second eraser" — register it in exactly one set, do
  not add a new delete path; (b) the `NoHandledType_IsMarkedKeep` test
  forbids listing any `Erasure.Keep` type — none of the 13 is `Keep`,
  but re-check each attribute before editing.

## What to do

1. Add each of the 13 types to exactly one `HandledTypes` set, with a
   comment citing the `DeleteCoreAsync` step from its `[DataClass]`
   reason (match the existing comment style, e.g. `// IS21 — …`).
2. Verify by reading `DeleteCoreAsync` that each type is actually
   deleted/pseudonymized there. If any type is **not** handled there,
   stop and report — do not register a lie in the set.
3. Do **not** change `DeleteCoreAsync`, any `[DataClass]` attribute, or
   any test.

## Exit gate (run exactly this, in order)

```bash
dotnet build Kumunita.slnx -c Debug
dotnet exec tests/Kumunita.Web.Tests/bin/Debug/net10.0/Kumunita.Web.Tests.dll \
  --filter "FullyQualifiedName~DataClassCoverageTests"
```

If the runner rejects `--filter`, run the full `Kumunita.Web.Tests.dll`
and confirm **both** `DataClassCoverageTests` facts pass (A03's export
fact too, if A03 has landed). Also run
`python3 tools/society/society-measure.py --check` and
`python3 tools/ux/ux-measure.py --check`; record both exit codes in the
commit message.

## Commit

One commit, only the three eraser files:

```
fix(core): register the 13 DeleteCoreAsync-handled types in the eraser HandledTypes sets — …
```

When done, hand back. Together with A03 this closes both known web reds.
