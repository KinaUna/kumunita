---
id: f16a-prompt
title: "Prompt: IMPROVE-SOCIETY F16a — the consent record survives its requester"
tier: archive
kind: plan
status: proposed
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-fix.md
  - docs/adr/0308-managed-accounts-and-helpers.md
lane: improve-society-fix
updated: 2026-12-20
landed: 97c17757
---

> **Abstract:** copy-ready prompt for a fresh-context agent implementing
> IMPROVE-SOCIETY **F16a** — FD7 part 2 of the data-rights seam:
> `ManagedAccountRequest` moves from delete to pseudonymize in
> `ResidentAccountRowsEraser` (the blocks 10–12 shape), and is erased
> with the managed account instead. **Who is it for:** the next coding
> agent of the fix round. **When to read the rest:** when starting
> F16a — read this whole file, then the plan's "Rules for every F unit"
> section.

# Fresh-context prompt: IMPROVE-SOCIETY F16a

You are working in the Kumunita repository (`.NET 10`; Marten +
Wolverine; server-rendered Razor). Start from `development` and **note
the commit you start from** — F15 landed as `bc52d5e4`, stamped as
`454941b2`. Your baseline is whatever `development` is at the time you
start; say so in the commit body.

The plan is
[`plan-improve-society-fix.md`](plan-improve-society-fix.md).
**F01–F06, F08–F15 are landed (F07 was dropped — FD5).** Your unit is
F16a (plan's units table, F16a row, FD7 line 59). Do not touch
F16b/F16c's data-rights seam, F13's missing units, or any view.

## What changes (plan F16a row — FD7 part 2)

The consent record (attestation, dates, approving admin) must survive
its requester, pseudonymised under audit retention, and be removed
only when the managed account itself is erased. Today block 16
deletes it with the requester.

- **`ResidentAccountRowsEraser.cs`** — replace
  `EraseManagedAccountRequestsAsync` (block 16) with
  `PseudonymizeManagedAccountRequestsAsync`, in the same position in
  `EraseAsync` and the same shape as blocks 10–12: query
  `RequesterId == residentSubjectId`, set
  `RequesterId = $"deleted:{residentSubjectId}"`, `session.Store(row)`,
  return the count. The row stays; only the requester's identity is
  tombstoned. Update the block 16 comment and the `HandledTypes`
  entry comment (still `typeof(ManagedAccountRequest)`, now
  pseudonymized).
- **`ManagedAccountRequest.cs`** — flip its `[DataClass]` from
  `Erasure.Delete` to `Erasure.Pseudonymize` with
  `principalField: "RequesterId"` and a reason citing ADR 0308 D2 /
  FD7. `ExportScope.Never` and the kind stay.
- **Erase with the managed account.** Add the delete half: when the
  managed account's own erasure runs, the request row(s) that produced
  it are deleted. See the open question below — this half is not yet
  fully specified by the row.

## Open question — ask, don't decide

`ManagedAccountRequest` has **no managed-account id field**: the
business key is `RequesterId` and `DisplayName` is the requested
person's name, so nothing links a request row to the account the
approve lane created. How should the managed-account erasure find
its row? The natural shape is a nullable `ManagedAccountId` set in
the approve lane (`ManagedAccountService.cs`), then a delete query
on it — but that adds a field and a write the plan row does not
mention. If the approve lane supports that cleanly, do it and record
the decision in the commit body; if it does not, **stop and ask Per**
— do not invent a `DisplayName` match or a grant lookup as a proxy.

## Test-first rule

Write the tests **first** and watch them fail on the current gate,
then make them green. Flip
`DeleteAccountRowsTests.DeleteAccount_ManagedAccountRequest_Removed`
(≈:489): erasing the requester now keeps the row with `RequesterId`
tombstoned to `deleted:{id}` and attestation/dates/`ResolvedBy`
intact. Add: erasing the managed account deletes the row (per
whichever link you settled above). Keep the existing
`SecGate/DataClassCoverageTests` green — it pins `[DataClass]`
agreement with `HandledTypes`.

## Rules (from the plan — they apply to every F unit)

- Start from `development`, note the commit you started from, **one
  commit per unit** (plus the docs(plans) prompt commit, if you add
  one — the F12c/F12d/F15 precedent is to commit this prompt file
  first, then the fix, then the landed stamp).
- **≤ ~5 files plus tests.** Read only the files named here (+ the
  plan's units table row and FD7). No scope creep into F16b/F16c/F13.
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

- `docs/archive/lanes/improve-society/plan-improve-society-fix.md` — F16a row
  (≈line 111) and FD7 (≈line 59).
- `src/Kumunita.Core/Identity/ResidentAccountRowsEraser.cs` —
  blocks 10–12 (pseudonymize shape), block 16, `HandledTypes`.
- `src/Kumunita.Core/UserInfo/ManagedAccountRequest.cs` — the
  `[DataClass]` and the fields (note: no managed-account id).
- `src/Kumunita.Core/Privacy/DataClassAttribute.cs` — the `Erasure`
  enum and the pseudonymize-requires-`principalField` invariant.
  (The plan row's `Privacy/Erasure.cs` pointer is stale — no such
  file; the enum lives here.)
- `src/Kumunita.Core/UserInfo/ManagedAccountService.cs` — the approve
  lane, for the open question above.
- `tests/Kumunita.Core.Tests/DeleteAccountRowsTests.cs` (≈:489) and
  `tests/Kumunita.Web.Tests/SecGate/DataClassCoverageTests.cs`.

## Done when

1. Block 16 pseudonymizes `RequesterId` (blocks 10–12 shape) and the
   `[DataClass]` agrees (`Erasure.Pseudonymize`,
   `principalField: "RequesterId"`).
2. The managed-account erasure deletes the request row that produced
   it — link decided per the open question, recorded in the commit
   body.
3. The flipped + new tests are green and failed before the fix.
4. `pwsh tools/check.ps1 -Fast` red set identical to baseline; both
   measure gates exit 0; `tools/devx/devx-check.ps1` green.

## Commit

    fix(core): the consent record survives its requester, pseudonymised (IMPROVE-SOCIETY F16a)

Write the message to a file and commit with `git commit -F <file>`
(never inline `-m` with a long body). In the body: the commit you
started from, the surfaces covered, how the test failed before the
fix, and the managed-account link decision.

After the commit, stamp this file's front matter `landed: <hash>`
and commit that stamp (the lane's convention). Then consult the
plan's "Suggested order" for the next unit (F16b, the data-rights
request seam) — its prompt is a separate file; do not start it here.
