---
id: k04-cold-start-prompt
title: "K04 — cold-start prompt for the IMPROVE-SOCIETY round-7 agent"
tier: archive
kind: plan
status: done
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-k.md
  - docs/archive/lanes/improve-society/k03-cold-start-prompt.md
  - docs/archive/lanes/improve-society/improve-society-handoff-notes.md
updated: 2027-01-01
---

> **Abstract:** the cold-start prompt for the IMPROVE-SOCIETY round-7 (K)
> agent — unit K04 only: the inventory Return button shows only for the
> **open** loan (KD3). The verification's low item: the button shows to
> anyone who ever borrowed the item. K01 landed at `173e051a`; K02 at
> `984fb585`; K03 at `8137064d`. K04 is independent of K03 — it may be
> picked up before K03 in principle, but the round order keeps K99 last.
> **Who is it for:** the next clean-slate agent picking up round 7.

# K04 — the cold-start prompt

Give this to the next clean-slate, fresh-context agent. Round 7 (the `K`
round) is a **fix round**, measured from `development` at `e1a4ff5d`
(2027-01-01). K01 (the configured security.txt expiry, KD1/KD2) landed at
`173e051a`; K02 (the four operator warning keys) landed at `984fb585`;
K03 (the operator docs for the expiry) landed at `8137064d`. Your mission
in this session is **unit K04 only** — the Return button for the open loan
(KD3). Do not start K99; it is the cold read and depends on every unit.
K03 is already landed — if its docs look wrong to you, that is a K99 note,
not a K04 edit.

**Read first, in this order, before touching anything:**

1. `AGENTS.md` (repo root) — commands, conventions, doc-sync rules, and
   the doc ↔ code parity pairs.
2. `docs/archive/lanes/improve-society/plan-improve-society-k.md` — **the contract for
   this round**: the Decisions table (KD1–KD3), the Rules for every K unit,
   the units table, and the Definition of Done. Do not expand scope beyond
   K04's row. KD3 is **decided** (follows the lane's own rule, H01a) —
   there is no open question in K04; if one appears, stop and ask Per.
3. The H01a precedent — `git show 52b5ca14 --stat` and its commit message
   (in the H round's handoff section,
   `docs/archive/lanes/improve-society/improve-society-handoff-notes.md`):
   the check-in *service* seam already resolves the editor correctly; K04
   fixes only the **display** affordance, mirroring the service's predicate.
4. The code K04 changes — `src/Kumunita.Web/Controllers/InventoryController.cs`:
   the `IsOpenLoanHolder` helper (~line 96) and its call site in the Detail
   action (~line 297, the `CanCheckIn` flag). The shapes it must match:
   `InventoryCheckout.CheckedInAt` is `DateTimeOffset?` — **open when null**
   (`src/Kumunita.Core/Inventory/InventoryCheckout.cs`; the F1 unique partial
   index `inv_uidx_item_open` on `(ItemId) where CheckedInAt IS NULL` is the
   invariant that at most one open checkout exists per item);
   `InventoryCheckoutRow` is the view-model wrapper
   (`src/Kumunita.Web/Models/InventoryViewModels.cs`) carrying the
   `Checkout` record + the borrower display name.
5. The test file K04 extends —
   `tests/Kumunita.Web.Tests/Inventory/InventoryDetailCheckInActingTests.cs`
   (the H01b pair: acting shows Return, not acting does not). It already
   knows how to stand up the controller + NSubstitute the seams; K04 adds
   its legs there (context folder — **no new test file at a test project's
   root**; the `test-files-at-root` devx ratchet is shrink-only, limit 142).

