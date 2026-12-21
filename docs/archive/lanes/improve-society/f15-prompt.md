---
id: f15-prompt
title: "Prompt: IMPROVE-SOCIETY F15 — `ugc_render_no_lang` scans every view again"
tier: archive
kind: plan
status: proposed
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-fix.md
lane: improve-society-fix
updated: 2026-12-20
landed: bc52d5e4
---

> **Abstract:** copy-ready prompt for a fresh-context agent implementing
> IMPROVE-SOCIETY **F15** — the last structural gate of the fix round
> before the data-rights seam (F16a–c). The `ugc_render_no_lang` count
> in `tools/society/society-measure.py` currently reads a fixed 21-file
> list and passes any view containing `lang=`/`dir=` anywhere (the
> verification's M6). F15 makes it scan **every** view under
> `src/Kumunita.Web/Views`, counting per render site: `new
> MentionBodyModel(` without a language argument, and
> `MarkdownRenderer.RenderHtml(` outside an element carrying `lang="@`.
> It also adds a `dir_not_direction` metric for `dir="@(` values not
> produced by `TextDirection.For`. **Who is it for:** the next coding
> agent of the fix round. **When to read the rest:** when starting F15 —
> read this whole file, then the plan's "Rules for every F unit"
> section.

# Fresh-context prompt: IMPROVE-SOCIETY F15

You are working in the Kumunita repository (`.NET 10`; Marten +
Wolverine; server-rendered Razor). Start from `development` and **note
the commit you start from** — F12d landed as `87770180`, stamped as
`041cbe72`. Your baseline is whatever `development` is at the time you
start; say so in the commit body.

The plan is
[`plan-improve-society-fix.md`](plan-improve-society-fix.md).
**F01–F06, F08–F12d, F14 are landed (F07 was dropped — FD5).** Your
unit is F15 (plan's units table, F15 row). It depends on **F11**
(landed — notice/weekly `lang`/`dir` are fixed, so the new scan
should find them clean). Do not touch F16's data-rights seam or F13's
missing units.

## What changes (plan F15 row — M6)

`tools/society/society-measure.py:28-110` holds the current gate:

- `UGC_VIEWS` (a fixed 21-file tuple) + `SURVIVORS` (one justified
  entry, `Notes/Index.cshtml`). `count_ugc_render_no_lang()` returns
  1 per listed file that has no `lang=`/`dir=` **anywhere** — so a
  view that wraps one render and leaves another bare passes, and a
  view added later is never counted. That is the M6 hole.

Replace it with a scan of **every** `*.cshtml` under
`src/Kumunita.Web/Views` (recursive), counting render sites:

1. **Language-less `MentionBodyModel` constructions.** Count every
   `new MentionBodyModel(` whose argument list has fewer than 3
   top-level arguments — the record's third parameter
   (`MentionBodyModel.cs:26`: `string LanguageCode = ""`) is the
   authored-in language, and the default is exactly the bug: a
   two-argument call renders with no `lang`/`dir`. Today every
   construction in the tree passes 3 arguments (verified at
   `041cbe72`); the count starts at 0 and must stay 0.
2. **`MarkdownRenderer.RenderHtml(` outside a `lang="@` element.**
   Count every `RenderHtml(` call whose enclosing opening tag (the
   nearest preceding `<…` on the same line, or the tag the call sits
   inside across lines) does not carry `lang="@`. A call inside a
   local-function definition (e.g. `Announcement/Detail.cshtml`'s
   `CommentBodyHtml` helper) is not a render site — the call site is.
   The two `else` branches that render bare when the language code
   is blank (`StaticPages/Page.cshtml:25`, `Todos/_TodoDisplay.cshtml:67`,
   `Boards/BoardDetail.cshtml:214`, `Groups/EventDetail.cshtml:129`,
   `Todos/TodoDetail.cshtml:389`) are the documented fail-safe: they
   render only when there is no stored language, and each is a
   survivor — move them to a `SURVIVORS` list in this file with a
   one-line justification each, mirroring the existing `Notes/Index`
   survivor shape, and do not count the guarded `else` call.
   `_MentionRenderer.cshtml` renders its `final` string, not
   `RenderHtml(` directly, and it is covered by rule 1 at its call
   sites + its own `contentLang` wrapper; exclude it from rule 2.
   `Notes/Index.cshtml` stays a survivor (no stored language by
   design, D1/D2/D4).
3. **`dir_not_direction` (new metric).** Count every `dir="@(` value
   that is not produced by `TextDirection.For(...)`. The common
   shape is a qualified or unqualified `TextDirection.For(x)` inline.
   One exception: a local variable whose assignment traces to
   `TextDirection.For` (`_MentionRenderer.cshtml:32` sets `contentDir`
   from it, then uses `dir="@contentDir"` at line 71) — allow a bare
   variable only when the file assigns it from `TextDirection.For`.
   A hard-coded `dir="rtl"` or a raw language-derived value counts.

Add `dir_not_direction` to `TRACKED`, to the counts dict in
`measure()`, and to `tools/society/society-baseline.json` (both
counts, honestly measured — see below). Keep the ratchet semantics:
`--check` fails when a tracked count exceeds its baseline or an
`expect` entry measures false. No `UGC_VIEWS` file list remains; the
`SURVIVORS` justifications stay in this file.

**Re-base honestly.** Run the new scan, read the real counts, then set
the baseline to exactly those numbers (and record why in the
baseline's `generated_from` text, the I59-close precedent). Do not
pad the baseline up to hide findings, and do not fix views just to
make the numbers pretty — if a non-survivor site genuinely renders
bare, the baseline carries it and the count is the backlog. The
done-when is that the M1 bug (a `dir` holding a language code, or a
body rendered with the wrong `lang`) would now fail the gate — not
that every count is 0.

## The test-first rule

Write a test **first** and watch it fail on the current gate, then
make it green. There is no existing pytest harness for
`tools/society/` — the idiom is a small, self-contained Python test
under `tools/society/` (e.g. `society-measure-tests.py`) that imports
the module's functions, builds temp view trees with planted render
sites, and asserts: (a) a 2-argument `MentionBodyModel` counts, a
3-argument one does not; (b) a bare `RenderHtml(` counts, a
`lang="@` one does not, an `else` fail-safe survivor does not; (c) a
`dir="@contentDir"` with a `TextDirection.For` assignment passes, a
bare variable without one counts, a hard-coded `dir="rtl"` counts.
Keep the tests dependency-free (stdlib only, `unittest`).

## Rules (from the plan — they apply to every F unit)

- Start from `development`, note the commit you started from, **one
  commit per unit** (plus the docs(plans) prompt commit, if you add
  one — the F12c/F12d precedent is to commit this prompt file first,
  then the fix, then the landed stamp).
- **≤ ~5 files plus tests.** Read only the files named here (+ the
  plan's units table row). No scope creep into F16 or F13.
- **Cite ADRs in code comments, never unit codes.** The lane-code
  ratchet is `tools/devx/devx-check.ps1` — run it and keep it green.
  Existing lane codes in `society-measure.py` are already counted by
  the shrink-only floor; do not add new ones.
- **Open questions are asked, not decided.** A `// TODO ❓` is a
  question for Per: stop at it and ask.
- Gates: `pwsh tools/check.ps1 -Fast` red set identical to baseline
  (stash and re-run, don't assume — compare violation SETS, not exit
  codes); `python3 tools/society/society-measure.py --check` and
  `python3 tools/ux/ux-measure.py --check` exit 0.

## Files to read first

- `tools/society/society-measure.py:28-110` — `UGC_VIEWS`,
  `SURVIVORS`, `LANG_DIR`, `count_ugc_render_no_lang()`; and
  `measure()` / `TRACKED` / `check()` further down for wiring the
  new metric.
- `tools/society/society-baseline.json` — the ratchet baseline
  (`ugc_render_no_lang: 9`, generated_from history).
- `src/Kumunita.Web/Views/Shared/MentionBodyModel.cs:26` — the
  3-argument record shape the rule-1 count depends on.
- `src/Kumunita.Web/Views/Shared/_MentionRenderer.cshtml:30-32,71`
  — the `contentDir` local exception for rule 3.
- `src/Kumunita.Web/Views/StaticPages/Page.cshtml:21-25` and
  `src/Kumunita.Web/Views/Announcement/Detail.cshtml:479-480` — the
  fail-safe `else` shape and the local-function shape for rule 2.
- The plan's units table row F15 and M6 (plan lines ~86, ~110).

## Done when

1. `count_ugc_render_no_lang()` scans every view and counts render
   sites per the three rules; the `UGC_VIEWS` fixed list is gone;
   survivors carry one-line justifications in the file.
2. `dir_not_direction` is a tracked metric, wired into `measure()`
   and `--check`, with the baseline re-based to honestly measured
   values.
3. The new Python tests are green and fail on the pre-F15 gate.
4. `pwsh tools/check.ps1 -Fast` red set identical to baseline; both
   measure gates exit 0; `tools/devx/devx-check.ps1` green.

## Commit

    fix(tools): ugc_render_no_lang scans every view and counts render sites (IMPROVE-SOCIETY F15)

Write the message to a file and commit with `git commit -F <file>`
(never inline `-m` with a long body). In the body: the commit you
started from, the surfaces covered, and how the test failed before
the fix.

After the commit, stamp this file's front matter `landed: <hash>`
and commit that stamp (the lane's convention). Then consult the
plan's "Suggested order" for the next unit (F16a, the consent-record
pseudonymization) — its prompt is a separate file; do not start it
here.
