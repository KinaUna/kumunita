---
id: i21-prompt
title: "Prompt: IMPROVE-SOCIETY I21 — the print stylesheet"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i20-prompt.md
  - src/Kumunita.Web/wwwroot/css/site.css
lane: improve-society
updated: 2026-12-08
updated: 2026-12-08
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I21** — the print stylesheet (hide nav/notice strip/
> buttons/composers, show link targets, sane page breaks, black on white).
> **I20 is landed** (`2d639962`): the pure `CommunityVisibility` predicate
> exists at `src/Kumunita.Core/Kiosk/CommunityVisibility.cs`; the society/
> ux gates run green. I21 is the second unit of the **print group**
> (E5, D5) and is CSS-only — do not widen scope.
> **Who is it for:** the next coding agent (fresh context). **When to read
> the rest:** when starting I21 (S00/S01/I01–I08/I11/I20 landed).

# Fresh-context prompt: IMPROVE-SOCIETY I21

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](../plan-improve-society.md) is merged; **S00/
S01/I01–I08/I11/I20 are landed** (the society/ux gates exist and run green;
the kiosk pause ships; the community-visible predicate is extracted). The
next unit is **I21**:

> **I21** — Print stylesheet: hide nav/notice strip/buttons/composers,
> show link targets, sane page breaks, black on white. **Read first:**
> `wwwroot/css/site.css` (find the existing `@media` blocks first).
> **Depends:** — (I20 landed, but I21 does not need the predicate).
> **Done when:** `print_stylesheet` true; in `expect`; manual print
> preview of 3 pages.

Current state you are building on:

- `src/Kumunita.Web/wwwroot/css/site.css` — grep it for `@media` first;
  an existing reduced-motion or similar block may already pin an idiom.
  Add one `@media print` block (or blocks): hide the chrome (nav, notice
  strip, kiosk chrome, action buttons/composers/forms), reveal what a
  printed page needs (the href behind links — the house idiom for this is
  `content: " (" attr(href) ")"` on `a[href]` — check what the codebase
  already does before inventing), sane page breaks (`break-inside: avoid`
  on cards/rows), black on white, no shadows/backgrounds.
- `tools/society/society-measure.py` already carries the `print_stylesheet`
  truth-function in its `expect` handling — it measures false today. When
  the stylesheet lands, flip `print_stylesheet` to true in
  `tools/society/society-baseline.json` **in the same commit** (the I11
  precedent: `cab5a2e8` flipped `kiosk_no_pause` the same way). Read the
  script's `print_stylesheet` predicate first — it defines exactly what
  "true" means; make the CSS satisfy it, not the other way round.
- The society gate must stay green after the flip:
  `python3 tools/society/society-measure.py --check` → exit 0.

## Rules

- **One seam, ≤ ~5 files**: `site.css` + `society-baseline.json` (the
  expect flip) + at most one test file if you add a structural pin (check
  whether the loop's web step already pins CSS — if yes, mirror its idiom;
  if no, do NOT add a new test file just for this). No view/controller
  change, no translation keys, no TS.
- Do not touch the kiosk playback state machine (`client/lib/kiosk.ts`),
  the layout, or anything I11 just landed.
- The print stylesheet is a screen-adjacent concern, not a new page: the
  I22 notice routes and the I24 weekly sheet reuse it later — do not build
  their routes here.

## Gates before you commit

1. `python3 tools/society/society-measure.py --check` → exit 0 (after the
   expect flip: `print_stylesheet` true; `html_lang_static` 0,
   `ugc_render_no_lang` 9, `kiosk_no_pause` 0 unchanged).
   `python3 tools/ux/ux-measure.py --check` → exit 0.
2. Manual print preview of 3 pages (event detail, announcement detail,
   one list) — record what you saw in the commit body.
3. `pwsh tools/check.ps1 -Fast` — pre-existing reds are NOT yours (at I20
   `2d639962` the loop fails web (5: SecurityTxtResponseTests, SecGate
   DataClassCoverage ×2, the I01/I03 structural pins), docs (ADR index
   drift 0305/0306), code (35 violations); verify by `git stash -u` +
   re-run that the red set is identical with and without the change).
4. `git diff --name-status HEAD` shows only the files named above. Nothing
   else.

## Commit

One commit, house style (em dash, lane reference):

    feat(web): print stylesheet — chrome hidden, link targets revealed, page breaks, black on white (IMPROVE-SOCIETY I21)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note the `print_stylesheet` expect flip in
the body.