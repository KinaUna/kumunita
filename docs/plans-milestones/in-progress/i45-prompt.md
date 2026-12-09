---
id: i45-prompt
title: "Prompt: IMPROVE-SOCIETY I45 — the _Byline partial, batch 2"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i44-prompt.md
lane: improve-society
updated: 2026-12-09
landed: 43458e9b
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I45** — the `_Byline` partial, batch 2:
> `Announcement/*`, `Event/Detail`, `Event/_EventCard`, `Blog/Feed`,
> `Page/Show`, `Inventory/Detail`, `Moderation/Index`,
> `Moderation/Resolve`. **Done when:** identical render (snapshot test).
> Do not widen scope. **Who is it for:** the next coding agent (fresh
> context). **When to read the rest:** when starting I45 (I44 landed at
> `ff22a4b0`).

# Fresh-context prompt: IMPROVE-SOCIETY I45

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](../plan-improve-society.md) is merged;
**S00/S01/I01–I08/I11/I20–I25 are landed, and I44 (the `_Byline`
partial, batch 1) shipped at `ff22a4b0`**. The next unit is **I45**:

> **I45** — `_Byline` batch 2: `Announcement/*`, `Event/Detail`,
> `Event/_EventCard`, `Blog/Feed`, `Page/Show`, `Inventory/Detail`,
> `Moderation/Index`, `Moderation/Resolve`. **Depends:** I44. **Done
> when:** identical render (snapshot test).

Current state you are building on:

- `src/Kumunita.Web/Views/Shared/_Byline.cshtml` + `BylineModel.cs`
  exist (I44). The model is `(DisplayName, SubjectId, WhenHtml)`, where
  `WhenHtml` is a `RenderFragment` (`Microsoft.AspNetCore.Components` —
  the views that use it need `@using Microsoft.AspNetCore.Components` +
  `@using Kumunita.Web.Views.Shared`). The partial renders the ADR
  0185/0186 author stack (`airy-post-author` → `name` + `when`).
- I44 moved four views onto it (Posts/Index, Posts/Detail,
  Groups/Detail, Groups/PostDetail) and recorded justified survivors:
  `Groups/_GroupPostReplies`, `Shared/_PostReply` (the right-aligned
  reply rows) and `Groups/EventDetail` (its own `kmb-detail-author`
  wrapper) keep their own render. Read
  `tests/Kumunita.Web.Tests/Byline/BylinePartialTests.cs` — it pins that
  state; your batch extends it, it does not contradict it.
- **Shape check first, per view.** I44's lesson: the six "author renders"
  were not one shape. Move a view onto the partial only where the render
  comes out byte-identical; otherwise it stays a justified survivor,
  recorded in the test and the commit body. Do not reshape a view to fit
  the partial — the extraction is invisible.
- Razor `@<text>` cannot sit inline inside an HTML attribute — hoist it
  into a `@{ var _bylineWhen = (RenderFragment)(@<text>…); }` block before
  the `<partial>` call (the I44 pattern).

## Rules

- **One seam, ≤ ~5 files + the test** beyond the named views: extend
  `BylinePartialTests` (or add one test file under
  `tests/Kumunita.Web.Tests/Byline/`). No new controller action, no TS, no
  CSS, no change to `society-baseline.json`.
- Every view named above that renders an author name moves onto the
  partial **if** the render is identical; survivors are recorded, not
  forced. `Groups/EventDetail` was already recorded as a survivor by I44 —
  leave it unless the shapes genuinely match.
- New strings go to en/de/fr/da if any. A view never carries an inline
  `on*` handler or `<script>` block (the SecGate rule).

## Gates before you commit

1. `python3 tools/society/society-measure.py --check` → exit 0.
   `python3 tools/ux/ux-measure.py --check` → exit 0.
2. `pwsh tools/check.ps1 -Fast` — the pre-existing red set is NOT yours
   (verify by `git stash -u` + re-run that the set is identical with and
   without the change; do not assume the counts).
3. `git diff --name-status HEAD` shows only the named views + your test.
   Nothing else.

## Commit

One commit, house style (em dash, lane reference):

    feat(web): the _Byline batch 2 — move the announcement/event/blog/page/inventory/moderation author renders onto the partial (IMPROVE-SOCIETY I45)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note which views moved and which stayed
survivors in the body.

After the commit: stamp this file's front matter with `landed: <hash>` so
the next fresh agent can see the unit shipped.