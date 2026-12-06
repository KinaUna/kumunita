---
id: i04-prompt
title: "Prompt: IMPROVE-SOCIETY I04 — lang/dir on user content via _MentionRenderer"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/i03-prompt.md
  - docs/dev/testing-and-ci.md
lane: improve-society
updated: 2026-12-06
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I04** — user content carries its authored-in language:
> `_MentionRenderer` accepts the content's language code and wraps the body in
> `<div lang dir>` (blank/unknown → no attributes). One seam: the model record,
> the partial, and the call sites that render authored content through it.
> I02's `TextDirection.For` stays the single source of truth for `dir`. No
> baseline change (I04 does not flip a `society-baseline` expect entry; the
> `ugc_render_no_lang` count moves in I05–I07). No ADR (D6 is decided in the
> plan). No Core changes.
> **Who is it for:** the next coding agent (fresh context). **When to read
> the rest:** when starting I04 (S00, S01, I01, I02, I03 landed — the gates
> run green; `<html lang>`/`<html dir>` are done; `TextDirection` is in Core).

# Fresh-context prompt: IMPROVE-SOCIETY I04

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](plan-improve-society.md) is merged; **S00/S01/I01/
I02/I03 are landed** (the society/ux gates exist and run green; `<html lang>`
and `<html dir>` render; `bootstrap.rtl.min.css` loads for RTL;
`TextDirection.For(code)` → `ltr`/`rtl` is in `Kumunita.Core.Localization`
with 26 unit tests + I03's wiring pin). The next unit is **I04** (the plan's
"Language & structure" table):

> **I04** — `lang`/`dir` on user content: `_MentionRenderer` accepts the
> content's language code and wraps the body in `<div lang dir>`
> (blank/unknown → no attribute); tests.
> **Read first:** `Shared/_MentionRenderer.cshtml`, `Post.cs:80-90`.
> **Depends:** I02. **Done when:** partial emits both attributes.

This is **one seam**: the mention-renderer boundary that already renders every
authored-content body (Markdown → mention links → `Html.Raw`). The authored-in
language (`Post.LanguageCode`, ADR 0018) is already on the docs and carried
**additively** on the view models (`OriginalLanguageCode` on the group-post and
announcement shapes, TD lane ADR 0027). Do not touch `TextDirection.cs`, any
controller, any Core file, the measure script, or any view beyond the ones the
model record reaches.

## The seam, in the real code today

- `src/Kumunita.Web/Views/Shared/MentionBodyModel.cs` — `public sealed record
  MentionBodyModel(string Body, string AuthorId);`. I04 adds the language: the
  record gains a language parameter (positional; **keep it last** so existing
  two-arg constructions still compile — the call sites that do not have a
  language stay two-arg).
- `src/Kumunita.Web/Views/Shared/_MentionRenderer.cshtml` — renders
  `MarkdownRenderer.RenderHtml(Model.Body)` (the frozen one-renderer pin —
  **unchanged**), runs the M36 mention pass, emits `@Html.Raw(final)`. I04
  wraps the emitted fragment in `<div lang=... dir=...>` **only when the
  content carries a language**; blank/unknown → no attributes (fail-safe: an
  unknown code must never throw and must never misattribute).
- Call sites rendering authored content through the partial (grep
  `_MentionRenderer` for the full list): `Posts/Detail`,
  `Shared/_PostReply`, `Groups/PostDetail`, `Groups/_GroupPostReplies`,
  `Announcement/Detail`, `Event/Detail`, `Groups/EventDetail`,
  `Todos/_TodoComments`, `Page/Show`, `Messages/Thread`,
  `GroupMessages/Thread`, `Shared/_MentionRendererPlain`, `Todos/_TodoDisplay`,
  `Boards/*`. The docs' `LanguageCode` is on `Post.cs:86` and on the view
  models as `OriginalLanguageCode` — a **read, never a write** (TD·7).

