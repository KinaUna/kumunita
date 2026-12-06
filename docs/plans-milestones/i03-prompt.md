---
id: i03-prompt
title: "Prompt: IMPROVE-SOCIETY I03 — the <html dir> + Bootstrap-RTL wiring"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/i02-prompt.md
  - docs/dev/testing-and-ci.md
lane: improve-society
updated: 2026-12-06
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I03** — `dir` on `<html>` driven by the resolved
> effective language, plus loading `bootstrap.rtl.min.css` instead of
> `bootstrap.min.css` when the language is RTL. One layout edit, one new
> Web test, one baseline update. The `rtl_dir_support` `expect` flips
> **here** (the baseline's `expect` object gains `"rtl_dir_support": true`).
> No ADR (D6 is already decided in the plan's Decisions table). No view
> beyond `_Layout.cshtml`. No Core changes (I02's `TextDirection.For` is
> the single source of truth).
> **Who is it for:** the next coding agent (fresh context). **When to read
> the rest:** when starting I03 (S00, S01, I01, I02 landed — the society/ux
> gates exist and run green; `<html lang>` is done; `TextDirection` is in
> Core and tested).

# Fresh-context prompt: IMPROVE-SOCIETY I03

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](plan-improve-society.md) is merged; **S00/S01/I01/I02
are landed** (the society/ux gates exist and run green; the `<html lang>`
unit is done; `TextDirection.For(code)` → `ltr`/`rtl` is in
`Kumunita.Core.Localization` with 26 unit tests). The next unit is
**I03** (the plan's "Language & structure" table, third row):

> **I03** — `dir` on `<html>` + load `bootstrap.rtl.min.css` instead of
> `bootstrap.min.css` when `rtl`; test.
> **Read first:** `_Layout.cshtml`, `_LayoutScripts.cshtml`.
> **Done when:** `rtl_dir_support` true; added to `expect`.

This is **one seam**: the `<html>` tag and the Bootstrap CSS `<link>` in
`_Layout.cshtml`. The function to call is already built and tested —
`TextDirection.For(effLang)` (I02). The `effLang` variable is already
resolved in the layout's top `@{}` block (I01 added it). Do not touch
`TextDirection.cs`, any other view, the measure script, or any Core file.

## What the gate checks

`tools/society/society-measure.py` → `truth_rtl_dir_support()` reads
`_Layout.cshtml` and returns `True` iff **both** substrings are present:
`"dir="` and `"bootstrap.rtl"`. That's the entire structural pin.

The baseline (`tools/society/society-baseline.json`) currently has
`"expect": {}`. I03 must add `"rtl_dir_support": true` to that object so
`--check` enforces it going forward.

## The deliverable

### 1. `_Layout.cshtml` — two edits

**Edit A: `dir` on the `<html>` tag.**

The tag currently (from I01) looks like:

```html
<html lang=@effLang data-kmb-palette="@palette" data-kmb-theme="...">
```

Add `dir` using `TextDirection.For`. The `effLang` variable is already in
scope (resolved in the top `@{}` block, line ~19). The cleanest form,
matching the existing ternary idiom in the same tag (`data-kmb-theme`):

```html
<html lang=@effLang dir=@(Kumunita.Core.Localization.TextDirection.For(effLang)) data-kmb-palette="@palette" ...>
```

(Or add a local `string dir = TextDirection.For(effLang);` in the `@{}`
block and use `dir=@dir` — either form satisfies the gate.)

**Edit B: conditional Bootstrap CSS.**

The current link (line ~270):

```html
<link rel="stylesheet" href="~/lib/bootstrap/dist/css/bootstrap.min.css" />
```

Replace with a conditional that picks the RTL build when the direction is
RTL. The RTL file already exists:
`wwwroot/lib/bootstrap/dist/css/bootstrap.rtl.min.css`. The idiomatic form
(matching the `data-kmb-theme` ternary already in the tag):

```html
<link rel="stylesheet" href="~/lib/bootstrap/dist/css/@(Kumunita.Core.Localization.TextDirection.For(effLang) == Kumunita.Core.Localization.TextDirection.Rtl ? "bootstrap.rtl.min.css" : "bootstrap.min.css")" />
```

(Or use the `dir` local from Edit A:
`@(dir == "rtl" ? "bootstrap.rtl.min.css" : "bootstrap.min.css")`.)

Both edits are in the **same file**. No other view, no controller, no
Core change.

### 2. Web test — `tests/Kumunita.Web.Tests/Localization/HtmlDirAttributeTests.cs`

New file (in the `Localization/` folder, not the test project root — the
`test-files-at-root` gate is shrink-only). Model on the existing
`HtmlLangAttributeTests.cs` (I01's test, same folder) — it shows the house
idiom for structural pins without a RazorPage/TestServer harness.

Pin exactly three things:

- **Structural:** the `<html>` tag in `_Layout.cshtml` carries `dir=`
  (a Razor expression, not a literal `dir="ltr"`). Regex the `<html>`
  tag and assert it contains `dir=`.
- **Structural:** the layout references `bootstrap.rtl` (the conditional
  that picks the RTL build). Assert the substring `bootstrap.rtl` is
  present.
- **Behavioural:** drive `TextDirection.For` with the same inputs the
  layout would pass: `For("en")` → `Ltr`, `For("ar")` → `Rtl`,
  `For("ar-EG")` → `Rtl`. These are the I02 unit tests' contract — this
  test pins that the layout's *wiring* calls the right function (not that
  the function is correct, which I02's tests cover).

No NSubstitute, no `DefaultHttpContext`, no Postgres fixture. Pure string
assertions on the layout source + direct `TextDirection.For` calls.

### 3. Baseline update — `tools/society/society-baseline.json`

Add `"rtl_dir_support": true` to the `"expect"` object (currently `{}`).
The gate's `check()` reads `expect` and fails if any listed key measures
false — so after this edit, `--check` enforces the RTL wiring going
forward. Update the `generated_from` note to mention I03.

## Gates before you commit

1. **The gate flips:** `python3 tools/society/society-measure.py --check`
   → exit 0, and `rtl_dir_support` now reads `true` (was `false`).
2. **No ux regression:** `python3 tools/ux/ux-measure.py --check` → exit 0.
3. **Tests + build:** `pwsh tools/check.ps1 -Fast` — the new tests pass,
   the build is green, and the web suite has no *new* failures (the known
   pre-existing `SecGate` reds are not yours).
4. **Scope:** `git diff --name-status HEAD` shows exactly:
   - `M  src/Kumunita.Web/Views/Shared/_Layout.cshtml`
   - `A  tests/Kumunita.Web.Tests/Localization/HtmlDirAttributeTests.cs`
   - `M  tools/society/society-baseline.json`
   and nothing else.

## Commit

One commit, house style (em dash, lane reference):

    feat(web): html dir + Bootstrap-RTL when the language is RTL (IMPROVE-SOCIETY I03)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body).
