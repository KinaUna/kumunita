---
id: i58-prompt
title: "Prompt: IMPROVE-SOCIETY I58 — the de/fr/da guide re-sync"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i57-prompt.md
lane: improve-society
updated: 2026-12-14
landed: 72347954
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I58** — the de/fr/da guide re-sync: bring the three
> machine-written guide languages back in step with the rewritten en
> guides (I55–I57 drove the whole en set to 0 long sentences). **Done
> when:** every de/fr/da guide has heading/section parity with its en
> counterpart and the society gate is green. **Who is it for:** the next
> coding agent (fresh context). **When to read the rest:** when starting
> I58 — I57 landed at `4d5e4b00` (the en batch-3 rewrites); read the
> plan's Plain-language (E8) section first.> **Landed:** `72347954` (2026-12-14) — structure parity verified:
> 0 heading drift and 0 bold-paragraph drift across all four languages
> (45 slugs each); 12 bodies touched (9 da un-bolded leads, 3 fr
> bolded leads). The en-relative vs de/fr/da-absolute link-target
> difference is the documented convention (SeededContentCatalog.cs),
> not drift. Society + ux gates exit 0; check.ps1 -Fast red set
> identical to baseline.
# Fresh-context prompt: IMPROVE-SOCIETY I58

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](../plan-improve-society.md) is merged; I55
(en batch 1) landed at `99fdb013`, I56 (en batch 2) landed at
`0ffc19cb`, I57 (en batch 3) landed at `4d5e4b00`. The whole `en`
guide set now measures **0** long sentences. The next unit is **I58**:

> **I58** — Re-sync de/fr/da guide pages to the rewritten English
> (machine, marked for review per I18's guide). **Depends:** I55–I57.
> **Done when:** parity of headings/sections.

The plan card is one line (see the E8 table at
[`plan-improve-society.md`](../plan-improve-society.md)); the "done
when" is **parity of headings/sections** — not a sentence-length target.
The society measure counts only the `en` set
(`guide_long_sentences_en`), so the de/fr/da bodies are NOT measured by
`society-measure.py`; the gate that matters here is that the measure
still passes (it will — the en set is untouched) and that the three
languages carry the same structure as en.

## Current state you are building on

- **The guide sets are parallel**: `src/Kumunita.Core/Bootstrap/GuidePages/`
  holds `en`, `de`, `fr`, `da` — each with **46 `.md` files** (same
  file-name set in all four languages, verified at `4d5e4b00`), plus a
  per-language `order.json`. `parent-map.json` lives once at the root
  (the en set owns the map; the seeded-content catalog reads it for all
  languages — see `src/Kumunita.Core/Bootstrap/SeededContentCatalog.cs`).
- **The en bodies were rewritten across I55–I57** — sentences broken to
  ≤ 25 words, em-dash runs split, bold-led paragraphs reworded where the
  measure's split regex would otherwise join runs. The de/fr/da bodies
  still mirror the **pre-rewrite** en text (they were machine-written
  from the older en bodies — E7 in the plan's Evidence table).
- **The rewrite shape to mirror** (commits `99fdb013`, `0ffc19cb`,
  `4d5e4b00`): facts, steps, boundaries, and links unchanged; only
  sentence structure changed. The de/fr/da re-sync is a *translation
  sync*: each language's body should carry the same headings, the same
  bold-led paragraphs, the same links, in that language's own words.
- **The machine-written status is expected and fine** — the plan's D7
  decision is "mark, surface, guide": machine output is acceptable as a
  baseline because the unreviewed-key list (I15–I18) surfaces what needs
  native review. Do **not** attempt to make de/fr/da read as native; do
  **not** add a review marker to the guide bodies themselves unless the
  plan says so (it doesn't — the marker lives in the admin languages
  surface, not the guide text).
- **The writing rules** are in
  [`docs/guides/CONVENTIONS.md`](../../guides/CONVENTIONS.md) (the ADR
  0042 D2 bar). For de/fr/da the bar is parity of structure with en, in
  the language's own idiom — not a word-for-word calque of the en
  rewrites.

## Rules

- **de/fr/da guide bodies only** (`GuidePages/{de,fr,da}/*.md`). No
  code change — no service, controller, view, key, or test edit. No new
  keys. Do not touch the `en` set (it is at 0 and must stay there). Do
  not touch `order.json` or `parent-map.json` unless a file-name parity
  check shows a drift (verify first; as of `4d5e4b00` all four sets hold
  the same 46 slugs).
- **Parity means structure**: for each slug, the de/fr/da body should
  carry the same `## ` heading, the same bold-led paragraph count, and
  the same link targets as the en body. Sentence length in de/fr/da is
  not measured — do not chase a word count there; chase the structure.
- **Links stay identical**: every `[text](/pages/system/help/...)` or
  relative link in an en body must appear in the de/fr/da body with the
  same target (the link text is translated; the target is not).
- **No content change beyond the sync**: if an en body gained or lost a
  fact during I55–I57 (it shouldn't have — the rewrites kept facts),
  mirror it; do not invent new facts.

## Gates before you commit

1. `python3 tools/society/society-measure.py --check` → exit 0 (the en
   set is untouched, so this should already pass — run it anyway; do not
   assume).
2. `pwsh tools/check.ps1 -Fast` — the red set must be identical to
   baseline (`git stash -u` + re-run; do not assume counts). Note the
   run takes minutes — budget for it.
3. `python3 tools/ux/ux-measure.py --check` → exit 0.
4. A structure-parity check of your own making is fine (a small script
   comparing heading counts / bold-led paragraph counts / link targets
   per slug across the four languages); do not commit it unless the lane
   wants it.

## Commit

One commit, house style (em dash, lane reference):

    docs(guides): the de/fr/da guide re-sync to the rewritten en bodies (IMPROVE-SOCIETY I58)

Write the message to a file and commit with `git commit -F <file>`
(never inline `-m` with a long body). Note the parity method used and
the file counts touched (should be 3 × 46 = 138 bodies, minus any slug
that was already in parity).

After the commit: stamp this file's front matter with `landed: <hash>`.
Check the plan's E8 table for what comes after I58 (the lane's next
unit); write the next prompt brief.