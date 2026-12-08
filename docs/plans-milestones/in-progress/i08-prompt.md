---
id: i08-prompt
title: "Prompt: IMPROVE-SOCIETY I08 — skip-to-content link"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/i07-prompt.md
  - tools/society/society-measure.py
lane: improve-society
updated: 2026-12-08
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I08** — the skip-to-content link (E9). **I07 is landed**
> (`a28082c7`): batch-3 views carry the authored language; `ugc_render_no_lang`
> sits at **9** (the wiring floor + one justified survivor, `Notes/Index`). The
> measure's `truth_skip_link` already exists and measures **false** — the gate
> is waiting for this unit. Do not widen scope.
> **Who is it for:** the next coding agent (fresh context). **When to read
> the rest:** when starting I08 (S00/S01/I01–I07 landed; the gates run green).

# Fresh-context prompt: IMPROVE-SOCIETY I08

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](../plan-improve-society.md) is merged; **S00/S01/
I01–I07 are landed** (the society/ux gates exist and run green; `<html
lang>`/`<html dir>` render; `TextDirection.For(code)` is the single direction
source; `_MentionRenderer` wraps authored content; the batch-3 surfaces carry
the authored language where the doc stores one). The next unit is **I08**:

> **I08** — Skip link: first focusable `<a href="#main" class="visually-hidden-focusable">` + `id="main"` on `<main>`; `layout.skip_to_content` key; test. **Read first:** `_Layout.cshtml`. **Depends:** —. **Done when:** `skip_link` true; in `expect`.

Current state you are building on:

- `Views/Shared/_Layout.cshtml:590` renders `<main role="main" class="pb-3">`
  — **no `id="main"` yet, and no skip link anywhere in the layout** (the
  measure's `truth_skip_link` regex is `visually-hidden-focusable|skip[\s_-]?to`
  over the layout source; it measures false today).
- The key namespace for layout/a11y strings is `layout.*` / `a11y.*` in
  `src/Kumunita.Core/Localization/Keys/{en,de,fr,da}/*.json` (one JSON per
  namespace; en is the floor). The card names the key
  `layout.skip_to_content` — check whether a `layout.json` namespace file
  exists or whether the key belongs in an existing one (e.g. `a11y.json`);
  follow whichever shape the neighbours use, and add the key to **all four
  languages** (de/fr/da machine-written — after I15/I17 they land in the
  unreviewed list automatically, so no review ceremony is needed now).
- The house test idiom for a layout contract is
  `tests/Kumunita.Web.Tests/Localization/HtmlLangAttributeTests.cs` (I01):
  a **structural pin** (regex the layout source for the contract) plus, where
  a seam exists, a behavioural pin. A skip link is pure markup — the
  structural pin is the whole test; no TestServer harness exists in the Web
  suite.

Your work:

1. **The link.** First focusable element in the layout:
   `<a href="#main" class="visually-hidden-focusable">` with the localized
   label through the `<kw-l>` TagHelper (key `layout.skip_to_content`);
   `<main role="main" id="main">` — the `id` makes the anchor target. The
   link must be the **first** focusable in tab order (before the nav), and
   must not change the visual layout when unfocused (that is what
   `visually-hidden-focusable` is for — verify the class exists in
   `wwwroot/css`; Bootstrap 5 ships it, but confirm the layout's CSS stack
   actually loads it).
2. **The keys.** `layout.skip_to_content` in en/de/fr/da (de/fr/da
   machine-written). If the closed-set pin `KnownTranslationKeys.cs` covers
   layout keys, add it there too — check what the gate
   `tools/docs` / the translation-parity test expects before assuming.
3. **The test.** A structural pin in the house idiom (a new small test
   class, or extend the I01 class — your call, note it in the commit
   message): the layout source carries the skip link targeting `#main`, and
   `<main>` carries `id="main"`.
4. **Flip the gate.** Add `"skip_link": true` to
   `tools/society/society-baseline.json` `expect` and update its
   `generated_from` note (the I03 entry is the precedent — one sentence,
   dated, naming the unit and commit). `society-measure.py --check` must
   exit 0 with the flipped expectation.

## Rules

- **One seam, ≤ ~5 files** (plus the translation JSON and the baseline flip).
  No Core changes beyond a translation-key registration if the closed set
  demands it; no new views; no CSS beyond confirming the utility class
  resolves.
- The link is **server-rendered markup only** (no inline `on*`, no
  `<script>` — the SecGate rule).
- Do not touch `_Layout.cshtml`'s other I01/I03 wiring (`lang`, `dir`,
  `effLang`) — that is landed and pinned.

## Gates before you commit

1. `python3 tools/society/society-measure.py --check` → exit 0 (with
   `skip_link` flipped true in `expect`; `ugc_render_no_lang` stays 9).
   `python3 tools/ux/ux-measure.py --check` → exit 0.
2. `pwsh tools/check.ps1 -Fast` — pre-existing reds are NOT yours (at I07
   `a28082c7` the loop fails web/docs/code; verify by `git stash -u` +
   re-run that the red set is identical with and without the change — the
   code step's violation count must stay at 35).
3. `git diff --name-status HEAD` shows only `_Layout.cshtml`, the keys
   JSON, at most one test file, and `tools/society/society-baseline.json`.
   Nothing else.

## Commit

One commit, house style (em dash, lane reference):

    feat(web): skip-to-content link — first focusable jumps to #main (IMPROVE-SOCIETY I08)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note the flipped `expect` entry in the body.