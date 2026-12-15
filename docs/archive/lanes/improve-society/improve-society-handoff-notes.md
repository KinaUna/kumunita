---
id: improve-society-handoff-notes
title: "IMPROVE-SOCIETY — handoff notes (scale A close)"
tier: archive
kind: handoff
status: done
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society.md
  - docs/STATUS.md
  - docs/archive/README.md
lane: improve-society
updated: 2026-12-15
---

> **Abstract:** the IMPROVE-SOCIETY lane's scale A (inclusion) is **shipped**
> (I01–I58 + the I59 close). The one seam it created: the ADR 0001 caretaker
> delegation finally wired — a **managed account** acted for through an explicit,
> audited "Acting as" switch (ADR 0308). The one thing a future reader must not
> re-litigate: **E11 is dismissed with rationale** (`docs/SECURITY-AUDIT.md` §3
> F4 — the delegated `ActorContext` carrying the actor's own group/community sets
> is the designed contract, not a defect). Scales **B–D stay open** — the plan's
> `// TODO ❓` rows, unexamined by design.

# IMPROVE-SOCIETY — the scale-A close (I59, 2026-12-15)

## What shipped (the Definition of Done, green)

1. **`tools/society/society-measure.py --check` exit 0.** Before → after at the
   close: `html_lang_static` 1 → 0, `ugc_render_no_lang` 21 → 9 (the I07
   justified-survivor floor — `Notes/Index.cshtml` carries no stored language by
   design; the other 8 survivors are the surfaces the I05–I07 batches left),
   `email_bound_account_paths` 3 (the DoD bar — the managed seam is excluded by
   name, `managed_account_path` true), `kiosk_no_pause` 1 → 0,
   `guide_long_sentences_en` 89 → 0. The baseline JSON was refreshed at the
   close with the ledger note in `generated_from` (the ratchet invariant holds:
   every refreshed count is ≤ its S00 value).
2. **`expect` gained `delegation_surface`** (the fifth entry; `skip_link`,
   `print_stylesheet`, `rtl_dir_support`, `managed_account_path` were already
   pinned). The `truth_delegation_surface` seam check pointed at the
   pre-split path `src/Kumunita.Core/IUserInfoService.cs`; the grant write
   seams live at `src/Kumunita.Core/UserInfo/IUserInfoService.cs` — the path
   was fixed in `society-measure.py` at the close, so the truth value now
   measures true and is pinned.
3. **ADR 0308 merged** (Accepted, indexed in `docs/adr/README.md`); the I36/I51
   SEC notes are recorded in `docs/SECURITY-AUDIT.md` §3 (the I51 cluster
   review of I31–I50: five lenses HOLD, five findings, none requiring an
   in-lane fix). **E11: dismissed with rationale** (F4 above).
4. `ux-measure.py --check` exit 0; the full `pwsh tools/check.ps1` loop's red
   set is the known baseline (no new reds — see below).
5. This note.

## The close-flip members (all stamped)

- `README.md` — the named-lane sentence (reuses "every named lane are done";
  the M-list is untouched).
- `WhatsNew.cs` — head `0.90.0` (2026-12-15).
- `docs/STATUS.md` — the **IMPROVE-SOCIETY is done (scale A)** note.
- `docs/ARCHITECTURE.md` — the durable-fact line on the UserInfoModule
  (the managed-account / grant-seam / acting-as shape).
- `docs/adr/README.md` — the 0308 index row (landed with I30; verified).
- `WhatsNewTests.cs` — the head-pin re-pinned (the positional block now runs
  head `0.90.0` → ninth `0.82.0`; the version-keyed rows below are unchanged).
- `MilestonesTests.cs` — **byte-identical** (a named lane reuses the shipped
  M-letters; the M-order pin must not change).
- `docs/archive/README.md` + `docs/archive/REDIRECTS.md` — the lane row + the
  old→new path row.

## Known reds carried (not lane regressions)

The `check.ps1` red set at the close is the pre-close baseline
(`/memories/repo/improve-society-known-reds.md`): the 5 web reds
(`SecurityTxtResponseTests`, the two `SecGate.DataClassCoverageTests`, the
I03/I01 html-tag gates), the docs-gate failures (front-matter 17, ADR over
250 lines 1, broken links 22, orphans 40, archive 50 — the improve-sec briefs
are the pre-existing archive red), the improve-check ADR-index drift
(0305/0306), and the code-gate's pre-existing boundary edges. The broken-link
gate count returned to its pre-close baseline (22) after the archive move's
internal links were re-pointed. The 4 Core.Tests key-registry reds are carried
(the known set).

## Held / open (honestly)

- **Scales B–D are not examined** — the plan's `// TODO ❓` rows stand; a later
  session of this lane opens them with the same workflow.
- **Native human review of de/fr/da** — the machine-written sets are parked for
  review (I15–I18 built the machinery); that is a community action, not code.
- The 52 physical direction CSS properties in `site.css` → the UI-refresh plan
  (I10's hand-off), not this lane.
- `Milestones.cs` byte-identical by convention (named lane).

## The unit ledger

S00 (the gate) · S01 (the CI step) · I01–I11 (language/structure/kiosk) ·
I15–I18 (translation review) · I20–I25 (print) · I30–I43 (managed accounts &
helpers, ADR 0308) · I44–I47 (the byline) · I48–I50 (upgrade + privacy) ·
I51 (the SEC cluster review) · I52 (governance guidance) · I55–I58 (the
plain-language rewrites + the de/fr/da re-sync) · I59 (this close).
