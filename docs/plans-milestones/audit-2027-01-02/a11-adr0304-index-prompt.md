---
id: a11-adr0304-index-prompt
title: "A11 — trim ADR 0304 under the 250-line cap and index ADRs 0305/0306"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md
  - docs/DOCS-CONVENTIONS.md
  - docs/adr/0304-email-invitations.md
  - docs/adr/0305-friendly-status-page.md
  - docs/adr/0306-operator-instance-status.md
lane: audit-2027-01-02
updated: 2027-01-02
---

> **Abstract:** cold-start prompt for unit A11 — trim
> `docs/adr/0304-email-invitations.md` (345 lines) to ≤250 and add the
> missing 0305/0306 rows to the ADR index. **Who is it for:** a
> clean-slate agent with a ~50K-token window. **When to read the rest:**
> you are dispatched A11 only.

# A11 — ADR 0304 trim + ADR index

You are picking up unit **A11** of the audit-remediation lane in
`/home/agent/projects/kumunita`, on branch `development`, measured from
`eb1d8b1e`. The contract is
[`plan-audit-remediation.md`](plan-audit-remediation.md) — read its
§Rules first.

**Read first, in order:**

1. `AGENTS.md` (repo root).
2. `docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md` (§Rules).
3. `docs/DOCS-CONVENTIONS.md` — §The ADR cap (Status/Context/Decision/
   Consequences stay; options analysis, test lists, implementation
   notes move out).
4. `docs/adr/0304-email-invitations.md` — the whole file (345 lines).
5. `docs/adr/0305-friendly-status-page.md` and
   `docs/adr/0306-operator-instance-status.md` — front-matter + first
   decision section only (for the index rows).
6. `docs/adr/README.md` — the rows for 0304, 0307, 0308 (the format to
   copy) and the "updated:" line.

## Ground truth (verified 2027-01-02)

- docs-check gate 3 fails on exactly one ADR: `0304-email-invitations.md`
  (345 lines > 250). improve-check gate `b` fails: 308 ADR files on disk,
  306 index rows; missing `0305`, `0306` (0304, 0307, 0308 are present).
- The index row format is a table row: number linked to its slug file,
  a one-line summary, then the status. The summary should paraphrase
  the ADR's own title/decision, not invent new claims.
- Trimming must not lose decisions: any material moved out of 0304 goes
  to a linked design doc or, if none exists, to
  `docs/design/adr-handoffs.md` (check it first — if the material fits
  its existing structure, append there; otherwise create a short design
  doc under `docs/design/` named after the ADR and link it from 0304's
  `related:`). **Never delete a decision**; never renumber.

## What to do

1. Trim 0304 to ≤250 lines (target ~240 for margin): keep front-matter,
   Status, Context (forces only), Decision, Consequences; move options
   analysis / test lists / implementation notes out as above.
2. Add index rows for 0305 and 0306 in numeric order, between 0304 and
   0307. Bump `docs/adr/README.md`'s `updated:` to 2027-01-02 (and the
   "289 architecture decision records" count in its Abstract only if
   the real count changed — it did not; 308 files).
3. Do not touch any other ADR or doc (A13 owns broken links; if your
   trim breaks a link *you* introduced, fix it here).

## Exit gate (run exactly this, in order)

```bash
pwsh -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/docs/docs-check.ps1 | grep -E '^(\[FAIL\]|\[OK\]) 3 |^docs-check'
pwsh -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/docs/improve-check.ps1 | grep -E '^\[FAIL\] b|^\[OK\]   b|^improve-check'
wc -l docs/adr/0304-email-invitations.md
```

Gate 3 and improve-check `b` must be `[OK]`; the ADR must be ≤250 lines.
Other gates may still fail (A12/A13 scope) — that is expected. Also run
`python3 tools/society/society-measure.py --check` and
`python3 tools/ux/ux-measure.py --check`; record both exit codes in the
commit message.

## Commit

One commit, only `docs/adr/0304-email-invitations.md`,
`docs/adr/README.md`, and (only if needed) the handoff/design doc you
moved material into:

```
docs(adr): trim 0304 under the 250-line cap and index ADRs 0305/0306 — …
```

When done, hand back.
