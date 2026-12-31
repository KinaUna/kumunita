---
id: h00b-cold-start-prompt
title: "H00b — cold-start prompt for the IMPROVE-SOCIETY round-6 verification / next-round agent"
tier: archive
kind: plan
status: done
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-h.md
  - docs/archive/lanes/improve-society/improve-society-handoff-notes.md
updated: 2026-12-31
---

# H00b — the cold-start prompt

Give this to the next clean-slate, fresh-context agent. Round 5 (the `H`
round) is **shipped** on `development` at `6d29206d` — the six commits
`52b5ca14` (H01a), `e37a64a3` (H01b), `a81c6a68` (H02), `f63037f5` (H04),
`3dc79380` (H03), `6d29206d` (the H99 handoff section). If `development`
has moved, verify with `git log --oneline -1` and re-read against the new
head before starting.

---

You are picking up after IMPROVE-SOCIETY round 5 in
`/home/agent/projects/kumunita`, on branch `development` at `6d29206d`
(verify with `git log --oneline -1`; if it has moved, stop and re-read the
evidence against the new head).

**Read first, in this order, before touching any code:**

1. `AGENTS.md` (repo root) — commands, conventions, doc-sync rules.
2. `docs/archive/lanes/improve-society/plan-improve-society-h.md` — the round that just
   closed; its Definition of Done is the checklist round 5 was measured
   against, and its "Rules for every H unit" are the rules the next round
   inherits.
3. The handoff's **H round** section (the tail of
   `docs/archive/lanes/improve-society/improve-society-handoff-notes.md`) —
   what shipped, the H99 cold-read verdict, and the one honestly-held item
   (the round-3 edit/erasure journeys were not re-driven live in round 5;
   their committed tests + the G16/G19 cold reads are the evidence).
4. `docs/adr/0308-managed-accounts-and-helpers.md` and ADR 0307 D3 — the
   standing decisions the acting-as seam and the check loop encode.

**Your mission is to decide what round 6 is, from evidence — not to assume
it.** Round 5 closed N1 (the check-in seam) and N2 (the silent UX gate).
The candidates a fresh verification should re-examine:

- **The independently-held round-3 findings** the H99 cold read did not
  re-drive: the edit-as-managed-person lanes (posts, group posts, events)
  and the erasure tombstone. Run them on a live instance (the boot recipe:
  `/memories/repo/live-server-coldread-boot-recipe.md` and
  `live-server-curl-signin.md`; the docker Postgres is at 127.0.0.1:5433,
  Mailpit at 127.0.0.1:1025) and record the verdict in the handoff.
- **The carried known-red ledger** (`tools/known-reds.json`): every entry
  still there is a lane-owned or other-lane defect waiting for its unit —
  the two `SecGate.DataClassCoverageTests` reds (improve-sec IS24), the
  localization/parity reds, etc. Prove each against its first-red commit
  before calling it pre-existing (the round-3 rule).
- **Scales B–D** (the plan's `// TODO ❓` rows — ADR 0308's vote /
  scale-B work): unexamined by design; a round may open one, but only with
  Per's decision recorded first (a `// TODO ❓` is asked, not decided).

**Whatever round 6 is, write its plan first** — `docs/plans-milestones/`
following the `plan-improve-society-h.md` shape (front-matter, abstract,
decisions table, rules, units table, Definition of Done), then a
`<round>00-cold-start-prompt.md` beside it in this file's shape. Do not
start implementing units before the plan exists; the plan is the contract.

**Rules that bind every unit** (inherited unchanged from rounds 3–5): one
commit; ≤ ~5 files plus tests; a test that crosses the seam it fixes,
written first and seen failing; a `// TODO ❓` is asked, not decided;
"pre-existing" must be proved against the ledger. **Report every gate**:
each commit lists the exit code of `society-measure.py --check` **and**
`ux-measure.py --check` (both live under `tools/`, not `tools/devx/`;
`python3 tools/.../…-measure.py --check`). An unreported red counts as a
defect. Note: since round 5, `tools/check.ps1` has `ux` and `society`
steps and CI enforces the UX gate — a raised tracked count now fails
loudly; keep the baselines honest, never silently re-base.

**Commit style:** conventional commits, em dash between feature and detail,
e.g. `fix(core): check-in as the managed person closes the helper's open
checkout (HD1)`. Use `git commit -F <file>` for multi-line bodies, not
inline `-m`.

Don't pause mid-unit to check in; stop only on a real blocker (an error, a
missing file, an open decision that needs Per, or anything destructive).
When the round is done, its plan's Definition of Done is the checklist —
and if anything fails at the cold read, the close is held, honestly.