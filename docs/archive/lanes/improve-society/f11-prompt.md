---
id: f11-prompt
title: "Prompt: IMPROVE-SOCIETY F11 — Notice + weekly lang/dir: the swap returns the language of the text it chose"
tier: archive
kind: plan
status: proposed
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-fix.md
lane: improve-society-fix
updated: 2026-12-17
landed: 8682207d
---

> **Abstract:** copy-ready prompt for a fresh-context agent implementing
> IMPROVE-SOCIETY **F11** — the M1 bug: `dir="@(BodyLang)"` in the notice
> surfaces holds a language code, and the ADR 0029 / 0022 swap keeps the
> authored-in `lang` on a swapped body, so `lang`/`dir` describe the wrong
> text. The swap must return the language of the text it chose, and `dir`
> must come from `TextDirection.For`. F11 depends on F10 (landed); F15
> (the measure re-base) builds on F11.
> **Who is it for:** the next coding agent of the fix round.
> **When to read the rest:** when starting F11 — read this whole file,
> then the plan's "Rules for every F unit" section.

# Fresh-context prompt: IMPROVE-SOCIETY F11

You are working in the Kumunita repository (`.NET 10`; Marten +
Wolverine; server-rendered Razor). Start from `development` and **note
the commit you start from** — F10 landed as `31dfef80` (the weekly
sheet's three heading strings moved out of `Notice/Weekly.cshtml`'s
inline ternaries into the controller: `PrintWeekViewModel` carries
`EventsHeading`/`AnnouncementsHeading`/`EmptyText`, resolved via the
controller's `ResolveSheetSectionAsync`), stamped as `09238026`. Your
baseline is whatever `development` is at the time you start; say so in
the commit body.

The plan is
[`plan-improve-society-fix.md`](plan-improve-society-fix.md).
**F01–F06, F08–F10 are landed (F07 was dropped — FD5).** Your unit is
F11 (plan's units table, F11 row; evidence M1): the `lang`/`dir` fix.

## What changes (plan F11 row / evidence M1)

The M1 bug has two halves, both on the notice surfaces:

- `dir="@(BodyLang)"` puts a **language code** (`"de"`, `"ar"`) in the
  `dir` attribute — the house idiom everywhere else is
  `dir="@TextDirection.For(...)"` (`Kumunita.Core.Localization.
  TextDirection.For`, I02: the closed RTL list ar/he/fa/ur/ps/sd/ug/yi/
  dv/ckb → `rtl`, else `ltr`). The notice surfaces
  (`Views/Notice/Index.cshtml` around line 25;
  `Views/Notice/Weekly.cshtml` around lines 31, 43) render `dir` wrong.
- The ADR 0029 / 0022 swap (`NoticeController.cs`,
  `SwapEvent`/`SwapAnnouncement`) keeps the **authored-in** language code
  on a swapped body — so `lang`/`dir` describe the authored text, not the
  text actually rendered. The swap must return the language **of the text
  it chose**: when a translation row's body is used, the row's language
  code rides along; when the authored-in body is the floor, the authored
  code rides along.

## The test-first rule

The plan's F11 row names a fix to the `PrintWeekSheetTests.cs:176` pin —
the line numbers have moved since the plan was written (F10 added a test
to that file); grep the file for the pin that asserts `BodyLang` stays
authored-in (the F10-era comment "the swap does not touch it" marks it)
and re-point it at the new contract. The plan's done-when: a German body
renders `lang="de" dir="ltr"`; an `ar` body renders `dir="rtl"`. Follow
the suite's house idiom (NSubstitute direct construction); do not invent
a TestServer harness in this unit.

## Rules (from the plan — they apply to every F unit)

- Start from `development`, note the commit you started from, **one
  commit per unit**.
- Read only the files named here (+ the plan's units table row). The
  unit's shape is: the controller swap + the views' `lang`/`dir` + the
  test pin.
- **Cite ADRs in code comments, never unit codes.** The lane-code ratchet
  is `tools/devx/devx-check.ps1` — run it and keep it green. Note: its
  matching is case-insensitive, so lowercase `f11`-shaped tokens in test
  id literals count too — use letter-suffixed ids or no id at all.
- The repo's Marten/Wolverine patterns in training data are often older
  majors — check the actual APIs in the current `.csproj`; follow the
  ADRs, not memory.
- **Open questions are asked, not decided.** A `// TODO ❓` is a question
  for Per: stop at it and ask. Don't resolve it "per the don't-pause
  rule".
- Gates: `pwsh tools/check.ps1 -Fast` red set identical to baseline (stash
  and re-run, don't assume — compare violation SETS, not exit codes; note
  the code ratchet counts file/method LINE growth, so fold added lines
  where you can); `python3 tools/society/society-measure.py --check` and
  `python3 tools/ux/ux-measure.py --check` exit 0. If
  `docs/dev/code-map.md` goes stale (devx `code-map` rule), regenerate
  with `pwsh tools/devx/code-map.ps1` and commit it with the unit.

## Files to read first

- `src/Kumunita.Web/Controllers/NoticeController.cs` —
  `SwapEvent`/`SwapAnnouncement` (the swap returns the language of the
  text it chose) and the `Weekly` action (the `BodyLang` it threads into
  `PrintWeekViewModel.Row`).
- `src/Kumunita.Web/Views/Notice/Index.cshtml` (around line 25) and
  `src/Kumunita.Web/Views/Notice/Weekly.cshtml` (around lines 31, 43) —
  the `dir="@(BodyLang)"` renders; the house idiom is
  `dir="@TextDirection.For(...)"` (see any sibling view, e.g.
  `Views/Todos/_TodoDisplay.cshtml`).
- `src/Kumunita.Core/Localization/TextDirection.cs` — the closed RTL
  list; do not re-derive direction anywhere.
- `tests/Kumunita.Web.Tests/Print/PrintWeekSheetTests.cs` — the pin the
  plan names (grep it; the line numbers moved with F10).
- The plan's "The units" table, F11 row, and "Rules for every F unit".

## Done when

1. A swapped body carries the language of the text actually rendered
   (`BodyLang` follows the body); the notice surfaces render
   `dir="@TextDirection.For(...)"` — German body → `lang="de"`
   `dir="ltr"`; `ar` body → `dir="rtl"`.
2. The re-pointed `PrintWeekSheetTests` pin is green; the suite has no
   assertion that the swap leaves `BodyLang` authored-in anymore.
3. `pwsh tools/check.ps1 -Fast` red set identical to baseline; both
   measure gates exit 0; `tools/devx/devx-check.ps1` green.

## Commit

    fix(web): the notice surfaces' lang/dir describe the text they render (IMPROVE-SOCIETY F11)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). In the body: the commit you started from,
the surfaces covered, the flipped/added test pins, and how the tests
failed before the change.

After the commit, stamp this file's front matter `landed: <hash>` and
commit that stamp (the lane's convention). Then consult the plan's
"Suggested order" for the next unit (F12a and F14 are independent; F15
builds on F11) — its prompt is a separate file; do not start it here.
