---
id: i56-prompt
title: "Prompt: IMPROVE-SOCIETY I56 — the guide-sentence rewrites, en batch 2"
tier: archive
kind: plan
status: done
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i55-prompt.md
lane: improve-society
updated: 2026-12-14
landed: 0ffc19cb
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I56** — the plain-language (E8) guide-sentence
> rewrites, en batch 2: ten guides rewritten so no sentence exceeds
> 25 words. **Done when:** the batch's long-sentence count is driven to
> the plan's target and `society-measure.py --check` exits 0.
> **Who is it for:** the next coding agent (fresh context). **When to
> read the rest:** when starting I56 — I55 landed at `99fdb013` (the
> en batch-1 rewrites); read the plan's Plain-language (E8) section first.
> **Landed:** `0ffc19cb` (2026-12-14) — the ten batch-2 guides driven
> to 0; the whole `en` set sits at 33, the finding on the plan's ≤ 32
> figure is recorded in the commit message.

# Fresh-context prompt: IMPROVE-SOCIETY I56

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](plan-improve-society.md) is merged;
I55 (en batch 1) landed at `99fdb013`. The next unit is **I56**, the
second of the plain-language (E8) rewrite batch:

> **I56** — En batch 2: `security`, `group-settings`, `calendar`,
> `boards`, `admins`, `quiet-hours`, `projects`, `platform`, `pages`,
> `notes` (25). **Depends:** —. **Done when:** ≤ 32.

The measure is `guide_long_sentences_en` in
[`tools/society/society-measure.py`](../../../../tools/society/society-measure.py)
— sentences over **25 words** in the `en` guide set
(`src/Kumunita.Core/Bootstrap/GuidePages/en/*.md`), code fences,
headings, and list-marker lines excluded. **Today the whole `en` set
measures 58** (run `python3 tools/society/society-measure.py --check`
first — do not assume); the baseline record in
`tools/society/society-baseline.json` still reads 89 and is NOT re-based
by this unit (I55 left it at 89 per the plan's ambiguity; the ≤ 32 target
is the post-batch-2 figure — verify against the plan's E8 row, and if
ambiguous, record the finding in the commit message and leave the
baseline alone).

## Current state you are building on

- **The ten guides to rewrite** are in
  `src/Kumunita.Core/Bootstrap/GuidePages/en/`: `security.md`,
  `group-settings.md`, `calendar.md`, `boards.md`, `admins.md`,
  `quiet-hours.md`, `projects.md`, `platform.md`, `pages.md`,
  `notes.md`. The plan's batch 2 counts **25** long sentences across
  them — verify with a per-file count first (a small script mirroring
  `count_guide_long_sentences_en` is fine; do not commit it unless the
  lane wants it). The whole-set figure to beat is 58 today.
- **I55's precedent** (commit `99fdb013`): the batch-1 rewrites kept
  the facts, the steps, the boundaries, and the links — they only broke
  long sentences into short ones. Mirror that shape.
- **The writing rules** are in
  [`docs/guides/CONVENTIONS.md`](../../../guides/CONVENTIONS.md) (the
  ADR 0042 D2 bar: plain language, the resident's words, sentence
  case, no word-for-word calques). **No content change.**
- **A measure trap I55 hit:** the sentence-split regex only splits a
  run after `.!?` followed by `[A-Z0-9"'(]` — a sentence starting with
  `**bold**` (an asterisk) does not match, so two sentences joined by
  `. **Word` count as one long sentence. When a "long sentence" starts
  mid-paragraph at a bold lead-in, rephrase so the next sentence starts
  with a plain capital, or drop the leading bold on that clause.
- **The de/fr/da guide pages are NOT touched by this unit** — I58
  re-syncs them after I55–I57. Do not "helpfully" rewrite them here,
  and do not add keys.

## Rules

- **En guide bodies only** (`GuidePages/en/*.md` for the ten slugs).
  No code change — no service, controller, view, key, or test edit.
  If a test pins guide *content* (not structure) and fails, re-baseline
  the pin's expected string, never the assertion.
- **No new long sentences elsewhere:** the measure counts the whole
  `en` set, so a rewrite that introduces a new >25-word sentence
  elsewhere nets zero. Count per file before and after.
- **Do not re-base the measure's allowed count in this unit unless
  the plan's arithmetic says so** — read the plan's Plain-language
  section and follow it; if the plan is ambiguous, record the finding in
  the commit message and leave the baseline as-is.
- House comment rule: cite the ADR / the measure's name, never raw
  unit codes like `I56` in code comments (the lane-code ratchet —
  `tools/devx/devx-check.ps1`; devx is GREEN at baseline).

## Gates before you commit

1. `python3 tools/society/society-measure.py --check` → exit 0.
2. `pwsh tools/check.ps1 -Fast` — the red set must be identical to
   baseline (`git stash -u` + re-run; do not assume counts).
3. `python3 tools/ux/ux-measure.py --check` → exit 0.

## Commit

One commit, house style (em dash, lane reference):

    docs(guides): the en guide-sentence rewrites, batch 2 — security, group-settings, calendar, boards, admins, quiet-hours, projects, platform, pages, notes (IMPROVE-SOCIETY I56)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note the before/after long-sentence
counts per file and the whole-set figure.

After the commit: stamp this file's front matter with `landed: <hash>`.
The following units are **I57–I58** (en batch 3, then the de/fr/da
re-sync); write the next prompt brief.