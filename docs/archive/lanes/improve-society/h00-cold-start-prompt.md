---
id: h00-cold-start-prompt
title: "H00 — cold-start prompt for the IMPROVE-SOCIETY round-5 implementation agent"
tier: archive
kind: plan
status: done
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-h.md
updated: 2026-12-31
---

# H00 — the cold-start prompt

Give this to the first clean-slate, fresh-context agent to begin implementation.
Replace the head SHA if `development` has moved (`cafecd6f` at write time).

---

You are picking up IMPROVE-SOCIETY round 5 in `/home/agent/projects/kumunita`,
on branch `development` at `cafecd6f` (verify with
`git log --oneline -1`; if it has moved, stop and re-read the plan against the
new head).

**Read first, in this order, before touching any code:**

1. `AGENTS.md` (repo root) — commands, conventions, doc-sync rules.
2. `docs/archive/lanes/improve-society/plan-improve-society-h.md` — your whole mission.
   Start with **H01a**.
3. The round-3 rules it inherits:
   `docs/archive/lanes/improve-society/plan-improve-society-g.md`
   ("Rules for every G unit").
4. `docs/adr/0308-managed-accounts-and-helpers.md` and ADR 0307 D3.

**Your first unit is H01a** — make check-in work as the managed person (HD1):
`CheckInAsync`'s holder branch in
`src/Kumunita.Core/.../Inventory/InventoryService.cs` resolves the editor
through `Authorization/ActingAuthorship.cs` (`ResolveEditorAsync`) and compares
inline with `open.BorrowerId` / `item.CurrentHolderId`; replace the private
plain-identity `IsAuthorAsync` with inline comparisons and correct its comment.
Test written first, seen failing: helper borrows as Ingrid, then returns as
Ingrid → open checkout closed, one Allow `delegation.edit` row;
`inventory.checkout` unticked → refused; not acting → helper can't return
Ingrid's loan.

**Rules that bind every unit** (plan file, "Rules for every H unit"): one
commit; ≤ ~5 files plus tests; a test that crosses the seam it fixes, written
first and seen failing; a `// TODO ❓` is asked, not decided; "pre-existing"
must be proved against the ledger. **Report every gate**: each commit lists the
exit code of `society-measure.py --check` **and** `ux-measure.py --check`. An
unreported red counts as a defect.

**After H01a:** H01b (Web, render test for the Return action while acting) →
H02 (re-base `bare_status` 721→725 with reason lines, per HD3, following the
G06 precedent) → H03 (gates that can't drift — **blocked on HD2**: the
`// TODO ❓` in H03 needs Per's answer before you implement; ask, don't
decide) → H04 (fix `SecurityTxtResponseTests.SecurityTxt_ReturnsValidFields`,
red since `31b1d2d6`, then remove its `tools/known-reds.json` entry) → H99
(cold read on a running instance, per the plan's Done-when).

**Commit style:** conventional commits, em dash between feature and detail,
e.g. `fix(core): check-in as the managed person closes the helper's open
checkout (HD1)`. Use `git commit -F <file>` for multi-line bodies, not inline
`-m`.

Don't pause mid-unit to check in; stop only on a real blocker (an error, a
missing file, HD2's open decision, or anything destructive). When the round is
done, the plan's Definition of Done is the checklist — and if anything fails at
H99, the close is held, honestly.