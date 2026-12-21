---
id: f13-prompt
title: "Prompt: IMPROVE-SOCIETY F13 — land the six missing units (I09, I10, I15–I18)"
tier: archive
kind: plan
status: proposed
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-fix.md
  - docs/archive/lanes/improve-society/plan-improve-society.md
lane: improve-society-fix
updated: 2026-12-21
landed: 037bb120
---

> **Abstract:** copy-ready prompt for a fresh-context agent implementing
> IMPROVE-SOCIETY **F13** — the six units that never landed (I09, I10,
> I15–I18), landed **as their original cards** (one commit each).
> **Who is it for:** the next coding agent of the fix round. **When to
> read the rest:** when starting F13 — read this whole file, then the
> plan's "Rules for every F unit" section.

# Fresh-context prompt: IMPROVE-SOCIETY F13

You are working in the Kumunita repository (`.NET 10`; Marten +
Wolverine; server-rendered Razor). Start from `development` and
**note the commit you start from** — F16c landed as `0abc54e9`,
stamped as `466f5c6a`. Your baseline is whatever `development` is at
the time you start; say so in the commit body.

The plan is
[`plan-improve-society-fix.md`](plan-improve-society-fix.md).
**F01–F06, F08–F12, F14–F16c are landed (F07 was dropped — FD5).**
Your unit is F13 (plan's units table, F13 row). The six cards live in
[`docs/archive/lanes/improve-society/plan-improve-society.md`](../../archive/lanes/improve-society/plan-improve-society.md)
rows I09, I10, I15–I18 — read each card before starting it. Do not
touch F17's docs truth pass.

## What changes (the six original cards, in order)

One commit per card, each test-first (write it, watch it fail, then
make it green). A test that crosses the seam it fixes counts; a
model-only or partial-only test does not.

1. **I09 — RTL warning on `/admin/languages`.** Adding an RTL code
   shows "layout is partly right-to-left until …" (keys en/de/fr/da).
   Read first: `Views/Languages/Index.cshtml`, its controller.
   Done when: warning shows for `ar` (render/structural pin, following
   the `ManagedAccountsSurfaceTests` idiom).
2. **I10 — UI-refresh hand-off (docs only).** Add "convert 52 physical
   direction properties in `site.css` to logical ones" to the
   UI-refresh plan, with the count and the I09 warning to remove after.
   Read first: the UI-refresh plan file (find it; `claude/ui-refresh-plan.md`
   in the original card). Done when: the item is visible in that plan.
3. **I15 — `tools/society/unreviewed-keys.py`.** Writes
   `Localization/Keys/<lang>/_unreviewed.json` for de/fr/da (every key
   today); `--check` fails if a key is missing from both a language
   file and the list's bookkeeping. Read first:
   `KnownTranslationKeys.cs:25-50` (the loader). Done when: three lists
   generated; loader ignores `_`-prefixed files (test).
4. **I16 — `ReviewedPercent`.** `LanguageCompleteness` gains
   `ReviewedPercent` (a key is reviewed if not listed **or** a community
   override row exists). Read first:
   `Localization/LanguageCompleteness.cs`, `TranslationResource.cs`.
   Done when: unit tests, override flips a key to reviewed.
5. **I17 — % reviewed + "Needs review" filter.** `/admin/languages`
   shows "N % reviewed"; `/languages/translations` gains a "Needs
   review" filter (keys en/de/fr/da). Read first:
   `Views/Languages/Index.cshtml`, `Translations.cshtml`. Done when:
   filter lists only unreviewed keys.
6. **I18 — translator guide (docs only).** "Your language was
   machine-translated — appoint a translator, review with the filter":
   extend `GuidePages/en/translator.md` (+ the 3 languages; admin note
   in `docs/guides/`). Done when: guide links the filter.

## Rules (from the plan — they apply to every F unit)

- **One commit per card**, `fix(<area>): <what> (IMPROVE-SOCIETY I<NN>)`
  (write the message to a file, `git commit -F`). ≤ ~5 files plus
  tests per card. Read only the files named here (+ the original card).
- **Cite ADRs in code comments, never unit codes.** Run
  `pwsh tools/devx/devx-check.ps1` and keep it green; regenerate
  `docs/dev/code-map.md` if a new test file moves the map.
- **New strings in en/de/fr/da.** Add keys to `en.json` first, then
  translate — never leave a key en-only.
- **Open questions are asked, not decided.** A `// TODO ❓` is a
  question for Per: stop at it and ask.
- Gates: `pwsh tools/check.ps1 -Fast` red set identical to baseline
  (stash and re-run, compare violation SETS, not exit codes);
  `python3 tools/society/society-measure.py --check` and
  `python3 tools/ux/ux-measure.py --check` exit 0.

## Done when

All six cards' Done-when lines hold, one commit each, and the gates
above pass.

## Commit

After the six commits, stamp this file's front matter `landed:
<last-hash>` and commit that stamp (the lane's convention). Then
consult the plan's "Suggested order" for the next unit (F17, the docs
truth pass) — its prompt is a separate file; do not start it here.
