---
id: plan-improve-society-j
title: "Plan: IMPROVE-SOCIETY round 6 — independent verification of round 5; the held journeys, re-driven"
tier: archive
kind: plan
status: done
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/improve-society-handoff-notes.md
  - docs/archive/lanes/improve-society/plan-improve-society-h.md
  - docs/adr/0308-managed-accounts-and-helpers.md
  - docs/adr/0307-developer-feedback-loop.md
lane: improve-society
updated: 2026-12-31
---

> **Abstract:** the sixth round of IMPROVE-SOCIETY scale A — the fourth
> independent verification, and a different kind from r3: round 5 shipped, so
> there is nothing to fix on the evidence of this round yet. A verification of
> `development` @ `3c7ac44a` found R1–R5 + N1–N2 all closed (the six commits
> `52b5ca14`…`6d29206d`); what remains is **held evidence, not held defects**:
> (V1) the round-3 edit/erasure journeys were never re-driven live in round 5
> (the G16/G19 cold reads are the only integrated evidence); (V2) the
> known-red ledger carries 8 test reds + 18 gate shapes, each owned by a lane
> that may or may not still exist; (V3) scales B–D remain unexamined by
> design. Round 6 is a verification round: its verdict is evidence appended to
> the handoff, and any defect it finds opens round 7 — this round does not
> pre-commit fixes it has not seen. **Who is it for:** whoever picks up a `J`
> unit, and the cold reader at J99. **When to read the rest:** the Rules, then
> your unit's row and prompt.

# Plan: IMPROVE-SOCIETY round 6

Measured from `development` `3c7ac44a` (2026-12-31). The evidence for the
measurement is the H-round handoff section itself and this round's baseline
gate runs (both exit 0).

## What round 5 proved — and what it held

Round 5 closed the two round-4 seam items: N1 (a helper could borrow for a
managed person but never return it — `CheckInAsync`'s holder branch now
resolves the editor through `ResolveEditorAsync` and compares it inline,
HD1) and N2 (the UX gate was report-only in CI, so `bare_status` sat red from
`c2e6b35c` unnoticed — CI now enforces `ux-measure.py --check` and
`tools/check.ps1` has `ux` + `society` steps, HD2/HD3, ADR 0307 D3 amended).
The H04 lane-owned red (`SecurityTxtResponseTests`) is fixed and off the
ledger. The H99 cold read passed on a running instance for the round-5
journeys (check-in as the managed person; the not-acting refusal; the
security.txt fields; both gates 0).

What H99 **held honestly** — and so defines round 6's scope:

1. **The round-3 edit/erasure journeys were not re-driven live.** Editing a
   post / group post / event as the managed person, and the erasure tombstone,
   rest on their committed tests and the G16/G19 cold reads, not on anything
   this tree has driven end-to-end. A verification round should re-drive them
   on a live instance, not assume them.
2. **The known-red ledger is a claim, not a measurement.** Its 8 test reds
   name owner lanes (improve-sec IS24, improve-code C02, localization LS
   U03/U04, improve-society I15) and first-red commits; the round-3 rule
   requires proving each against its first-red commit before "pre-existing"
   is honoured. Some owner lanes have since shipped and closed — an entry may
   be stale (the test may now be green). The ledger must be re-proved, not
   trusted.
3. **Scales B–D remain unexamined by design** (ADR 0308's "Never: vote" pin
   bounds them). A round may open one, but only with Per's decision recorded
   first — a `// TODO ❓` is asked, not decided.

## Decisions

| # | Decision | Status |
|---|---|---|
| JD1 | A verification round's deliverable is **evidence, not code**: the J99 unit appends a verdict section to the handoff; any defect the verification finds is recorded as a named round-7 candidate with its first-red, not fixed in this round. The one exception: a J-unit may fix a defect it proves is *its own unit's regression* (test-first, seen failing) — never a pre-existing one | follows the r3 verification shape (the plan `plan-improve-society-g.md` decided its findings were verified, then deferred) |
| JD2 | The live re-drive (J1) uses the established boot recipe (built DLL on 127.0.0.1:3871 against the docker Postgres at 127.0.0.1:5433 + Mailpit at 127.0.0.1:1025; `SampleData__Enabled=false`; curl sign-in, last anti-forgery token) — the same environment G16/H99 used, so the journeys are comparable across rounds | follows `docs/dev/live-server-debugging.md` + the repo-memory boot recipe |
| JD3 | The ledger re-proof (J2) honours the round-3 rule literally: every entry's `firstRed` is pickaxed (`git log --all --reverse -S '<test id>' -- tests/`) and the test is run at head; an entry whose test is now green is removed with its proof, an entry still red keeps its row with a dated confirmation note. **Nothing is removed without the proof recorded in the commit** | follows the round-3 rule ("pre-existing must be proved against the ledger") |
| JD4 | `// TODO ❓` Scales B–D (governance voting; the ADR 0308 "Never: vote" set): should round 6 open a scale-B verification, or hold until scale A's verification debt (V1/V2) is cleared? | **answered 2026-12-31 (Per): HOLD — clear scale A's V1/V2 debt first, then open scale B in a later round.** J1 (the live re-drive) and J2 (the ledger re-proof) cleared V1/V2 this round; scale B opens once that debt is provably gone. |

