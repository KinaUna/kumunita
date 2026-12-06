---
id: i05-prompt
title: "Prompt: IMPROVE-SOCIETY I05 — content lang/dir, batch 1"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/i04-prompt.md
  - docs/dev/testing-and-ci.md
lane: improve-society
updated: 2026-12-06
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I05** — the content-`lang`/`dir` batch 1: every view in
> the batch renders authored content whose authored-in language is known, so
> the rendered body must carry it. **I04 is landed** (`4daeb326`):
> `MentionBodyModel` carries `LanguageCode` (empty default = fail-safe),
> `_MentionRenderer` wraps the fragment in `<div lang dir>` when the code is
> present, direction via `TextDirection.For` (I02). I05 is **call-site
> wiring only** — no model, no partial, no Core changes. Do not widen scope.
> **Who is it for:** the next coding agent (fresh context). **When to read
> the rest:** when starting I05 (S00/S01/I01–I04 landed; the gates run
> green).

# Fresh-context prompt: IMPROVE-SOCIETY I05

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](plan-improve-society.md) is merged; **S00/S01/
I01/I02/I03/I04 are landed** (the society/ux gates exist and run green;
`<html lang>`/`<html dir>` render; `TextDirection.For(code)` → `ltr`/`rtl`
is in `Kumunita.Core.Localization`; `_MentionRenderer` wraps authored content
in `<div lang dir>` when the content carries a code). The next unit is
**I05** (the plan's "Language & structure" table):

> **I05** — Pass the content language — batch 1: `Posts/Detail`,
> `Shared/_PostReply`, `Groups/PostDetail`, `Groups/_GroupPostReplies`,
> `Announcement/Detail`, `Event/Detail`, `Groups/EventDetail`.
> **Read first:** those views + the doc's `LanguageCode`. **Depends:** I04.
> **Done when:** their count → 0.

**What I04 already did for most of this batch.** At `4daeb326` the partial
call sites in `Posts/Detail`, `Shared/_PostReply`, `Groups/PostDetail`,
`Groups/_GroupPostReplies`, `Announcement/Detail`, `Event/Detail`, `Page/
Show`, `Messages/Thread`, `GroupMessages/Thread` and `Todos/_TodoComments`
were updated to pass the content's language (the original variant passes
`originalCode`/`Model.OriginalLanguageCode`, each translation passes
`t.LanguageCode`, comment/message rows pass their own `LanguageCode`). So
I05's real work is:

1. **Verify** each batch-1 view's authored-content render actually carries
   the language now (the I04 commit touched most of them); fix anything
   that was missed.
2. **`Groups/EventDetail`** — this view renders the event body via a direct
   `@Html.Raw(MarkdownRenderer.RenderHtml(Model.Event.Body))` call, **not**
   through `_MentionRenderer`. That is the one genuine I05 item in this
   batch: it renders authored content with no `lang`/`dir`. Wrap that render
   the same way the partial does — a `<div lang="@…" dir="@…">` around the
   body, only when the event carries a language code (`Event.LanguageCode` /
   the model's `OriginalLanguageCode`); blank → no attributes (the fail-safe).
   Direction from `TextDirection.For` (I02) — never re-derive the RTL set.
3. **Confirm or correct the count.** `python3 tools/society/society-
   measure.py --check` must stay exit 0; `ugc_render_no_lang` may only go
   **down** (the plan expects batch 1 to drop it to 0 survivors — if the
   measure's pattern still counts a batch-1 surface, that is the measure's
   pattern, not yours to change: report it, do not edit the script).

## Rules

- **One seam, ≤ ~5 files** (plus the count note in the commit message). No
  Core changes, no model changes, no measure-script changes, no controllers,
  no new translation strings (I05 adds no UI text — if you find yourself
  adding keys, you have widened scope; stop and re-read the card).
- The wrapper is **server-rendered markup only** (no inline `on*`, no
  `<script>` — the SecGate rule). A blank/unknown code must never throw and
  must never misattribute — fail-safe to no attributes.
- Tests: none required by the card beyond the gates (I04's
  `UgcContentLangDirTests` already pins the partial). If `Groups/EventDetail`
  gains the wrapper and a cheap structural pin is trivial (the
  `tests/Kumunita.Web.Tests/Localization/` house idiom — regex the view
  source for `lang=`/`dir=` bound to `TextDirection.For`), add it; otherwise
  don't force it.

## Gates before you commit

1. `python3 tools/society/society-measure.py --check` → exit 0 (`ugc_render_no_lang` only down).
   `python3 tools/ux/ux-measure.py --check` → exit 0.
2. `pwsh tools/check.ps1 -Fast` — pre-existing reds are NOT yours (verify by
   `git stash -u` + re-run: at the I04 commit the web step has 5 known-failed
   tests, docs has the ADR-index drift, code has 34 ratchet violations).
3. `git diff --name-status HEAD` shows only the views above (+ at most one
   test file). Nothing else.

## Commit

One commit, house style (em dash, lane reference):

    feat(web): ugc content lang/dir batch 1 — batch views carry the authored language (IMPROVE-SOCIETY I05)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body).