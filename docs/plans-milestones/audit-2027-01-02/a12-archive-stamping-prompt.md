---
id: a12-archive-stamping-prompt
title: "A12 — stamp front-matter and tier:archive on the 67 archive docs"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md
  - docs/DOCS-CONVENTIONS.md
  - docs/dev/testing-and-ci.md
lane: audit-2027-01-02
updated: 2027-01-02
---

> **Abstract:** cold-start prompt for unit A12 — give the 17
> front-matter-less archive docs a conforming front-matter and stamp
> all 50 mis-tiered archive docs `tier: archive` (docs-check gates 1
> and 6). **Who is it for:** a clean-slate agent with a ~50K-token
> window. **When to read the rest:** you are dispatched A12 only.

# A12 — archive front-matter and stamping

You are picking up unit **A12** of the audit-remediation lane in
`/home/agent/projects/kumunita`, on branch `development`, measured from
`eb1d8b1e`. The contract is
[`plan-audit-remediation.md`](plan-audit-remediation.md) — read its
§Rules first.

**Read first, in order:**

1. `AGENTS.md` (repo root).
2. `docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md` (§Rules).
3. `docs/DOCS-CONVENTIONS.md` — front-matter schema (the exact fields).
4. One already-correct archive doc as the template, e.g.
   `docs/archive/lanes/improve-society/k00-cold-start-prompt.md`
   (front-matter block only).
5. `tools/docs/docs-check.ps1` gates 1 and 6 (read the code, not just
   the messages): gate 1 requires a YAML front-matter block; gate 6
   scans the first 20 lines for `tier: archive` and fails on any
   `tier: living|reference` inside `docs/archive/`.

## Ground truth (verified 2027-01-02)

- Gate 1 fails on 17 files: `docs/archive/lanes/code-hygiene/` —
  `plan-code-hygiene.md` + `u00-clean-slate-brief.md` + `u01`–`u14-prompt.md`
  (16 files) — and `docs/archive/lanes/improve-sec/is01-prompt.md`.
- Gate 6 fails on 50 files, all under `docs/archive/lanes/improve-sec/`:
  `improve-sec-handoff-notes.md`, `is01`–`is45-prompt.md` (including
  `is27b`, `is34a`, `is34b`, `is38c`), and `plan-improve-sec.md`. Each
  is either stamped `tier: living|reference` or unstamped. The bodies
  are frozen lane history — **edit front-matter only, never body text**.
- Front-matter for the 17: `id:` = the file's slug (e.g.
  `code-hygiene-u01-prompt`), `title:` from the file's first heading
  (or the slug, if it has none), `tier: archive`, `kind: plan`
  (prompts/plan) or `kind: handoff` for the handoff file,
  `status: done`, `audiences: [developer, agent]`,
  `lane: <the lane folder name>`, `updated: 2027-01-02`.
  For the 50 tier fixes: change only the `tier:` line (and add
  `status: done` only if the block lacks a status — check first; do not
  restyle the block).

## What to do

1. Add front-matter to the 17 files (prepend; do not reformat the body).
2. Change `tier:` to `archive` in the 50 files (or insert the line into
   an existing front-matter block if one is present but unstamped).
3. Run the gate and iterate until gates 1 and 6 are `[OK]`. If a file
   has no front-matter and no heading, use the slug as the title and
   move on — do not invent content.

## Exit gate (run exactly this, in order)

```bash
pwsh -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/docs/docs-check.ps1 | grep -E '^(\[FAIL\]|\[OK\]) [16] |^docs-check'
```

Gates 1 and 6 must be `[OK]`; gates 3/4 may still fail (A11/A13). Also
run `python3 tools/society/society-measure.py --check` and
`python3 tools/ux/ux-measure.py --check`; record both exit codes in the
commit message.

## Commit

One commit, only the 67 archive files:

```
docs(archive): stamp front-matter and tier:archive on the 67 mis-stamped archive docs — …
```

When done, hand back.
