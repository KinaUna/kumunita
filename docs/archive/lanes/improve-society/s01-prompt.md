---
id: s01-prompt
title: "Prompt: IMPROVE-SOCIETY S01 — the CI gate step"
tier: archive
kind: plan
status: done
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/s00-prompt.md
  - docs/dev/testing-and-ci.md
lane: improve-society
updated: 2026-11-22
---

> **Abstract:** copy-ready prompt for a fresh agent implementing IMPROVE-SOCIETY
> **S01** — the second unit: a CI step that runs
> `python3 tools/society/society-measure.py --check`, next to the existing
> `ux-measure` step. One job in one workflow file; no product code.
> **Who is it for:** the next coding agent (fresh context). **When to read
> the rest:** when starting S01 (S00 must be landed first — the script and
> baseline it runs).

# Fresh-context prompt: IMPROVE-SOCIETY S01

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](plan-improve-society.md) is merged; **S00 is
landed** (`tools/society/society-measure.py` + `tools/society/society-baseline.json`
exist and run green). The next unit is **S01** (the plan's "Lane" table):

> **S01** — **Gate**: report-only CI step
> `python3 tools/society/society-measure.py --check` next to the
> `ux-measure` step.
> **Done when:** CI prints the table; a raised count fails locally.

The pattern to copy is the `ux-report` job in
[`.github/workflows/ci.yml`](../../../../.github/workflows/ci.yml) (IMPROVE-UX
X01): a `runs-on: ubuntu-latest` job, one checkout, one `python3` run.
This is **CI-wiring only** — do not touch product code, the measure
script, or the baseline.

## The deliverable

Add one job to `.github/workflows/ci.yml`, immediately after the
`ux-report` job (the two measurement jobs sit together):

```yaml
  # IMPROVE-SOCIETY S01 — report-only; the society ratchet prints the
  # measurements table and fails if a tracked count exceeds baseline.
  society-report:
    runs-on: ubuntu-latest
    steps:
      - name: Checkout
        uses: actions/checkout@fbc6f3992d24b796d5a048ff273f7fcc4a7b6c09 # v5

      - name: Report society measurements
        run: python3 tools/society/society-measure.py --check
```

Notes on the two differences from `ux-report`, both deliberate:

- **The run line carries `--check`.** The plan says the step is
  "report-only" (it only prints a table — it changes no files and gates
  nothing in the PR's *decision* sense, same as `ux-report`), but its
  **local contract** is that a raised count **fails** — that is what
  `--check` gives (exit 1 with the failing categories named, exactly the
  behaviour `ux-measure.py --check` has). The S01 card's two halves —
  "CI prints the table" and "a raised count fails locally" — are both
  met by this one line.
- **No `fetch-depth: 0`.** The society script reads its baseline from the
  working tree (like the UX script), not off the PR's base ref — unlike
  the `code` job's ratchet. Match the `ux-report` checkout, plain.

## Gates before you commit

1. **Local happy path:** `python3 tools/society/society-measure.py --check`
   → exit 0, prints the table. (Proves the CI step will go green.)
2. **Local failure path:** temporarily **lower** one baseline ceiling in
   `tools/society/society-baseline.json` below the measured value (e.g. set
   `html_lang_static` to 0 while the layout still has the static
   `lang="en"`), re-run `--check` → it must **fail** with the category
   named on stderr. Restore the baseline byte-for-byte
   (`git checkout -- tools/society/society-baseline.json`) and re-run →
   exit 0 again.
3. **Workflow sanity:** the file must still parse as YAML —
   `python3 -c "import yaml,sys; yaml.safe_load(open('.github/workflows/ci.yml'))"`
   (or `python3 -c "import json"` against the same after a
   `yaml→json` round-trip) → no error.
4. **Scope:** `git diff --name-status` shows exactly
   `M  .github/workflows/ci.yml` and nothing else.

## Commit

One commit, house style:

    feat(gates): society CI step — society-report job next to ux-report (IMPROVE-SOCIETY S01)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body).
