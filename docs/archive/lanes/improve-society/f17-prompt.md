---
id: f17-prompt
title: "Prompt: IMPROVE-SOCIETY F17 — docs truth pass"
tier: archive
kind: plan
status: proposed
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-fix.md
  - docs/adr/0308-managed-accounts-and-helpers.md
  - docs/SECURITY-AUDIT.md
lane: improve-society-fix
updated: 2026-12-21
landed: ae768c8c
---

> **Abstract:** copy-ready prompt for a fresh-context agent doing
> IMPROVE-SOCIETY **F17** — the docs-only truth pass over the fix
> round (handoff note, SECURITY-AUDIT §3, ADR 0308 consequences, and
> the helping-a-neighbor guide). **Who is it for:** the next coding
> agent of the fix round. **When to read the rest:** when starting F17
> — read this whole file, then the plan's "Rules for every F unit"
> section.

# Fresh-context prompt: IMPROVE-SOCIETY F17

You are working in the Kumunita repository (`.NET 10`; Marten +
Wolverine; server-rendered Razor). Start from `development` and
**note the commit you start from** — F13 landed as `037bb120` (its
stamp is `90a0c065`; the docs-index follow-up is `2a2dacef`). Your
baseline is whatever `development` is at the time you start; say so
in the commit body.

The plan is
[`plan-improve-society-fix.md`](plan-improve-society-fix.md).
**F01–F06, F08–F16c and F13 are landed (F07 was dropped — FD5).**
Your unit is F17 (plan's units table, F17 row). **Docs only — no code
changes.** Do not start F99's cold read.

## What changes (plan F17 row — one commit per file)

Re-read each file against the landed fix and correct every claim
that no longer traces to a commit or test. Verify, don't assume:
`git log --oneline` for the F-units and `grep` for the code claims.

1. **Handoff note** — `docs/archive/lanes/improve-society/improve-society-handoff-notes.md`:
   fix the ledger, the "known reds carried" section, and the
   justified-survivor claim. The fix round closed the seams the
   verification found (S1–S5, M1–M7); F13 landed I09, I10, I15–I18.
2. **SECURITY-AUDIT §3** — `docs/SECURITY-AUDIT.md`, rows **F4/F5**:
   re-read them against FD1 (no marker ⇒ no grant, always-on removed)
   and FD2 (`AuthorId` = managed account, `ActedById` = helper). F4's
   "confirmed as designed" and F5's "storage half landed" predate
   F01–F06; restate them against the fixed behaviour, keeping the
   original finding visible (this is a re-read, not an erasure).
3. **ADR 0308 consequences** — `docs/adr/0308-managed-accounts-and-helpers.md`:
   record (a) the always-on read removed (FD1), (b) the single
   `IActingAuthorship` seam and the `_Byline`-resolves-the-name
   (FD3/FD4), (c) FD5: no migration — "Acting as" was never used on a
   deployed `development` build, (d) FD7: admin-run data rights on
   request and the consent record pseudonymised.
4. **Helping a neighbor** — `src/Kumunita.Core/Bootstrap/GuidePages/{en,de,fr,da}/helping-a-neighbor.md`
   (and `docs/governance/managed-accounts.md` if it repeats a claim):
   check the text against the fixed behaviour — switching is required
   to act (no always-on standing), writes are "as {managed}" with
   "· via {helper}", scope is enforced per action, and a helper can
   request data rights but never export or delete. Fix in all four
   languages; guide pages are parity-pinned.

## Rules (from the plan — they apply to every F unit)

- **One commit per file**, `docs(<area>): <what> (IMPROVE-SOCIETY F17)`
  (write the message to a file, `git commit -F`).
- **Cite ADRs, never unit codes** in prose where the ADR states it.
  Run `pwsh tools/devx/devx-check.ps1` and keep it green; regenerate
  `docs/dev/code-map.md` if a doc move changes the map.
- **Doc conventions** ([`docs/DOCS-CONVENTIONS.md`](../../../DOCS-CONVENTIONS.md)):
  front-matter, abstract, links, archive tier rules. Guide edits must
  keep sentences ≤ 25 words in `en` (`society-measure.py --check`).
- **Open questions are asked, not decided.** A `// TODO ❓` is a
  question for Per: stop at it and ask. Don't resolve it "per the
  don't-pause rule".
- Gates: `pwsh tools/check.ps1 -Fast` red set identical to baseline
  (stash and re-run, compare violation SETS, not exit codes);
  `python3 tools/society/society-measure.py --check` and
  `python3 tools/ux/ux-measure.py --check` exit 0.

## Done when

Each of the four files matches the landed behaviour, every claim is
traceable to a commit or test, the gates above pass, and this file's
front matter is stamped `landed: <last-hash>` (one final commit).

## Commit

After the four commits, stamp this file's front matter `landed:
<last-hash>` and commit that stamp (the lane's convention). Then
consult the plan's "Suggested order" for the next unit (F99, the cold
read) — its prompt is a separate file; do not start it here.
