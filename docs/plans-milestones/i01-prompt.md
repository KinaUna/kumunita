---
id: i01-prompt
title: "Prompt: IMPROVE-SOCIETY I01 — the effective <html lang>"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/s01-prompt.md
  - docs/dev/razor-verification.md
  - docs/dev/testing-and-ci.md
lane: improve-society
updated: 2026-11-22
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I01** — the first scale-A unit: the `<html lang>`
> attribute stops being a hard-coded `lang="en"` and is rendered from the
> already-resolved per-request effective language (E1). One view change,
> one integration test, no Core changes, no ADR (the ADR 0308 batch starts
> at I30).
> **Who is it for:** the next coding agent (fresh context). **When to read
> the rest:** when starting I01 (S00 + S01 landed — the gate this unit
> turns green exists and runs in CI).

# Fresh-context prompt: IMPROVE-SOCIETY I01

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](plan-improve-society.md) is merged; **S00 is
landed** (`tools/society/society-measure.py` + `society-baseline.json`) and
**S01 is landed** (the `society-report` CI job runs
`python3 tools/society/society-measure.py --check`). The next unit is
**I01** (the plan's "Language & structure" table, first row):

> **I01** — `<html lang="@effLang">` from the already-resolved effective
> language; integration test (de cookie → `lang="de"`).
> **Read first:** `_Layout.cshtml:120-215`, one Web test using the
> language cookie. **Done when:** `html_lang_static` 0.

This is **one seam**: the layout's `<html>` tag gets its `lang` from the
same effective-language chain the rest of the layout already resolves —
the finding is that the layout resolves it 5× in-method yet the tag is
static (E1: "parts work, seams don't"). Do not touch Core, the measure
script, the baseline, or any other view.

## The deliverable

`src/Kumunita.Web/Views/Shared/_Layout.cshtml`:

1. In the async `@{}` block (which already injects
   `ITranslationProvider`, `ILocalizationService`, `IHttpContextAccessor`
   at the top), resolve the effective language **once** with the existing
   helper — `EffectiveLanguageCode.ResolveAsync(HttpContextAccessor.HttpContext?.Request, Localization, Translation)`
   (`src/Kumunita.Web/Security/EffectiveLanguageCode.cs`). It is fail-safe:
   always returns a concrete enabled BCP-47 code, falling to `en` when the
   services are null (non-HTTP render) — no try/catch needed around this
   call.
2. Change the tag (currently line ~213):
   `<html lang="en" data-kmb-palette=...>` → `<html lang="@effLang" ...>`.
   Keep the other attributes exactly as they are.

That is the whole code change. The society gate's `count_html_lang_static()`
regex only matches a **literal quoted** `lang="..."` in a shared view — a
Razor `@` expression is credited, so `html_lang_static` drops to 0 (below
the baseline 1 → the ratchet stays green, **no re-baseline needed**).

## Integration test

Add one Web test (new file under `tests/Kumunita.Web.Tests/`, e.g.
`HtmlLangAttributeTests.cs`): render a page **with** the
`kumunita.locale` cookie set to `de` and assert the response HTML starts
with `lang="de"` on the `<html>` element; and, for the default floor, no
cookie → `lang="en"`. Copy the harness shape from an existing Web test that
sets a request cookie (e.g. the theme tests use the `kumunita.theme`
cookie — same pattern, different name). House gotchas: the Web suite has
**no EF InMemory provider** (Postgres fixture for anything Identity-touching
— a bare layout render likely needs none), and xunit v3's `Assert` rejects a
trailing message argument (use `Assert.True(cond, "msg")` only where the
overload takes it).

## Gates before you commit

1. **Gate turns green:** `python3 tools/society/society-measure.py --check`
   → exit 0, `html_lang_static` 0 in the table.
2. **No regressions:** `python3 tools/ux/ux-measure.py --check` → exit 0.
3. **Tests:** the new test(s) pass; the web suite has no new failures
   (`pwsh tools/check.ps1 -Fast` — build → tsc → web → core).
4. **Scope:** `git diff --name-status` shows exactly
   `M  src/Kumunita.Web/Views/Shared/_Layout.cshtml` and
   `A  tests/Kumunita.Web.Tests/<your test file>.cs` and nothing else.

## Commit

One commit, house style (em dash, lane reference):

    feat(web): html lang — the <html> tag renders the resolved effective language (IMPROVE-SOCIETY I01)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body).
