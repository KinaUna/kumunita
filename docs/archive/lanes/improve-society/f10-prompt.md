---
id: f10-prompt
title: "Prompt: IMPROVE-SOCIETY F10 — the weekly sheet's headings, resolved in the controller"
tier: archive
kind: plan
status: proposed
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-fix.md
lane: improve-society-fix
updated: 2026-12-17
landed: 31dfef80
---

> **Abstract:** copy-ready prompt for a fresh-context agent implementing
> IMPROVE-SOCIETY **F10** — the print weekly sheet's three heading
> strings currently resolve with inline `@x ? :` ternaries in
> `Notice/Weekly.cshtml`, which prints Razor source; resolve them in the
> controller into `PrintWeekViewModel` instead. F10 is independent of the
> acting-as lane (no dependencies); it unblocks F11 (the `lang`/`dir`
> fix), which builds on it.
> **Who is it for:** the next coding agent of the fix round.
> **When to read the rest:** when starting F10 — read this whole file,
> then the plan's "Rules for every F unit" section.

# Fresh-context prompt: IMPROVE-SOCIETY F10

You are working in the Kumunita repository (`.NET 10`; Marten +
Wolverine; server-rendered Razor). Start from `development` and **note
the commit you start from** — F09 landed as `c27cdbfc` (the "· via
{helper}" label on replies, to-do comments, and message threads, via the
shared `_ViaHelper` partial), stamped as `af34a4d6`. Your baseline is
whatever `development` is at the time you start; say so in the commit
body.

The plan is
[`plan-improve-society-fix.md`](plan-improve-society-fix.md).
**F01–F06, F08, F09 are landed (F07 was dropped — FD5).** Your unit is
F10 (plan's units table, F10 row): the weekly sheet headings.

## What changes (plan F10 row / evidence S5)

`Notice/Weekly.cshtml` (around lines 25, 38, 50) resolves its three
heading strings with inline `@x ? :` ternaries in the markup — the Razor
doctrine forbids conditional logic in the view, and the sheet's print
output prints Razor source for them. F10 moves the resolution into the
controller:

- **The view model** (`PrintWeekViewModel` or wherever the sheet's model
  lives — check first) carries the three resolved heading strings
  (additive; follow the existing field idioms on that model).
- **The controller** (`NoticeController.cs`, the print/weekly action,
  around lines 190–320) resolves the strings — the same server-side
  resolution idiom the other Notice surfaces use (the
  `EffectiveLanguageCode` chain, the `Translation.GetAsync` reads).
- **The view** (`Views/Notice/Weekly.cshtml`) renders the model's
  strings — no `@x ? :` ternaries left in the markup.

## The test-first rule

The plan's F10 row names a **render test** of `/print/week` asserting the
heading text ("Events"/"Announcements" render as text, no `is null ?` in
the served HTML). Check first whether the Web suite has a render harness
for this surface (grep `PrintWeekSheetTests.cs` — the plan points at it);
if the house idiom for that suite is structural source pins, follow it and
say so in the commit body; do not invent a TestServer harness in this
unit. If a render harness already exists there, use it.

## Rules (from the plan — they apply to every F unit)

- Start from `development`, note the commit you started from, **one
  commit per unit**.
- Read only the files named here (+ the plan's units table row). The
  unit's shape is: the view model + the controller action + the view +
  the test.
- **Cite ADRs in code comments, never unit codes.** The lane-code ratchet
  is `tools/devx/devx-check.ps1` — run it and keep it green. Note: its
  matching is case-insensitive, so lowercase `f10`-shaped tokens in test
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

- `src/Kumunita.Web/Views/Notice/Weekly.cshtml` — the three inline
  `@x ? :` ternaries (evidence S5: around lines 25, 38, 50).
- `src/Kumunita.Web/Controllers/NoticeController.cs` (the print/weekly
  action, around lines 190–320) — where the resolution moves to.
- `tests/Kumunita.Web.Tests/` — grep `PrintWeekSheetTests` (the plan
  points at line 176 for an F11 pin; check what shape this suite uses).
- The plan's "The units" table, F10 row, and "Rules for every F unit".

## Done when

1. The rendered HTML of `/print/week` carries the real heading text
   ("Events"/"Announcements") — no `is null ?` / Razor source in the
   served markup; the F10 pin(s) are green.
2. No `@x ? :` ternaries in `Notice/Weekly.cshtml`'s markup.
3. `pwsh tools/check.ps1 -Fast` red set identical to baseline; both
   measure gates exit 0; `tools/devx/devx-check.ps1` green.

## Commit

    fix(web): the weekly sheet's headings resolve in the controller (IMPROVE-SOCIETY F10)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). In the body: the commit you started from,
the surfaces covered, the flipped/added test pins, and how the tests
failed before the change.

After the commit, stamp this file's front matter `landed: <hash>` and
commit that stamp (the lane's convention). Then consult the plan's
"Suggested order" for the next unit (F11 depends on F10; F12a and F14
are independent) — its prompt is a separate file; do not start it here.