**What K04 is (the plan's K04 row — KD3):**

- `src/Kumunita.Web/Controllers/InventoryController.cs`: `IsOpenLoanHolder`
  currently answers "the editor equals `item.CurrentHolderId`, **or any
  history row's `BorrowerId` equals the editor**" — the second disjunct is
  the bug: a *past* borrower (whose checkout is closed, `CheckedInAt` set)
  still sees Return while someone else holds the item. KD3: filter `history`
  to the **open** checkout (`CheckedInAt is null`) before comparing
  `BorrowerId` — matching what `InventoryService.CheckInAsync`'s holder
  branch would actually allow. Keep the helper's existing shape
  (`IReadOnlyList<InventoryCheckoutRow>` in, `bool` out), keep the H01b
  comment block honest (update it — the comment rule: what/when/throws +
  ADR number), and keep the editor resolution (`ResolveEditorForRenderAsync`)
  untouched. The display must mirror the seam, never precede it: a resident
  who sees Return must be able to actually check in; a past borrower who
  sees Return gets refused server-side — that is the bug being removed.
- The render test (the plan's Done-when): a **past borrower sees no Return
  while someone else holds the item**; the **current holder** (or the helper
  acting as them) **does**. The H01b pair in
  `InventoryDetailCheckInActingTests` must stay green — it already pins the
  acting legs; K04's new leg is the closed-loan refusal.

**What K04 must not do:** no service-layer change (`CheckInAsync` is
correct — H01a landed it); no change to the list page, the checkout form,
or `CanCheckOut`; no new standing probe; no ADR (KD3 follows the lane's
existing rule, H01a — it is recorded in the plan's Decisions table); do not
touch `docs/dev/code-map.md` by hand — it is generated (regenerate it only
if a context count actually moves, and only via the repo's generator).

**Rules that bind every K unit** (unchanged from round 5):

- one commit; ≤ ~5 files plus tests (K04 is controller + test file).
- a seam-crossing test, **written first and seen failing**: add the
  closed-loan leg to `InventoryDetailCheckInActingTests`, run it, watch it
  fail for the right reason (the past borrower currently sees Return), then
  fix the helper. Record the failing run in the commit message.
- a `// TODO ❓` is asked, not decided. K04 has no open question; if one
  appears, stop and ask Per.
- "pre-existing" proved against `tools/known-reds.json`.
- **both Python gates' exit codes in every commit message**:
  `python3 tools/society/society-measure.py --check` and
  `python3 tools/ux/ux-measure.py --check`. An unreported red counts as a
  defect. Keep the baselines honest, never silently re-base.
- a test that pins an external standard quotes it — K04 pins an internal
  invariant (the F1 open-checkout predicate), not an external standard; no
  RFC quote needed, but the test comment should name the invariant
  (`CheckedInAt is null` = open; the unique partial index keeps at most one).

**Gotchas K01–K03 hit (they may bite K04 too):**

- **The web step carries 2 known reds** (`SecGate.DataClassCoverageTests`
  ×2, first red `20d04311`, owner improve-sec IS24) — proved against
  `tools/known-reds.json`; they are not your regressions. The docs step
  carries the known-shape reds (front-matter 17, ADR ≤ 250 lines 1 over,
  broken relative links 23, archive-frozen 50) — do not let them grow.
- **The core step carries 7 known reds** (the EmbeddedResourceParity
  de/fr/da parameterisation + the fr missing-key shape, first red
  `196a3419`, owner improve-code C02) — same discipline.
- **NSubstitute ambiguous matchers** — the existing test file has the idiom;
  copy it, don't invent a new one.
- **The render test must exercise the real controller** (the H01b shape),
  not a re-implementation of the helper — a test that calls
  `IsOpenLoanHolder` directly would be testing the mirror, not the seam.
- **Check the view** — `Views/Inventory/Detail.cshtml` renders the Return
  form from `CanCheckIn`; K04 changes the flag's truth, not the view. If
  you find yourself editing the view, stop and ask Per.

**Commit style:** conventional commits, em dash between feature and detail,
e.g. `fix(web): inventory Return shows only for the open loan (KD3)`. Use
`git commit -F <file>` for multi-line bodies, not inline `-m`.

**Definition of Done for K04** (from the plan): the render test — a past
borrower sees no Return while someone else holds the item; the current
holder (or the helper acting as them) does. Run the gates before committing
and record their exit codes in the message.

Don't pause mid-unit to check in; stop only on a real blocker (an error, a
missing file, an open decision that needs Per, or anything destructive).
The full loop is `pwsh tools/check.ps1` (`-Fast` skips the slow core step).
When the unit is done, say so plainly and hand back — K99 (the cold read)
depends on every unit.