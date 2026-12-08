---
id: i23-prompt
title: "Prompt: IMPROVE-SOCIETY I23 — the notice QR code"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i22-prompt.md
  - src/Kumunita.Web/Controllers/NoticeController.cs
  - src/Kumunita.Web/Views/Notice/Index.cshtml
lane: improve-society
updated: 2026-12-08
landed: 186b2eca
landed_stamp: ad9809e1
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I23** — a QR code on the printable notice pages
> (events + announcements) linking to the item's detail route. **I22 is
> landed** (`d34006c5`): the notice routes, the shared notice view, and the
> 404-proof tests exist. I23 is the fourth unit of the **print group**
> (E5, D5). Do not widen scope.
> **Who is it for:** the next coding agent (fresh context). **When to read
> the rest:** when starting I23 (S00/S01/I01–I08/I11/I20/I21/I22 landed).

# Fresh-context prompt: IMPROVE-SOCIETY I23

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](../plan-improve-society.md) is merged; **S00/
S01/I01–I08/I11/I20/I21/I22 are landed** (the gates run green; the kiosk
pause ships; the community-visible predicate is extracted; the print
stylesheet, the notice routes, and their 404-proof tests exist). The next
unit is **I23**:

> **I23** — QR code on the notice linking to the item. `// TODO ❓`
> dependency: a small MIT library (e.g. QRCoder) or a BCL-only encoder? The
> repo prefers BCL-only (`IcsWriter` precedent). **Read first:**
> `src/Kumunita.Web/Controllers/NoticeController.cs`,
> `src/Kumunita.Web/Views/Notice/Index.cshtml`,
> `src/Kumunita.Web/Models/NoticePageViewModel.cs`. **Depends:** I22
> (landed). **Done when:** QR scans to the item URL.

Current state you are building on:

- `src/Kumunita.Web/Controllers/NoticeController.cs` (I22) — the two
  notice routes (`GET /events/{id}/notice`, `GET /announcements/{id}/notice`),
  the `CommunityVisibility`-gated 404 shape, and the shared
  `NoticePageViewModel` projection. The notice routes are **read-only and
  anonymous-safe by the predicate**: the predicate IS the access decision —
  do not widen what any viewer may see.
- `src/Kumunita.Web/Views/Notice/Index.cshtml` (I22) — the one shared
  notice view (title, when/where line, Markdown body, author byline). The
  QR goes here (or in a small partial beside it — your choice, noted in the
  commit message). No second stylesheet (I21's `@media print` block is the
  print path).
- The target URL is the item's **detail** route — `/events/{id}` /
  `/announcements/{id}` — not the notice route itself (the notice page is
  the paper artifact; the scan must land on the live page). Decide whether
  the URL is absolute or relative; note the choice.
- The `// TODO ❓` on the card is the unit's only open question: **a small
  MIT library (e.g. QRCoder) or a BCL-only encoder?** The repo prefers
  BCL-only (the `IcsWriter` precedent — a pure emitter with no dependency).
  A BCL-only encoder (e.g. a QR model-2 byte-mode encoder in
  `src/Kumunita.Web/Security/` or beside `IcsWriter`) keeps the dependency
  count at zero; an MIT library is faster to land but adds a package. Pick
  one, resolve the `// TODO ❓` in the code comment, and record the choice
  in the commit message.

## Rules

- **One seam, ≤ ~5 files + the translation JSON**: the QR encoder (or the
  library wiring), the notice view (or a small partial), the keys. No new
  Core service; no TS; no baseline change (the society gate does not track
  this unit — do not touch `society-baseline.json`).
- The QR is a **display convenience on an already-gated page**: the notice
  route's predicate already decided visibility; the QR adds no access
  surface. A restricted item is still a plain 404 before any QR renders.
- Do not touch the kiosk state machine, the layout, the stylesheet's screen
  rules, or the notice routes' access logic.

## Gates before you commit

1. `python3 tools/society/society-measure.py --check` → exit 0 (counts
   unchanged: `html_lang_static` 0, `ugc_render_no_lang` 9, `kiosk_no_pause`
   0; `print_stylesheet` true stays true). `python3 tools/ux/ux-measure.py
   --check` → exit 0.
2. A QR-scans-to-the-item-URL test (the card's "Done when"): encode the
   event detail URL and the announcement detail URL, decode (or pin the
   module matrix against a known-good reference), and assert the URL is the
   item's detail route. Mirror the harness idiom of the existing controller
   tests (NSubstitute direct-construction; check
   `tests/Kumunita.Web.Tests/` first — a context folder, not the project
   root, or the `test-files-at-root` devx rule fails).
3. `pwsh tools/check.ps1 -Fast` — pre-existing reds are NOT yours (at I22
   `d34006c5` verify the red set by `git stash -u` + re-run that it is
   identical with and without the change; do not assume the counts). Watch
   the `lane-codes-ratchet` devx rule: a literal like `A4` in a comment
   counts as a lane code — spell paper size as "paper page" in comments.
4. `git diff --name-status HEAD` shows only the files named above + the
   translation JSON. Nothing else.

## Commit

One commit, house style (em dash, lane reference):

    feat(web): QR code on the printable notice pages — scans to the item's detail route (IMPROVE-SOCIETY I23)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note the encoder choice (BCL-only vs. MIT
library) and the URL shape (absolute vs. relative) in the body.

After the commit: stamp this file's front matter with `landed: <hash>` (the
i22-prompt.md precedent) so the next fresh agent can see the unit shipped.