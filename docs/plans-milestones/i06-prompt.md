---
id: i06-prompt
title: "Prompt: IMPROVE-SOCIETY I06 — content lang/dir, batch 2"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/i05-prompt.md
  - docs/dev/testing-and-ci.md
lane: improve-society
updated: 2026-12-08
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I06** — the content-`lang`/`dir` batch 2. **I05 is
> landed** (`1d11edc3`): the batch-1 views all carry the authored language
> (six render via `_MentionRenderer` — wired at I04 `4daeb326`;
> `Groups/EventDetail` gained its own fail-safe `<div lang dir>` wrapper).
> `TextDirection.For(code)` → `ltr`/`rtl` is in `Kumunita.Core.Localization`
> (I02); `MentionBodyModel` carries `LanguageCode` (empty default =
> fail-safe). I06 is **verify-and-wire only** — no model, no partial, no
> Core changes. Do not widen scope.
> **Who is it for:** the next coding agent (fresh context). **When to read
> the rest:** when starting I06 (S00/S01/I01–I05 landed; the gates run green).

# Fresh-context prompt: IMPROVE-SOCIETY I06

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](plan-improve-society.md) is merged; **S00/S01/
I01–I05 are landed** (the society/ux gates exist and run green; `<html
lang>`/`<html dir>` render; `TextDirection.For(code)` is the single direction
source; `_MentionRenderer` wraps authored content in `<div lang dir>` when
the content carries a code). The next unit is **I06**:

> **I06** — Pass the content language — batch 2: `Page/Show`,
> `StaticPages/Page`, `Projects/ProjectDetail`, `Todos/TodoDetail`,
> `Todos/_TodoComments`, `Todos/_TodoDisplay`, `Boards/BoardDetail`.
> **Read first:** those views + the doc's `LanguageCode`. **Depends:** I04.
> **Done when:** their count → 0.

**What I04/I05 already did for part of this batch.** At `4daeb326` the
partial call sites in `Todos/_TodoComments` were updated to pass the
content's language (the original passes `originalCode`/`Model.OriginalLanguageCode`,
each translation passes `t.LanguageCode`). So I06's real work is:

1. **Verify** each batch-2 view's authored-content render actually carries
   the language now (where it renders through `_MentionRenderer`, the I04
   commit may have already wired it — confirm, don't re-do); fix anything
   that was missed. A view that renders authored content **directly** (no
   partial — e.g. via `@Html.Raw(MarkdownRenderer.RenderHtml(...))`) is the
   genuine item: wrap that render the same way I05 wrapped
   `Groups/EventDetail` — a fail-safe guard (`IsNullOrWhiteSpace` → null),
   `<div lang="@…">` only when the code is present, `dir` from
   `TextDirection.For`; blank → no attributes.
2. **Check which surfaces even have a stored language.** The doc's
   `LanguageCode` (ADR 0018) is the source; if a batch-2 surface stores no
   language, it renders no attributes — recorded as a justified survivor for
   I07's re-base, not silently skipped.
3. **Confirm or correct the count.**
   `python3 tools/society/society-measure.py --check` must stay exit 0;
   `ugc_render_no_lang` may only go **down**. Known caveat (recorded at I05):
   the measure's pattern greps each view's source for a literal `lang=`/`dir=`
   attribute — a view that passes the code through a partial registers as 0
   attributes of its own. If a batch-2 surface's count doesn't drop because of
   that pattern, **report it in the commit message, do not edit the script**.

## Rules

- **One seam, ≤ ~5 files** (plus at most one test file and the count note in
  the commit message). No Core changes, no model changes, no measure-script
  changes, no controllers, no new translation strings (if you find yourself
  adding keys, you have widened scope; stop and re-read the card).
- The wrapper is **server-rendered markup only** (no inline `on*`, no
  `<script>` — the SecGate rule). A blank/unknown code must never throw and
  must never misattribute — fail-safe to no attributes.
- Tests: none required by the card beyond the gates. If a directly-rendered
  batch-2 view gains the wrapper and a cheap structural pin is trivial (the
  `tests/Kumunita.Web.Tests/Localization/UgcContentLangDirTests.cs` house
  idiom — regex the view source for `lang=`/`dir=` bound to
  `TextDirection.For`), add it; otherwise don't force it.

## Gates before you commit

1. `python3 tools/society/society-measure.py --check` → exit 0
   (`ugc_render_no_lang` only down). `python3 tools/ux/ux-measure.py --check`
   → exit 0.
2. `pwsh tools/check.ps1 -Fast` — pre-existing reds are NOT yours (verify by
   `git stash -u` + re-run: at the I05 commit the loop fails web, docs, code —
   code has 34 ratchet violations incl. `Announcement/Detail.cshtml` and
   `Event/Detail.cshtml` line counts, both pre-existing).
3. `git diff --name-status HEAD` shows only the batch-2 views above (+ at most
   one test file). Nothing else.

## Commit

One commit, house style (em dash, lane reference):

    feat(web): ugc content lang/dir batch 2 — batch views carry the authored language (IMPROVE-SOCIETY I06)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body).