## Rules for every J unit

The H round's rules apply unchanged
([H rules](plan-improve-society-h.md#rules-for-every-h-unit-one-place--prompts-link-here)):

- one commit
- ≤ ~5 files plus tests
- a test that crosses the seam it fixes, written first and seen failing
  (for the verification units, the "test" is the live-drive evidence or the
  pickaxe proof — recorded, not assumed)
- a `// TODO ❓` is asked, not decided
- "pre-existing" must be proved against the ledger

And the addition round 5 introduced, kept: **report every gate.** Each unit's
commit message and any handoff section lists the exit code of
`society-measure.py --check` **and** `ux-measure.py --check` (both under
`tools/`, not `tools/devx/`; `python3 tools/society/society-measure.py --check`
/ `python3 tools/ux/ux-measure.py --check`). A red that is not reported
counts as a defect, whoever caused it. Since round 5 a raised tracked count
fails loudly in CI and in `check.ps1` — keep the baselines honest, never
silently re-base.

## The units

| # | Unit | Read first | Depends | Done when |
|---|---|---|---|---|
| J1 | **Re-drive the held round-3 journeys on a live instance**: a helper, acting as a managed person, edits a post / group post / event and each edit writes exactly one `delegation.edit` Allow row; the erasure tombstone leaves no id; a render writes no Allow row; the not-acting control is unchanged. Boot per JD2, drive with curl, record the verdict in the handoff | the handoff's H section; `/memories/repo/live-server-coldread-boot-recipe.md`; the G99 scenario list (the G16 section of the handoff) | — | every journey recorded with its evidence (HTTP codes, audit-row counts, ids); any failure is a named round-7 candidate, not fixed here |
| J2 | **Re-prove the known-red ledger**: for each of the 8 test-red entries, pickaxe its `firstRed` and run the test at head; remove what is now green (with the proof in the commit), annotate what is still red with a dated confirmation; leave the 18 gate shapes annotated, not silently cleaned. **Probed at the measurement point (2026-12-31, head `3c7ac44a`):** the two `SecGate.DataClassCoverageTests` entries are still red — the ledger is honest so far; the remaining six are unprobed | `tools/known-reds.json`; the round-3 rule; `git log --all --reverse -S '<id>' -- tests/` | — | the ledger states, per entry: first-red re-proved, test green-at-head (removed) or still-red (annotated); `check.ps1` shows no NEW REDS |
| J3 | **Ask scale B–D** (JD4): a `// TODO ❓` is posed to Per in the J99 close section; the answer lands as a decision row in this plan before any unit opens | ADR 0308 D3 ("Never: vote"); the round-5 plan's HD2 precedent (asked at H03, answered, recorded) | — | the question is asked and its answer recorded here, or the round closes holding it |
| J99 | **Cold read + the verdict**: the close section of the handoff — the J1 drive results, the J2 ledger state, the J3 held decision, both Python gates' exit codes, and the round-7 candidate list (or its honest empty). Held close if anything fails | the H section (the shape to mirror); `docs/DOCS-CONVENTIONS.md` | J1, J2, J3 | the handoff section is appended; the plan's Definition of Done is the checklist |

Order: J1 and J2 are independent (J1 is a live drive, J2 is a repo proof);
J3 is a question, asked at the close; then J99.

## Definition of Done

1. The held round-3 journeys (edit-as-managed-person ×3 surfaces, erasure
   tombstone) have a live-instance verdict recorded in the handoff — pass,
   or a named round-7 candidate with its first-red. No journey is assumed.
2. Every known-red ledger entry is re-proved: green-at-head entries removed
   with their proof, still-red entries annotated with a dated confirmation;
   no entry is removed or kept on faith.
3. The scale B–D question is asked and its answer recorded (or the round
   closes holding it, honestly).
4. Both Python gates exit 0 at the close, and the J99 verdict section is
   appended — or the close is held, honestly.