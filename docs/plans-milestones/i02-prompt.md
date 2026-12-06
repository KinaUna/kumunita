---
id: i02-prompt
title: "Prompt: IMPROVE-SOCIETY I02 — the TextDirection pure function"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/i01-prompt.md
  - docs/dev/testing-and-ci.md
lane: improve-society
updated: 2026-11-22
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I02** — a pure `TextDirection.For(code)` → `ltr`/`rtl`
> in `Kumunita.Core.Localization` (the closed RTL list, region subtags
> ignored), plus its unit tests. One new Core file, one new Core.Tests file.
> No view, no HTTP, no gate count moves (the `rtl_dir_support` `expect`
> flips at **I03**, not here), no ADR (D6 is already decided in the plan's
> Decisions table — this is the plumbing it names).
> **Who is it for:** the next coding agent (fresh context). **When to read
> the rest:** when starting I02 (S00, S01, I01 landed — the society/ux
> gates exist and run green; I03 will call this function).

# Fresh-context prompt: IMPROVE-SOCIETY I02

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](plan-improve-society.md) is merged; **S00/S01/I01
are landed** (`society-measure.py` + baseline + the CI `society-report`
step exist and run green; the `<html lang>` unit is done). The next unit is
**I02** (the plan's "Language & structure" table, second row):

> **I02** — Pure `TextDirection.For(code)` → `ltr`/`rtl` (closed RTL list:
> ar, he, fa, ur, ps, sd, ug, yi, dv, ckb; region subtags ignored); unit
> tests.
> **Read first:** `Localization/LanguageCatalog.cs`. **Done when:** tests
> green.

This is **one seam**: a pure, HTTP-free static function in Core. It is the
single source of truth for "which direction is this language written in"
that **I03** (the `<html dir>` + Bootstrap-RTL wiring) and the I04–I07
content-`lang`/`dir` batches will all call — so it has to be right, closed,
and trivially testable. Do not touch any view, the measure scripts, the
baseline, or any other file.

## The deliverable

`src/Kumunita.Core/Localization/TextDirection.cs` — one static class in
`Kumunita.Core.Localization` (the same namespace as `LanguageCatalog`):

1. `public const string Ltr = "ltr"` and `public const string Rtl = "rtl"`
   (the two `dir` attribute values — named so I03 and the content batches
   don't re-type them).
2. `public static string For(string? code)` → `Ltr` or `Rtl`.

The rules, exactly as the plan states them:

- **Closed RTL list** — the only RTL languages are these ten primary
  subtags: `ar`, `he`, `fa`, `ur`, `ps`, `sd`, `ug`, `yi`, `dv`, `ckb`.
  Everything else (including every language the catalog already ships —
  en, de, fr, da, pl, …) is `ltr`. Do **not** add "reasonable" extras
  (no `arb`, no other script aliases); the list is closed and the test
  pins it.
- **Region / script subtags ignored** — `For` looks at the **primary**
  subtag only (the part before the first `-`). `ar-EG` and `ar-XA` are
  `rtl`; `en-GB` is `ltr`. (`ckb` itself is a script-flavoured code that
  *is* a primary subtag here — it's in the closed list as written.)
- **Case-insensitive** — `AR` == `ar`.
- **Fail-safe** — `null`, `""`, whitespace, or any code with no primary
  subtag returns `Ltr` (LTR is the platform default; a bad code must never
  throw and must never flip direction).

A clean shape: a `static readonly HashSet<string>` of the ten codes built
with `StringComparer.OrdinalIgnoreCase`, take `code.Split('-')[0]`, and
`Contains` it. That's the whole function.

## Unit tests

New file `tests/Kumunita.Core.Tests/Localization/TextDirectionTests.cs`
(**in the `Localization/` folder, not the test project root** — the
`test-files-at-root` gate is shrink-only). Pin every rule above:

- Each of the ten closed-list codes → `Rtl` (e.g. `ar`, `he`, `fa`, `ur`,
  `ps`, `sd`, `ug`, `yi`, `dv`, `ckb`).
- Known-LTR codes → `Ltr` (`en`, `de`, `fr`, `da`, `pl`).
- Region ignored: `ar-EG` → `Rtl`, `ar-XA` → `Rtl`, `en-GB` → `Ltr`.
- Case-insensitive: `AR` → `Rtl`, `He` → `Rtl`, `En` → `Ltr`.
- Fail-safe: `For(null)` → `Ltr`, `For("")` → `Ltr`, `For("   ")` → `Ltr`.
- **Closedness** — a code that is *not* in the list is `Ltr` (e.g.
  `For("xx")` → `Ltr`); this is what keeps the list closed.

House gotchas (both will bite): this is a **pure** function — no
NSubstitute, no `DefaultHttpContext`, no Postgres fixture needed. And
xunit v3's `Assert` **rejects a trailing message** on `Equal`/`Contains` —
use `Assert.Equal(expected, actual)` bare, or `Assert.True(cond, "msg")`
only where the overload takes it.

## Gates before you commit

1. **No regression:** `python3 tools/society/society-measure.py --check`
   → exit 0 (every count unchanged — I02 moves no gate).
2. **No regression:** `python3 tools/ux/ux-measure.py --check` → exit 0.
3. **Tests + build:** `pwsh tools/check.ps1 -Fast` — the new tests pass,
   the Core build is green, and the web suite has no *new* failures (the
   known pre-existing `SecGate` reds are not yours).
4. **Scope:** `git diff --name-status` shows exactly
   `A  src/Kumunita.Core/Localization/TextDirection.cs` and
   `A  tests/Kumunita.Core.Tests/Localization/TextDirectionTests.cs`
   and nothing else.

## Commit

One commit, house style (em dash, lane reference):

    feat(core): TextDirection — pure ltr/rtl for a BCP-47 code, closed RTL list (IMPROVE-SOCIETY I02)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body).
