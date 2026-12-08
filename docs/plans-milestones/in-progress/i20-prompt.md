---
id: i20-prompt
title: "Prompt: IMPROVE-SOCIETY I20 — extract the CommunityVisibility predicate"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i21-prompt.md
  - tools/society/society-measure.py
lane: improve-society
updated: 2026-12-08
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I20** — extract the kiosk's inline community-visible
> test into a pure `CommunityVisibility` predicate so the print units
> (I22 weekly notice, I24 weekly sheet) share one definition of
> "community-visible". **I11 is landed** (`cab5a2e8`): the kiosk viewer
> pause ships (`kiosk_no_pause` 0). I20 is the first unit of the **print
> group** (E5, D5); it is a pure refactor — the kiosk tests must stay
> green, unchanged. Do not widen scope.
> **Who is it for:** the next coding agent (fresh context). **When to read
> the rest:** when starting I20 (S00/S01/I01–I08/I11 landed; the gates run
> green).

# Fresh-context prompt: IMPROVE-SOCIETY I20

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](../plan-improve-society.md) is merged; **S00/
S01/I01–I08/I11 are landed** (the society/ux gates exist and run green;
`<html lang>`/`<html dir>` render; the skip link, the RTL wiring, the
UGC lang batches and the kiosk pause all ship). The next unit is **I20**:

> **I20** — Extract the inline community-visible test into a pure
> `CommunityVisibility` predicate (audience has the community flag, group
> not private, not community-targeted announcement, not draft); kiosk
> tests unchanged. **Read first:** `Services/KioskItemCatalog.cs:172-230`.
> **Depends:** —. **Done when:** predicate unit tests; kiosk tests green.

Current state you are building on:

- `src/Kumunita.Core/Kiosk/KioskItemCatalog.cs` (~lines 172-230) holds
  the **inline** community-visible test used to decide which playlist
  entries a resident may see: the audience carries the community flag, the
  item's group is not private, a community-targeted announcement passes,
  a draft never passes. That test is the definition the print units need
  (I22's notice pages 404 unless the item is community-visible; I24's
  weekly sheet filters by it). **Extract it verbatim into a pure
  predicate** — no behaviour change, no new access decisions. If the inline
  test differs in any detail from the card's four clauses, the code wins;
  note the difference in the commit message.
- The predicate must be **pure** (no service/identity/HTTP dependencies —
  it takes the item's own fields), so both the kiosk catalog and the
  future print lanes call the same code. Where it lives is your choice
  within Core (`Kiosk/` next to its current home, or a small
  `CommunityVisibility.cs`); keep it discoverable from
  `docs/dev/code-map.md` if the map pins it (check; the map is generated —
  if the loop regenerates it, run `pwsh tools/check.ps1 -Fast` once after
  your change and confirm the map step stays green).
- The kiosk tests (`tests/Kumunita.Core.Tests/…Kiosk…`,
  `tests/Kumunita.Web.Tests/Kiosk/KioskControllerTests.cs`) pin the
  catalogue's behaviour today. **They must stay green, unchanged** — a
  kiosk test edit means you changed behaviour, not extracted. Add the new
  predicate's unit tests next to the existing kiosk Core tests (mirror
  their harness idiom; check what they pin first).
- The society gate (`tools/society/society-measure.py`) does not track
  this unit's count directly — it is a refactor, not a ratchet step. Do
  not touch the baseline.

## Rules

- **One seam, ≤ ~5 files**: the catalog (or its new predicate file), the
  call sites that used the inline test, one new test file (or an extension
  of an existing kiosk test file — your choice, note it in the commit
  message). No Web-surface change (the notice/sheet pages are I22/I24),
  no translation keys, no controller change.
- **Pure refactor**: the extracted predicate must be behaviour-identical
  to the inline test — same clauses, same order of checks if order
  matters. The kiosk tests are the proof; they stay green untouched.
- Do not touch the kiosk playback state machine (`client/lib/kiosk.ts`),
  the slide metas, or the `data-display-mode` handling (I11 just landed
  there — leave it alone).

## Gates before you commit

1. `python3 tools/society/society-measure.py --check` → exit 0 (counts
   unchanged: `kiosk_no_pause` 0, `ugc_render_no_lang` 9 — the 9 are
   partial-rendering/justified-survivor views, not yours to fix).
   `python3 tools/ux/ux-measure.py --check` → exit 0.
2. The kiosk Core + Web tests green (run them; they are the contract).
3. `pwsh tools/check.ps1 -Fast` — pre-existing reds are NOT yours (at
   I11 `cab5a2e8` the loop fails web (5: SecurityTxtResponseTests, SecGate
   DataClassCoverage ×2, the I01/I03 structural pins), docs (ADR index
   drift 0305/0306), code (35 violations); verify by `git stash -u` +
   re-run that the red set is identical with and without the change).
4. `git diff --name-status HEAD` shows only the files named above. Nothing
   else.

## Commit

One commit, house style (em dash, lane reference):

    refactor(core): extract CommunityVisibility predicate from the kiosk catalog (IMPROVE-SOCIETY I20)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note the pure-refactor proof (kiosk tests
green, unchanged) in the body.
