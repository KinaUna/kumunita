---
id: i47-prompt
title: "Prompt: IMPROVE-SOCIETY I47 — the \"· via {helper}\" label on _Byline"
tier: archive
kind: plan
status: done
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i46-prompt.md
lane: improve-society
updated: 2026-12-15
landed: 214a8ec4
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I47** — the `_Byline` "· via {helper}" label when
> `ActedById` ≠ author, plus the RSVP marker. **Done when:** label visible
> on all surfaces. **Who is it for:** the next coding agent (fresh
> context). **When to read the rest:** when starting I47 (I44 shipped at
> `ff22a4b0`, I45 at `43458e9b`, I46 at `59bb88f8`; the write-side
> `ActedById` lanes I41 `b7f9c260`, I42 `8cb7e890`, I43 `64fba44b` are
> landed).

# Fresh-context prompt: IMPROVE-SOCIETY I47

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](plan-improve-society.md) is merged;
**S00/S01/I01–I08/I11/I20–I25 are landed, the `_Byline` partial's
batches 1–3 shipped (I44 `ff22a4b0`, I45 `43458e9b`, I46 `59bb88f8`)**.
The next unit is **I47**:

> **I47** — `_Byline` renders "· via {helper}" when `ActedById` ≠
> author; RSVP marker; keys; tests. **Depends:** I41–I46. **Done when:**
> label visible on all surfaces.

Current state you are building on:

- `src/Kumunita.Web/Views/Shared/_Byline.cshtml` + `BylineModel.cs`
  exist. The model is `(DisplayName, SubjectId, WhenHtml)`, where
  `WhenHtml` is a `RenderFragment` (`Microsoft.AspNetCore.Components` —
  the views that use it need `@using Microsoft.AspNetCore.Components` +
  `@using Kumunita.Web.Views.Shared`). The partial renders the ADR
  0185/0186 author stack (`airy-post-author` → `name` + `when`). The
  partial's author span does NOT carry the `kw-avatar` — the avatar stays
  in the calling view (the batches 1–3 idiom).
- Batches 1–3 moved the matching author renders onto it; the rest are
  recorded as justified survivors in
  `tests/Kumunita.Web.Tests/Byline/BylinePartialTests.cs` (read it — your
  change extends it, it does not contradict it). Views using the partial
  hoist their when-line into
  `@{ var _bylineWhen = (RenderFragment)(@<text>…); }` before the
  `<partial>` call (the I44/I45/I46 pattern).
- **Dependency state (verified 2026-12-13): I41–I43 ARE landed** — the
  `ActedById` write-side fields exist on `Post` / `PostReply` / `GroupPost`
  / `GroupPostReply` (I41 `b7f9c260`), `AnnouncementComment` / `TodoComment`
  / `EventRsvp` / `InventoryCheckout` (I42 `8cb7e890`), and `Message` /
  `GroupMessage` (I43 `64fba44b`). Re-grep the source for `ActedById` /
  `ActingAs` to confirm the current shape before writing; the "· via
  {helper}" label renders off the recorded pair (sender/author id +
  `ActedById`). Do NOT widen I47 into the helper core (I30–I40) — that is
  a separate, large lane; verify the state and stop at the dependency.

## Rules

- **One seam, ≤ ~5 files + the test**: extend `BylinePartialTests` (or
  add one test file under `tests/Kumunita.Web.Tests/Byline/`). No new
  controller action, no TS, no CSS, no change to `society-baseline.json`.
- New strings go to en/de/fr/da if any. A view never carries an inline
  `on*` handler or `<script>` block (the SecGate rule).
- Do not reshape a view to fit the partial — the extraction is invisible
  (the batches 1–3 rule). The RSVP marker is part of this unit per the
  plan card: check what the plan's I47 card means by it (search the plan
  + ADRs for "RSVP marker" before writing anything) and scope to it.

## Gates before you commit

1. `python3 tools/society/society-measure.py --check` → exit 0.
   `python3 tools/ux/ux-measure.py --check` → exit 0.
2. `pwsh tools/check.ps1 -Fast` — the pre-existing red set is NOT yours
   (verify by `git stash -u` + re-run that the set is identical with and
   without the change; do not assume the counts).
3. `git diff --name-status HEAD` shows only the files the unit touches.
   Nothing else.

## Commit

One commit, house style (em dash, lane reference):

    feat(web): the _Byline "· via {helper}" label — … (IMPROVE-SOCIETY I47)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note in the body which surfaces carry the
label and what stayed out of scope (e.g. the `ActedById` dependency if it
blocks the full unit).

After the commit: stamp this file's front matter with `landed: <hash>` so
the next fresh agent can see the unit shipped. If the dependency check
blocks the unit, do NOT stamp it landed — record the finding in the commit
body instead.