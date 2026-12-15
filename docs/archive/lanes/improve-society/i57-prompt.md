---
id: i57-prompt
title: "Prompt: IMPROVE-SOCIETY I57 — the guide-sentence rewrites, en batch 3"
tier: archive
kind: plan
status: done
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i56-prompt.md
lane: improve-society
updated: 2026-12-14
landed: 4d5e4b00
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I57** — the plain-language (E8) guide-sentence
> rewrites, en batch 3: the last en guides carrying long sentences, so
> the whole set drops to the plan's ≤ 5 justified survivors. **Done
> when:** every batch-3 file measures 0 (or a documented survivor) and
> `society-measure.py --check` exits 0. **Who is it for:** the next
> coding agent (fresh context). **When to read the rest:** when starting
> I57 — I56 landed at `0ffc19cb` (the en batch-2 rewrites); read the
> plan's Plain-language (E8) section first.
> **Landed:** `4d5e4b00` (2026-12-14) — all 24 batch-3 guides driven
> to 0; the whole `en` set now measures 0 (no survivors). The baseline
> finding (plan says ≤ 5; baseline reads 89) is recorded in the commit
> message.

# Fresh-context prompt: IMPROVE-SOCIETY I57

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](plan-improve-society.md) is merged;
I55 (en batch 1) landed at `99fdb013`, I56 (en batch 2) landed at
`0ffc19cb`. The next unit is **I57**, the third and last of the
plain-language (E8) rewrite batch:

> **I57** — En batch 3: the remaining guides with ≥ 1 long sentence (the
> plan's card says 27; as of I56 the real figure is **24 files, 33 long
> sentences** — verify first, do not assume). **Depends:** —. **Done
> when:** ≤ 5 justified survivors.

The measure is `guide_long_sentences_en` in
[`tools/society/society-measure.py`](../../../../tools/society/society-measure.py)
— sentences over **25 words** in the `en` guide set
(`src/Kumunita.Core/Bootstrap/GuidePages/en/*.md`), code fences,
headings, and list-marker lines excluded. The whole `en` set measures
**33 today** (run `python3 tools/society/society-measure.py --check`
first — do not assume); the baseline record in
`tools/society/society-baseline.json` reads 89. Whether I57 re-bases it
to 5 (or to whatever the survivors leave) is the plan's call — read the
plan's E8 section and the Definition of Done (which says
`guide_long_sentences_en` ≤ 5 at scale A); if ambiguous, record the
finding in the commit message as I56 did.

## Current state you are building on

- **The batch-3 guides to rewrite** (the files still carrying >25-word
  runs as of `0ffc19cb`, with their counts): `accounts` (2), `analytics`
  (2), `announcements` (1), `audience` (2), `being-a-child` (2),
  `bookmarks` (1), `change-password` (2), `date-format` (2),
  `documents` (2), `drafts` (1), `events` (1), `groups` (1), `home` (1),
  `inventory` (1), `members` (2), `my-data` (1), `notifications` (1),
  `page-size` (1), `people` (1), `posts` (1), `settings` (1), `tags` (1),
  `timezone` (2), `todos` (1) — **33 across 24 files**. Verify with a
  per-file count first (a small script mirroring the measure's regexes is
  fine; do not commit it unless the lane wants it).
- **The precedent shape** (commits `99fdb013` and `0ffc19cb`): the
  rewrites kept the facts, the steps, the boundaries, and the links —
  they only broke long sentences into short ones. Mirror that shape.
- **The writing rules** are in
  [`docs/guides/CONVENTIONS.md`](../../../guides/CONVENTIONS.md) (the
  ADR 0042 D2 bar: plain language, the resident's words, sentence case,
  no word-for-word calques). **No content change.**
- **The measure traps** (both hit in I55/I56): the sentence-split regex
  only splits a run after `.!?` followed by `[A-Z0-9"'(]` — a sentence
  starting with `**bold**` (an asterisk) does not match, so two sentences
  joined by `. **Word` count as one long sentence; and an em-dash run
  like `X — a narrow, audited override, not a standing power` joins two
  sentences into one counted run. Break at em dashes and semicolons into
  plain-capital sentences.
- **The de/fr/da guide pages are NOT touched by this unit** — I58
  re-syncs them after I55–I57. Do not "helpfully" rewrite them here,
  and do not add keys.

## Rules

- **En guide bodies only** (`GuidePages/en/*.md`). No code change — no
  service, controller, view, key, or test edit. If a test pins guide
  *content* (not structure) and fails, re-baseline the pin's expected
  string, never the assertion.
- **No new long sentences anywhere in the `en` set** — the measure counts
  the whole set. Count per file before and after.
- **"≤ 5 justified survivors":** aim for 0; a survivor is a run that
  cannot be broken without losing a fact or a link — if you keep one,
  justify it in the commit message (as many as survive must be honestly
  named). I55/I56 drove every targeted file to 0 — that is the expected
  bar.
- **Do not re-base the measure's allowed count in this unit unless the
  plan's arithmetic says so** — if the plan is ambiguous, record the
  finding in the commit message and leave the baseline as-is.
- House comment rule: cite the ADR / the measure's name, never raw unit
  codes like `I57` in code comments (the lane-code ratchet —
  `tools/devx/devx-check.ps1`; devx is GREEN at baseline).

## Gates before you commit

1. `python3 tools/society/society-measure.py --check` → exit 0.
2. `pwsh tools/check.ps1 -Fast` — the red set must be identical to
   baseline (`git stash -u` + re-run; do not assume counts). Note the
   run takes minutes — budget for it.
3. `python3 tools/ux/ux-measure.py --check` → exit 0.

## Commit

One commit, house style (em dash, lane reference):

    docs(guides): the en guide-sentence rewrites, batch 3 — accounts, analytics, announcements, audience, being-a-child, bookmarks, change-password, date-format, documents, drafts, events, groups, home, inventory, members, my-data, notifications, page-size, people, posts, settings, tags, timezone, todos (IMPROVE-SOCIETY I57)

Write the message to a file and commit with `git commit -F <file>`
(never inline `-m` with a long body). Note the before/after
long-sentence counts per file and the whole-set figure; if any survivors
remain, name each one.

After the commit: stamp this file's front matter with `landed: <hash>`.
The following unit is **I58** (the de/fr/da re-sync); write the next
prompt brief.
