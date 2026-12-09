---
id: i44-prompt
title: "Prompt: IMPROVE-SOCIETY I44 — the _Byline partial, batch 1"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i43-prompt.md
  - docs/plans-milestones/in-progress/i25-prompt.md
lane: improve-society
updated: 2026-12-09
landed: ff22a4b0
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I44** — the `_Byline` partial (author name + link +
> time) — batch 1: `Posts/*`, `Shared/_PostReply`, `Groups/PostDetail`,
> `Groups/_GroupPostReplies`, `Groups/Detail`, `Groups/EventDetail`.
> **Done when:** identical render (snapshot test). Do not widen scope.
> **Who is it for:** the next coding agent (fresh context). **When to read
> the rest:** when starting I44 (S00/S01/I01–I08/I11/I20–I25 landed).

# Fresh-context prompt: IMPROVE-SOCIETY I44

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](../plan-improve-society.md) is merged; **S00/
S01/I01–I08/I11/I20–I25 are landed** (the gates run green; the kiosk pause
ships; the community-visible predicate is extracted; the print stylesheet,
the notice routes, their 404-proof tests, the notice QR, and the weekly
printable sheet all exist; the calendar and admin hub link to it). The next
unit is **I44**:

> **I44** — `_Byline` partial (author name + link + time) — batch 1:
> `Posts/*`, `Shared/_PostReply`, `Groups/PostDetail`,
> `Groups/_GroupPostReplies`, `Groups/Detail`, `Groups/EventDetail`.
> **Read first:** the six views named above, one of them to learn the
> current author-render shape (the plan's E4 evidence: "25 views render the
> author directly"), and `docs/dev/recipes.md` for the view/partial
> conventions. **Depends:** none. **Done when:** identical render (snapshot
> test).

Current state you are building on:

- The six views render the author name directly today — no shared partial
  exists. I44 extracts that shape into one `_Byline` partial; I45–I46 move
  the remaining views onto it; I47 adds the "· via {helper}" label when
  `ActedById` ≠ author.
- The `_Byline` partial is new: create it under `src/Kumunita.Web/Views/
  Shared/`. Mirror the shape of the existing author renders (the author
  name + link + time) so the extraction is invisible to the reader.
- The partial is a Razor partial (`_Byline.cshtml`) — not a TagHelper, not
  a view component. Keep it simple: one `<partial>` call per view, passing
  the author id + time.
- The snapshot test pins the render: before I44, capture the current
  author-name HTML from one of the six views (e.g. `Posts/Detail`); after
  I44, the same HTML must come out of the partial. If the shape differs,
  the partial is wrong.

## Rules

- **One seam, ≤ ~5 files + the test**: the `_Byline` partial, the six views
  that move onto it, one snapshot test. No new controller action, no new
  view model, no TS, no CSS. Do not touch `society-baseline.json`.
- The six views keep their current author-render shape exactly — the
  extraction is invisible. If a view's author render differs from the others,
  the partial must accommodate both shapes (or the view keeps its own render
  and is recorded as a justified survivor — but try the partial first).
- The partial is `Shared/_Byline.cshtml` — the leading underscore marks it
  as a partial (the `_MentionRenderer.cshtml` precedent). It is not a
  public surface.
- New strings go to en/de/fr/da if any (the author-name label may already
  exist as a key — check before adding). A view never carries an inline
  `on*` handler or `<script>` block (the SecGate rule).

## Gates before you commit

1. `python3 tools/society/society-measure.py --check` → exit 0 (counts
   unchanged). `python3 tools/ux/ux-measure.py --check` → exit 0.
2. `pwsh tools/check.ps1 -Fast` — pre-existing reds are NOT yours (at
   I25 `4bb59c08` the baseline red set is: 5 Web-suite failures — the two
   `HtmlLangAttributeTests` pins, the two `SecGate.DataClassCoverageTests`,
   and `SecurityTxtResponseTests` — plus the `web`, `docs`, `code` check
   steps; verify by `git stash -u` + re-run that the set is identical with
   and without the change; do not assume the counts).
3. `git diff --name-status HEAD` shows only the files named above + the
   snapshot test. Nothing else.

## Commit

One commit, house style (em dash, lane reference):

    feat(web): the _Byline partial — author name + link + time, batch 1 (IMPROVE-SOCIETY I44)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note the six views you moved onto the
partial and the snapshot test's path in the body.

After the commit: stamp this file's front matter with `landed: <hash>` (the
i25 precedent) so the next fresh agent can see the unit shipped.