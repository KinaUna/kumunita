---
id: i55-prompt
title: "Prompt: IMPROVE-SOCIETY I55 — the guide-sentence rewrites, en batch 1"
tier: archive
kind: plan
status: done
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i52-prompt.md
lane: improve-society
updated: 2026-12-14
landed: 99fdb013
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I55** — the plain-language (E8) guide-sentence
> rewrites, en batch 1: seven guides rewritten so no sentence exceeds
> 25 words, and the `guide_long_sentences_en` measure **lowered**.
> **Done when:** the seven guides' long-sentence count is at or below
> the re-based figure and `society-measure.py --check` exits 0.
> **Who is it for:** the next coding agent (fresh context). **When to
> read the rest:** when starting I55 — I52 landed at `e64e16de` (the
> governance guidance docs); read the plan's Plain-language (E8)
> section first.

# Fresh-context prompt: IMPROVE-SOCIETY I55

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](plan-improve-society.md) is merged and the
managed-account cluster is complete (I31–I52 landed). The next unit is
**I55**, the first of the plain-language (E8) rewrite batch:

> **I55** — Rewrite long sentences, en batch 1: `kiosk`,
> `deleting-an-account`, `child-accounts`, `translator`, `moderators`,
> `directory`, `communities` (32). **Depends:** —. **Done when:**
> count ≤ 57, re-based.

The measure is `guide_long_sentences_en` in
[`tools/society/society-measure.py`](../../../../tools/society/society-measure.py)
— sentences over **25 words** in the `en` guide set
(`src/Kumunita.Core/Bootstrap/GuidePages/en/*.md`), code fences,
headings, and list-marker lines excluded. The baseline check compares
against the count recorded in the script's own baseline; **today the
gate allows 89** (run `python3 tools/society/society-measure.py --check`
first — do not assume; the plan says "count ≤ 57" for this unit's target,
which is the post-batch-1 figure after all three en batches land:
57 = 89 − batch1(32) or the plan's arithmetic — verify against the
plan's E8 section before you re-base anything).

## Current state you are building on

- **The seven guides to rewrite** are in
  `src/Kumunita.Core/Bootstrap/GuidePages/en/`: `kiosk.md`,
  `deleting-an-account.md`, `child-accounts.md`, `translator.md`,
  `moderators.md`, `directory.md`, `communities.md`. The plan's batch
  1 counts **32** long sentences across them — verify with a per-file
  count first (a small script mirroring `count_guide_long_sentences_en`
  is fine; do not commit it unless the lane wants it).
- **The writing rules** are in
  [`docs/guides/CONVENTIONS.md`](../../../guides/CONVENTIONS.md) (the
  ADR 0042 D2 bar: plain language, the resident's words, sentence
  case, no word-for-word calques). A rewrite keeps the facts and the
  steps — it only breaks long sentences into short ones. **No content
  change:** the same actions, the same boundaries, the same links.
- **`child-accounts.md` was touched by I52's shape precedent** — read
  it before rewriting; the "· via" managed-account vocabulary now
  exists and must not be confused with the guardian lane's controls.
- **The de/fr/da guide pages are NOT touched by this unit** — I58
  re-syncs them after I55–I57. A de/fr/da page carrying a long
  sentence is expected; do not "helpfully" rewrite them here, and do
  not add keys.

## Rules

- **En guide bodies only** (`GuidePages/en/*.md` for the seven slugs).
  No code change — no service, controller, view, key, or test edit.
  If a test pins guide *content* (not structure) and fails, re-baseline
  the pin's expected string, never the assertion.
- **No new long sentences elsewhere:** the measure counts the whole
  `en` set, so a rewrite that introduces a new >25-word sentence
  elsewhere nets zero. Count per file before and after.
- **Do not re-base the measure's allowed count in this unit unless
  the plan's arithmetic says so** — the plan row says "count ≤ 57,
  re-based"; that re-base happens when the plan's E8 row says so
  (likely after batch 3 / I57, or here if the plan's 57 is the
  batch-1 target — read the plan's Plain-language section and follow
  it; if the plan is ambiguous, record the finding in the commit
  message and leave the baseline at 89).
- House comment rule: cite the ADR / the measure's name, never raw
  unit codes like `I55` in code comments (the lane-code ratchet —
  `tools/devx/devx-check.ps1`; devx is GREEN at baseline).

## Gates before you commit

1. `python3 tools/society/society-measure.py --check` → exit 0 (the
   count at or below whatever the plan's E8 row pins).
2. `pwsh tools/check.ps1 -Fast` — the red set must be identical to
   baseline (`git stash -u` + re-run; do not assume counts).
3. `python3 tools/ux/ux-measure.py --check` → exit 0.

## Commit

One commit, house style (em dash, lane reference):

    docs(guides): the en guide-sentence rewrites, batch 1 — kiosk, deleting-an-account, child-accounts, translator, moderators, directory, communities (IMPROVE-SOCIETY I55)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note the before/after long-sentence
counts per file.

After the commit: stamp this file's front matter with `landed: <hash>`.
The following units are **I56–I58** (en batches 2–3, then the
de/fr/da re-sync); write the next prompt brief.
