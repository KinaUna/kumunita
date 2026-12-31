---
id: j00-cold-start-prompt
title: "J00 — cold-start prompt for the IMPROVE-SOCIETY round-6 verification agent"
tier: archive
kind: plan
status: done
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-j.md
  - docs/archive/lanes/improve-society/improve-society-handoff-notes.md
updated: 2026-12-31
---

# J00 — the cold-start prompt

> **Abstract:** the cold-start prompt for the IMPROVE-SOCIETY round-6
> verification agent. Round 5 (the `H` round) is shipped on `development` at
> `6d29206d`; round 6 is a **verification round** — its deliverable is
> evidence, not code (JD1): re-drive the held round-3 edit/erasure journeys
> live (J1), re-prove the known-red ledger against its first-red commits (J2),
> ask the scales B–D question (J3), close at J99 with the verdict in the
> handoff. The contract is
> [`plan-improve-society-j.md`](plan-improve-society-j.md) — read it before
> touching anything.

Give this to the next clean-slate, fresh-context agent. Round 5 (the `H`
round) is **shipped** on `development` at `6d29206d`; the round-6 plan
(`docs/archive/lanes/improve-society/plan-improve-society-j.md`) was written from
`3c7ac44a` and is the contract for this round. If `development` has moved,
verify with `git log --oneline -1` and re-read the plan against the new head
before starting.

---

You are picking up IMPROVE-SOCIETY round 6 in `/home/agent/projects/kumunita`,
on branch `development`. Round 6 is a **verification round**, not a fix round:
round 5 shipped clean (the six commits `52b5ca14` H01a, `e37a64a3` H01b,
`a81c6a68` H02, `f63037f5` H04, `3dc79380` H03, `6d29206d` the H99 handoff),
and both Python gates were green at the measurement point. What round 6 does is
convert **held evidence into measured evidence**:

- **V1 — the held round-3 journeys.** The edit-as-managed-person lanes (posts,
  group posts, events) and the erasure tombstone were never re-driven live in
  round 5; they rest on committed tests + the G16/G19 cold reads. Re-drive them
  on a live instance (unit J1).
- **V2 — the known-red ledger.** `tools/known-reds.json` carries 8 test reds +
  18 gate shapes, each a lane-owned or other-lane defect. The round-3 rule says
  "pre-existing must be proved against the ledger" — prove each entry against
  its first-red commit and run it at head; remove what is now green (with the
  proof), annotate what is still red (unit J2).
- **V3 — scales B–D.** Unexamined by design; a `// TODO ❓` (JD4 in the plan)
  is asked at the close, not decided (unit J3).

**Read first, in this order, before touching anything:**

1. `AGENTS.md` (repo root) — commands, conventions, doc-sync rules.
2. `docs/archive/lanes/improve-society/plan-improve-society-j.md` — **the contract for this
   round**: the Decisions table (JD1–JD4), the Rules for every J unit, the
   units table (J1–J3 + J99), and the Definition of Done. Do not implement a
   unit before its row exists in the plan; do not expand scope beyond it.
3. The handoff's **H round** section (the tail of
   `docs/archive/lanes/improve-society/improve-society-handoff-notes.md`) —
   what shipped and what H99 held.
4. The G99/G16 sections of the same handoff — the scenario shape J1 must
   re-drive (the audit-row-count evidence style, the single-Allow-row
   contract).
5. `docs/adr/0308-managed-accounts-and-helpers.md` — the standing decisions
   the acting-as seam encodes (D1–D4, D8, D9, GD1/GD2, round-4 consequences).

**The J1 live drive** uses the established boot recipe (built DLL, not
`dotnet run`; `ASPNETCORE_URLS=http://127.0.0.1:3871 dotnet
bin/Debug/net10.0/Kumunita.Web.dll`; connection strings to the docker Postgres
at 127.0.0.1:5433 and Mailpit at 127.0.0.1:1025; `SampleData__Enabled=false`;
curl sign-in at `/account/login` taking the **last** anti-forgery token).
Docker Postgres + Mailpit must be up first (`docker compose up -d` if not).

**Rules that bind every unit** (inherited unchanged from rounds 3–5): one
commit; ≤ ~5 files plus tests; a test that crosses the seam it fixes, written
first and seen failing (for a verification unit the "test" is the recorded
drive evidence or the pickaxe proof — recorded, not assumed); a `// TODO ❓`
is asked, not decided; "pre-existing" must be proved against the ledger.
**Report every gate**: each commit message lists the exit code of
`society-measure.py --check` **and** `ux-measure.py --check` (they live under
`tools/society/` and `tools/ux/`). An unreported red counts as a defect.
Since round 5, `tools/check.ps1` has `ux` and `society` steps and CI enforces
the UX gate — a raised tracked count now fails loudly; keep the baselines
honest, never silently re-base.

**JD1 is the round's centre of gravity:** a verification round's deliverable is
evidence, not code. Any defect J1/J2 finds is recorded as a named round-7
candidate with its first-red — it is NOT fixed in this round. The one exception
a J-unit may take: a defect it proves is *its own unit's regression* is fixed
test-first, seen failing.

**Commit style:** conventional commits, em dash between feature and detail,
e.g. `docs(archive): J1 live re-drive of the held round-3 journeys — verdict`.
Use `git commit -F <file>` for multi-line bodies, not inline `-m`.

Don't pause mid-unit to check in; stop only on a real blocker (an error, a
missing file, an open decision that needs Per — that is JD4, asked at J99, or
anything destructive). When the round is done, its plan's Definition of Done
is the checklist — and if anything fails at the cold read, the close is held,
honestly.