## The deliverable

### 1. `MentionBodyModel.cs` — the model

Add the language as a **third positional parameter with a default** (empty
string = no attribute), so existing two-arg call sites compile unchanged:

```csharp
public sealed record MentionBodyModel(string Body, string AuthorId, string LanguageCode = "");
```

Update the record's XML doc: the language is the content's authored-in BCP-47
code (ADR 0018), empty/unset renders no `lang`/`dir` attributes (the fail-safe).

### 2. `_MentionRenderer.cshtml` — the wrapper

Compute the direction through `Kumunita.Core.Localization.TextDirection.For`
(I02 — the single source of truth, do not re-derive the RTL set here):

```csharp
@{
    // I04: the content's authored-in language → lang/dir attributes (fail-safe).
    string? contentLang = string.IsNullOrWhiteSpace(Model.LanguageCode) ? null : Model.LanguageCode;
    string contentDir = contentLang is null ? null : Kumunita.Core.Localization.TextDirection.For(contentLang);
}
```

Then emit: `@Html.Raw(...)` becomes the wrapped fragment — when `contentLang`
is non-null, `<div lang="@contentLang" dir="@contentDir">@Html.Raw(final)</div>`;
otherwise the bare `@Html.Raw(final)` (no wrapper — the exact current render).
The wrapper is **server-rendered markup, not JS**; no inline `on*`, no
`<script>` (the SecGate rule).

### 3. Call sites — pass the authored language where the view model has it

Pass the content's language code at the call sites whose model carries it
(`OriginalLanguageCode` on the group-post/announcement shapes, TD lane; the
post model on `Posts/Detail`). A surface with **no** stored language keeps the
two-arg construction — the fail-safe, recorded as a justified survivor in I07
if it stays. Do not widen scope beyond the content-language hand-off.

### 4. Tests — `tests/Kumunita.Web.Tests/Localization/`

New file (the `Localization/` folder — the `test-files-at-root` gate is
shrink-only). Model on `HtmlDirAttributeTests.cs` (I03) /
`HtmlLangAttributeTests.cs` (I01) — the house idiom for structural pins
without a RazorPage/TestServer harness:

- **Behavioural:** `TextDirection.For("ar")` → `rtl`, `For("en")` → `ltr`,
  `For("")`/`For(null)` → `ltr` (fail-safe) — pins the wiring's direction
  source (I02's contract; not a re-test of For's own correctness).
- **Structural:** the partial source carries both `lang=` and `dir=` bound to
  `TextDirection.For` (a literal `lang="..."` would pin one language on every
  page — assert the attribute is a Razor expression). Regex the partial source
  (the `LoadLayoutSource` idiom).
- No NSubstitute, no `DefaultHttpContext`, no Postgres fixture.

## Gates before you commit

1. **No regression:** `python3 tools/society/society-measure.py --check` →
   exit 0 (no tracked count increased; `ugc_render_no_lang` moves in I05–I07,
   not here — the partial gaining `lang=`/`dir=` may already flip it, which is
   fine: the count may only go down). `python3 tools/ux/ux-measure.py --check`
   → exit 0.
2. **Tests + build:** `pwsh tools/check.ps1 -Fast` — the new tests pass; the
   pre-existing reds are NOT yours (verify by `git stash` + re-run if a step
   fails: at `9fd595b3` the web step has 3 known-failed tests, docs has the
   ADR-index drift, code has 34 violations incl. `_Layout.cshtml` over the
   600 ceiling).
3. **Scope:** `git diff --name-status HEAD` shows only the files above —
   `MentionBodyModel.cs`, `_MentionRenderer.cshtml`, the call sites that pass
   a language, and the new test. Nothing else.

## Commit

One commit, house style (em dash, lane reference):

    feat(web): ugc content lang/dir — _MentionRenderer wraps the body (IMPROVE-SOCIETY I04)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body).