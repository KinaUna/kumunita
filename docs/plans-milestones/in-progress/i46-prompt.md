---
id: i46-prompt
title: "Prompt: IMPROVE-SOCIETY I46 — the _Byline partial, batch 3"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i45-prompt.md
lane: improve-society
updated: 2026-12-09
landed: 59bb88f8
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I46** — the `_Byline` partial, batch 3:
> `Projects/*`, `Todos/*`, `Boards/BoardIndex`,
> `Boards/_BoardBylineLinksTags`, `Goals/GoalDetail`. **Done when:**
> identical render (snapshot test). Do not widen scope. **Who is it
> for:** the next coding agent (fresh context). **When to read the
> rest:** when starting I46 (I45 landed at `43458e9b`).

# Fresh-context prompt: IMPROVE-SOCIETY I46

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](../plan-improve-society.md) is merged;
**S00/S01/I01–I08/I11/I20–I25 are landed, I44 (the `_Byline`
partial, batch 1) shipped at `ff22a4b0`, and I45 (batch 2) shipped at
`43458e9b`**. The next unit is **I46**:

> **I46** — `_Byline` batch 3: `Projects/*`, `Todos/*`,
> `Boards/BoardIndex`, `Boards/_BoardBylineLinksTags`,
> `Goals/GoalDetail`. **Depends:** I44. **Done when:** identical render
> (snapshot test).

Current state you are building on:

- `src/Kumunita.Web/Views/Shared/_Byline.cshtml` + `BylineModel.cs`
  exist (I44). The model is `(DisplayName, SubjectId, WhenHtml)`, where
  `WhenHtml` is a `RenderFragment` (`Microsoft.AspNetCore.Components` —
  the views that use it need `@using Microsoft.AspNetCore.Components` +
  `@using Kumunita.Web.Views.Shared`). The partial renders the ADR
  0185/0186 author stack (`airy-post-author` → `name` + `when`). Note:
  the partial's author span does NOT carry the `kw-avatar` — the avatar
  stays in the calling view (batch 1 and 2 moved views kept their own
  `<kw-avatar>` line beside the `<partial>` call; follow that idiom).
- I44 moved four views onto it (Posts/Index, Posts/Detail, Groups/Detail,
  Groups/PostDetail); I45 moved two more (Announcement/Index,
  Announcement/Detail). Read
  `tests/Kumunita.Web.Tests/Byline/BylinePartialTests.cs` — it pins both
  batches' moved views and the recorded justified survivors
  (`Groups/_GroupPostReplies`, `Shared/_PostReply`, `Event/Detail`,
  `Event/_EventCard`, `Blog/Feed`, `Page/Show`, `Inventory/Detail`,
  `Moderation/Index`, `Moderation/Resolve`). Your batch extends it, it
  does not contradict it.
- **Shape check first, per view.** The lesson of batches 1–2: the "author
  renders" are not one shape. Move a view onto the partial only where the
  render comes out byte-identical; otherwise it stays a justified
  survivor, recorded in the test and the commit body. Do not reshape a
  view to fit the partial — the extraction is invisible. From a quick
  scan, expect at least these NOT to be the partial's stack (verify):
  `Todos/_TodoComments` + `Todos/_TodoSubtasksBoards` (plain name spans,
  `fw-semibold`), `Todos/TodosIndex` (`kmb-assignee` row),
  `Goals/GoalDetail` (plain `@Model.AuthorDisplayName`),
  `Projects/ProjectsIndex` (plain card author), `Boards/BoardIndex`
  (plain `@row.AuthorDisplayName`). The likeliest genuine match is
  `Boards/_BoardBylineLinksTags` — it carries the exact `airy-post-author`
  → `name` + `when` stack — but its when-line differs in shape (a
  `Created`/`Modified` label pair, not a bare `kw-dt`); the `WhenHtml`
  RenderFragment lets the caller own that, so it CAN move if the render is
  byte-identical. Verify, don't assume.
- Razor `@<text>` cannot sit inline inside an HTML attribute — hoist it
  into a `@{ var _bylineWhen = (RenderFragment)(@<text>…); }` block before
  the `<partial>` call (the I44/I45 pattern).

## Rules

- **One seam, ≤ ~5 files + the test** beyond the named views: extend
  `BylinePartialTests` (or add one test file under
  `tests/Kumunita.Web.Tests/Byline/`). No new controller action, no TS,
  no CSS, no change to `society-baseline.json`.
- Every view named above that renders an author name moves onto the
  partial **if** the render is identical; survivors are recorded, not
  forced. The plan's I46 "done when" is: *no view renders an author name
  outside `_Byline` (script check)* — read that as: the batch closes the
  remaining stacks that genuinely match; anything that doesn't is a
  recorded survivor, not a reshape.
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

    feat(web): the _Byline batch 3 — move the project/todo/board/goal author renders onto the partial where identical (IMPROVE-SOCIETY I46)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note which views moved and which stayed
survivors in the body.

After the commit: stamp this file's front matter with `landed: <hash>` so
the next fresh agent can see the unit shipped.
