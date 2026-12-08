---
id: i07-prompt
title: "Prompt: IMPROVE-SOCIETY I07 — content lang/dir, batch 3"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/i06-prompt.md
  - tools/society/society-measure.py
lane: improve-society
updated: 2026-12-08
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I07** — the content-`lang`/`dir` batch 3 (the last
> batch). **I06 is landed** (`32353f2a`): the batch-2 direct renders all
> carry the authored language; `StaticPageViewModel` gained
> `LanguageCode` (default `""`) so `StaticPages/Page` could wire. The
> measure's `ugc_render_no_lang` sits at **14** — all "passes through
> `_MentionRenderer`" surfaces (the pattern greps literal `lang=`/`dir=`
> per view source, so partial-rendering views count 0 even when wired).
> I07 is **verify-and-wire, then re-base the count.** Do not widen scope.
> **Who is it for:** the next coding agent (fresh context). **When to read
> the rest:** when starting I07 (S00/S01/I01–I06 landed; the gates run green).

# Fresh-context prompt: IMPROVE-SOCIETY I07

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](plan-improve-society.md) is merged; **S00/S01/
I01–I06 are landed** (the society/ux gates exist and run green; `<html
lang>`/`<html dir>` render; `TextDirection.For(code)` is the single
direction source; `_MentionRenderer` wraps authored content in `<div lang
dir>` when the content carries a code). The next unit is **I07**:

> **I07** — Pass the content language — batch 3: `Shared/_BoardCard`,
> `Inventory/Detail`, `Directory/Detail`, `Notes/Index`,
> `Notifications/Index`, `Event/Calendar` (+ `Shared/_MentionRenderer`
> itself credited by I04). A surface with no stored language passes none,
> recorded as a justified survivor. **Read first:** those views + the doc's
> `LanguageCode`. **Depends:** I04. **Done when:**
> `ugc_render_no_lang` ≤ survivors, re-based.

**The count is already at the wiring floor.** At I06 `ugc_render_no_lang` =
14: every remaining view in the measure's `UGC_VIEWS` list renders authored
content either through `_MentionRenderer` (wired at I04 `4daeb326` — the
language rides in `MentionBodyModel.LanguageCode`) or with no stored
language at all. The measure's pattern greps each view's source for a
literal `lang=`/`dir=` attribute, so a view that passes the code through the
partial counts 0 of its own — the 14 will not drop by wiring alone. Your
work:

1. **Verify** each batch-3 view actually carries the language where it
   renders authored content (through the partial: the call site must pass
   the content's code; directly, via
   `@Html.Raw(MarkdownRenderer.RenderHtml(...))`: it needs the I05 fail-safe
   wrapper — `IsNullOrWhiteSpace` guard → null, `<div lang="@…">` only when
   the code is present, `dir` from `TextDirection.For`; blank → no
   attributes). Fix anything that was missed; don't re-do what I04/I05/I06
   wired.
2. **Check which surfaces even have a stored language** (the doc's
   `LanguageCode`, ADR 0018, is the source — e.g. notes and notifications
   may carry none). A surface with no stored language renders no attributes —
   it is a **justified survivor**, added to `SURVIVORS` in
   `tools/society/society-measure.py` **with its one-line justification
   comment** (the script requires it) — never silently skipped.
3. **Re-base the count.** When the wiring is verified, the honest number is
   the survivor count, not 14. Record the before → after in the commit
   message. If a survivor is unavoidable, `SURVIVORS` grows with its
   justification; the baseline `expect`/count note follows the card.

## Rules

- **One seam, ≤ ~5 files** (plus the measure-script survivor edit where
  step 2 justifies it, and the count note in the commit message). No Core
  changes, no model changes, no new translation strings (if you find yourself
  adding keys, you have widened scope; stop and re-read the card). A
  controller touch is allowed only where a view model simply carries no
  language yet (the I06 `StaticPagesController` precedent — flag it in the
  commit message).
- The wrapper is **server-rendered markup only** (no inline `on*`, no
  `<script>` — the SecGate rule). A blank/unknown code must never throw and
  must never misattribute — fail-safe to no attributes.
- Tests: none required by the card beyond the gates (I06 added none — the
  house idiom would pin markup shape, not behaviour, and
  `TextDirection.For`'s contract is already pinned in
  `tests/Kumunita.Web.Tests/Localization/UgcContentLangDirTests.cs`).

## Gates before you commit

1. `python3 tools/society/society-measure.py --check` → exit 0
   (`ugc_render_no_lang` ≤ 14 — at or below the I06 number; a survivor
   re-base makes the honest number lower, never higher).
   `python3 tools/ux/ux-measure.py --check` → exit 0.
2. `pwsh tools/check.ps1 -Fast` — pre-existing reds are NOT yours (verify by
   `git stash -u` + re-run: at the I06 commit `32353f2a` the loop fails web
   (5 known: SecurityTxt, 2 SecGate, 2 HtmlLang/Dir structural pins), docs
   (ADR index drift 0305/0306), code (35 ratchet violations) — all
   pre-existing, identical with and without the change).
3. `git diff --name-status HEAD` shows only the batch-3 views above (+ at
   most `tools/society/society-measure.py` for justified survivors, + at most
   one controller if a view model carries no language). Nothing else.

## Commit

One commit, house style (em dash, lane reference):

    feat(web): ugc content lang/dir batch 3 — batch views carry the authored language (IMPROVE-SOCIETY I07)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Include the count note (before → after, and
any survivor justifications) in the message body.