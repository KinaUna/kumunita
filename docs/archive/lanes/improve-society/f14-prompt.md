---
id: f14-prompt
title: "Prompt: IMPROVE-SOCIETY F14 — the I01/I03 layout tests match the real <html> tag, not the Razor comment above it"
tier: archive
kind: plan
status: proposed
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-fix.md
lane: improve-society-fix
updated: 2026-12-18
landed: 1817ae3c
---

> **Abstract:** copy-ready prompt for a fresh-context agent implementing
> IMPROVE-SOCIETY **F14** — the two layout structural pins in
> `HtmlLangAttributeTests.cs` / `HtmlDirAttributeTests.cs` read the raw
> `_Layout.cshtml` source and regex-match `<html\b[^>]*>`; the Razor comment
> `@* IMPROVE-SOCIETY I01 (E1) — ... dir on <html>, ... *@` sits directly
> above the real tag and contains `<html>`, so the match lands on the comment
> and both pins fail. The tests must match the **real** tag (skip `@* … *@`
> comments before matching, or anchor on `<html lang=`). No change to the
> layout. F14 is independent (no dependencies).
> **Who is it for:** the next coding agent of the fix round.
> **When to read the rest:** when starting F14 — read this whole file,
> then the plan's "Rules for every F unit" section.

# Fresh-context prompt: IMPROVE-SOCIETY F14

You are working in the Kumunita repository (`.NET 10`; Marten +
Wolverine; server-rendered Razor). Start from `development` and **note
the commit you start from** — F12a landed as `6004a723` (the email nudge
skips `Profile.IsManaged` recipients; the inbox row stays), stamped as
`<the stamp commit>`. Your baseline is whatever `development` is at the
time you start; say so in the commit body.

The plan is
[`plan-improve-society-fix.md`](plan-improve-society-fix.md).
**F01–F06, F08–F12a are landed (F07 was dropped — FD5).** Your unit is
F14 (plan's units table, F14 row). It is independent — no dependencies.

## What changes (plan F14 row)

The I01/I03 tests are red because their `<html\b[^>]*>` regex matches
the `<html>` inside the Razor comment above the real tag. Grounded
diagnosis (verified 2026-12-18): both test files load
`src/Kumunita.Web/Views/Shared/_Layout.cshtml` **as raw source text** and
`Regex.Match(src, @"<html\b[^>]*>", Singleline)` — the first match is the
`@* IMPROVE-SOCIETY I01 (E1) — ... dir on <html>, ... *@` comment block
(~line 235 of the layout), not the real
`<html lang=@effLang dir=@(...)>` tag (~line 240). The plan's row names
both fix shapes: **skip `@* … *@` comments before matching, or anchor on
`<html lang=`**. Pick one, apply it identically to both files (they share
the `LoadLayoutSource()` idiom), and keep the assertions' intent: the
lang pin asserts `lang=@effLang` is on the tag and the seam call exists;
the dir pin asserts `dir=` + `TextDirection.For` are on the tag and no
literal `dir="` is.

**No change to the layout** — the layout is correct; only the tests'
matching is wrong. Do not "fix" `_Layout.cshtml` to satisfy a broken
regex.

## The test-first rule

The two named tests are **already red** (verified: both fail with
`Assert.True(htmlTag.Success, "The layout has no <html> tag to pin.")`-
class failures — run them to see the exact shape). Your job is to make
them green by fixing the matching, and the plan's done-when adds: **a
deliberately broken tag still fails** — i.e. after the fix, the pins must
still catch a genuinely wrong layout (a hard-coded `lang="en"` or
`dir="ltr"`). If the anchoring shape you choose makes the pin vacuous
(e.g. it no longer looks at the tag's attributes at all), that violates
the done-when — keep the pin's teeth.

## Rules (from the plan — they apply to every F unit)

- Start from `development`, note the commit you started from, **one
  commit per unit**.
- Read only the files named here (+ the plan's units table row). The
  unit's shape is: the two test files' matching fix. No src changes.
- **Cite ADRs in code comments, never unit codes.** The lane-code ratchet
  is `tools/devx/devx-check.ps1` — run it and keep it green. Note: its
  matching is case-insensitive over src/tests `*.cs`, so any `F<n>`/`I<n>`-
  shaped token you write in a comment counts toward the shrink-only floor —
  the existing files already carry `I01`/`I03` DisplayNames; do not add
  NEW lane-code-shaped tokens (rewrite as "the lang pin"/"the dir pin" or
  cite the ADR).
- The repo's Marten/Wolverine patterns in training data are often older
  majors — check the actual APIs in the current `.csproj`; follow the
  ADRs, not memory.
- **Open questions are asked, not decided.** A `// TODO ❓` is a question
  for Per: stop at it and ask. Don't resolve it "per the don't-pause
  rule".
- Gates: `pwsh tools/check.ps1 -Fast` red set identical to baseline (stash
  and re-run, don't assume — compare violation SETS, not exit codes);
  `python3 tools/society/society-measure.py --check` and
  `python3 tools/ux/ux-measure.py --check` exit 0. If
  `docs/dev/code-map.md` goes stale (devx `code-map` rule), regenerate
  with `pwsh tools/devx/code-map.ps1` and commit it with the unit.

## Files to read first

- `tests/Kumunita.Web.Tests/Localization/HtmlLangAttributeTests.cs` —
  the I01 pin (~line 60-90): `LoadLayoutSource()` + the
  `<html\b[^>]*>` match + the `lang=@effLang` / `EffectiveLanguageCode`
  assertions.
- `tests/Kumunita.Web.Tests/Localization/HtmlDirAttributeTests.cs` —
  the I03 pin (~line 55-90): the same idiom + the `dir=` /
  `TextDirection.For` / no-literal-`dir="` assertions.
- `src/Kumunita.Web/Views/Shared/_Layout.cshtml` (~lines 227-241) — read
  ONLY to confirm the diagnosis (the `@* I01 (E1) ... <html> ... *@`
  comment sits above the real tag). **Do not edit it.**

## Done when

1. Both named test files are green (the I01 lang pin and the I03 dir pin).
2. A deliberately broken tag still fails (the pins keep their teeth — see
   the test-first rule).
3. `pwsh tools/check.ps1 -Fast` red set identical to baseline (the `web`
   step's pre-existing reds must not grow); both measure gates exit 0;
   `tools/devx/devx-check.ps1` green.

## Commit

    test(web): the I01/I03 layout pins match the real <html> tag, not the Razor comment above it (IMPROVE-SOCIETY F14)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). In the body: the commit you started from,
the surfaces covered (the two test files), and how the tests failed before
the change.

After the commit, stamp this file's front matter `landed: <hash>` and
commit that stamp (the lane's convention). Then consult the plan's
"Suggested order" for the next unit (F12b builds on F12a) — its prompt is
a separate file; do not start it here.
