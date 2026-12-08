---
id: i11-prompt
title: "Prompt: IMPROVE-SOCIETY I11 — kiosk viewer pause"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i08-prompt.md
  - tools/society/society-measure.py
lane: improve-society
updated: 2026-12-08
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I11** — the kiosk viewer pause (E10, WCAG 2.2.2).
> **I08 is landed** (`bcae8483`): the skip-to-content link ships and
> `expect.skip_link` is flipped true; `kiosk_no_pause` still measures **1** —
> the gate is waiting for this unit. Do not widen scope.
> **Who is it for:** the next coding agent (fresh context). **When to read
> the rest:** when starting I11 (S00/S01/I01–I08 landed; the gates run green).

# Fresh-context prompt: IMPROVE-SOCIETY I11

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](../../plan-improve-society.md) is merged;
**S00/S01/I01–I08 are landed** (the society/ux gates exist and run green;
`<html lang>`/`<html dir>` render; the skip-to-content link is in). The next
unit is **I11**:

> **I11** — Pause/resume button (`aria-pressed`, `data-kiosk-pause`) + Space
> toggles; paused stops cycling *and* scrolling, refresh continues; keys.
> **Read first:** `client/lib/kiosk.ts`, `Views/Kiosk/Index.cshtml`.
> **Depends:** —. **Done when:** `kiosk_no_pause` 0.

Current state you are building on:

- `src/Kumunita.Web/client/lib/kiosk.ts` (318 lines) is the kiosk playback
  state machine: `schedule(ms, token)` arms a `setTimeout` that calls
  `advance()` (guard `token === showToken`, bumped by `play()`); `play()`
  awaits the frame load, sleeps `PAUSE_MS`, scrolls the framed page, then
  schedules the advance. The change-detection `refresh()` loop
  (`setInterval`, every `data-refresh-interval` seconds) is independent of
  cycling — **paused must stop cycling and scrolling but keep refreshing**
  (the plan card says so).
- The gate regex (`tools/society/society-measure.py`,
  `PAUSE_AFFORDANCE = kiosk-pause\b|\bKeyS\b|"Space"|'Space'`) reads
  `client/lib/kiosk.ts` and measures 1 today; a `data-kiosk-pause` hook or a
  Space toggle in that file flips it to 0. The baseline note
  (`tools/society/society-baseline.json` `generated_from`) is already updated
  for this unit — flip nothing else in the baseline (the count ratchets down
  automatically when the file matches).
- `Views/Kiosk/Index.cshtml` renders `#kiosk-stage` with the slide metas and
  the FullScreen-mode buttons (`.kmb-kiosk-fullscreen-btn` shape:
  `type="button"`, `aria-pressed`, an inline SVG + a `<kw-l>` label, styled
  by the view's own `<style>` block). The pause button follows that shape.
  Keys: the `kiosk.*` namespace
  (`src/Kumunita.Core/Localization/Keys/{en,de,fr,da}/kiosk.json`) — add
  e.g. `kiosk.pause` / `kiosk.resume` to all four languages (de/fr/da
  machine-written; after I15/I17 they land in the unreviewed list
  automatically). The client bundle reads `#kumunita-strings` via `L(key,
  fallback)` — add any new key to the layout's `ClientJsStringKeys` list in
  `_Layout.cshtml` **only if** the button label is resolved client-side; the
  house preference is a server-rendered `<kw-l>` label (see the fullscreen
  button), which needs no bundle entry.

Your work:

1. **The pause state.** A `paused` flag in `kiosk.ts`; a
   `data-kiosk-pause` attribute (or a class) on `#kiosk-stage` toggled by the
   button and by Space (`e.code === 'Space'` / the `key` — guard against a
   focused button double-firing: Space on a focused `<button>` already
   activates it, so either skip the global handler when the event target is
   the pause button, or let the button's own click be the only path and
   document the choice in a comment). Paused: no `advance()` (the schedule
   timer must not fire, or fire-and-return), no scroll (the `play()` awaits
   must stop mid-flight — the `alive()` token idiom already stops stale
   chains; a pause that bumps the token is the clean seam). Resume: resume
   the *current* slide's remaining time (or restart the slide's minimum —
   choose one and comment it).
2. **Refresh continues.** The `setInterval` refresh loop is untouched —
   verify by reading, not by changing it.
3. **The button + keys.** Server-rendered in `Views/Kiosk/Index.cshtml`
   (the fullscreen-button shape: `type="button"`, `aria-pressed="false"`,
   `class="kmb-kiosk-pause-btn"` + the view's `<style>`), label via
   `<kw-l key="kiosk.pause">`; keys in all four languages. No inline `on*`,
   no `<script>` block in the view (the SecGate rule) — the listener lives
   in `kiosk.ts` (the self-guard `if (!stage) return` already makes global
   loading safe).
4. **The test.** `kiosk_no_pause` 0 (the gate regex matches the new hook in
   `kiosk.ts`). The Web suite has no JS-unit harness for `kiosk.ts`
   (structural pins only — see `tests/Kumunita.Web.Tests/Kiosk/`); follow
   whatever idiom `KioskControllerTests.cs` uses for the view, and pin the
   pause hook structurally if the house idiom pins client files (check
   `UgcContentLangDirTests.cs` / the `HtmlLangAttributeTests` shape — extend
   one of those or add a small test; note the choice in the commit message).

## Rules

- **One seam, ≤ ~5 files** (plus the translation JSON). `kiosk.ts`,
  `Views/Kiosk/Index.cshtml`, one test file, the `kiosk.json` ×4 keys. No
  server-side change (the pause is client state; it must not survive a
  reload — that is correct behaviour, comment it).
- New strings go to en/de/fr/da (de/fr/da machine-written).
- Do not touch the change-detection refresh loop's semantics, the
  `data-display-mode` handling, or the slide metas' data attributes.

## Gates before you commit

1. `python3 tools/society/society-measure.py --check` → exit 0 with
   `kiosk_no_pause` 0. `python3 tools/ux/ux-measure.py --check` → exit 0.
2. `pwsh tools/check.ps1 -Fast` — pre-existing reds are NOT yours (at I08
   `bcae8483` the loop fails web (5: SecurityTxtResponseTests, SecGate
   DataClassCoverage ×2, the I01/I03 structural pins — the latter two fail
   because the layout's I03 doc comment contains a literal `<html>` that the
   test regex matches first), docs (ADR index drift 0305/0306), code (35
   violations); verify by `git stash -u` + re-run that the red set is
   identical with and without the change).
3. `git diff --name-status HEAD` shows only the files named above. Nothing
   else.

## Commit

One commit, house style (em dash, lane reference):

    feat(web): kiosk viewer pause — Space/button stops cycling, refresh continues (IMPROVE-SOCIETY I11)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note the `kiosk_no_pause` flip and the test
choice in the body.