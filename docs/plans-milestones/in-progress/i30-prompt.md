---
id: i30-prompt
title: "Prompt: IMPROVE-SOCIETY I30 — ADR 0308 \"Managed accounts and helpers\""
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i47-prompt.md
lane: improve-society
updated: 2026-12-09
landed: 6c1d4fa7
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I30** — the doc-only ADR 0308 "Managed accounts and
> helpers", recording decisions D1–D4, D8, D9 and the helper preset.
> **Done when:** the ADR is merged. **Who is it for:** the next coding
> agent (fresh context). **When to read the rest:** when starting I30 —
> it is the gate for the whole helper core (I31–I43) and, with it, I47.

# Fresh-context prompt: IMPROVE-SOCIETY I30

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](../plan-improve-society.md) is merged;
**S00/S01/I01–I08/I11/I20–I25 are landed, the `_Byline` partial's batches
1–3 shipped (I44 `ff22a4b0`, I45 `43458e9b`, I46 `59bb88f8`)**. **I47 was
verified blocked at its `ActedById` dependency and stopped (finding commit
`cbabe2b3`)** — the helper core (I30–I40 → I41–I43) is what unblocks it.
The next unit is **I30**:

> **I30** — **ADR 0308** "Managed accounts and helpers" recording D1–D4,
> D8, D9, the helper preset, the "acting as" session marker and what a
> managed account can never do — doc only. **Read first:** ADR 0001
> §delegation, ADR 0028, ADR 0141. **Depends:** none. **Done when:** the
> ADR is merged.

Current state you are building on:

- **No helper machinery exists in code yet.** `ActedById` appears only as a
  forward reference in the `_Byline` header comment; `IActingAsContext` does
  not exist. The only delegation machinery today is the pre-existing,
  always-on, first-grant-only `IUserInfoService.GetActiveGrantAsync(delegateId)`
  (`AuthorizationService.cs:160-185, 545-585`) — evidence E4 in the plan.
  I30 is doc-only: it records the decisions; it changes no code.
- The decisions are already made and live in the plan's Decisions table
  (D1–D9): D1 managed account + helper; D2 resident requests + GlobalAdmin
  approves; D3 the fixed "helper" preset, narrowable, `Never` = account,
  grant, export, delete, vote; D4 the *"Ingrid Hansen · via Per"* display +
  RSVP marker; D8 upgrade-in-place; D9 the explicit "Acting as" switch.
  The ADR records them — it does not re-open them.

## Rules

- **Doc-only seam: one new ADR file** (`docs/adr/0308-managed-accounts-
  and-helpers.md`). No code, no views, no tests. Follow the house ADR form
  (read the front matter of ADR 0001 and ADR 0028 first; `docs/
  DOCS-CONVENTIONS.md` for the shared doc rules — front matter, abstract,
  linking).
- The ADR must pin: the managed-account shape (no password, cannot sign in,
  never mailed), the helper grant (preset scope, narrowable, `To` = +12
  months, renewable), what a managed account / helper can NEVER do, the
  "acting as" session marker (server-side, not a claim, audited switch),
  and the D4 display contract (*"· via {helper}"* on authored content, a
  marker on RSVPs — the contract I47 will render from).
- Numbering: `docs/adr/` is currently capped at 0307 — the new file is
  **0308**. Check `ls docs/adr/` before writing; if a higher number already
  exists, take the next free one and note it in the commit body.
- The ADR must state the additive `ActedById` requirement (plan D4 / I41)
  as the follow-on lane's precondition — that is the dependency I47 stopped
  at; do not implement it here.

## Gates before you commit

1. The doc gates in `pwsh tools/check.ps1 -Fast` — a new ADR file must not
   add any new red. Verify by `git stash -u` + re-run that the red set is
   identical with and without the change; do not assume the counts.
2. `python3 tools/society/society-measure.py --check` → exit 0;
   `python3 tools/ux/ux-measure.py --check` → exit 0 (doc-only change —
   the counts must not move; if they do, something else changed).
3. `git diff --name-status HEAD` shows only the one new ADR file (plus any
   ADR-index row the repo convention requires — check how ADR 0307 was
   indexed and mirror it). Nothing else.

## Commit

One commit, house style (em dash, lane reference):

    docs(adr): 0308 managed accounts and helpers — D1–D4, D8, D9, the helper preset (IMPROVE-SOCIETY I30)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note in the body which decisions the ADR
records and what stays out of scope (all of I31–I43 code).

After the commit: stamp this file's front matter with `landed: <hash>` so
the next fresh agent can see the unit shipped. The following unit is **I31**
(`Profile.IsManaged` + `RegisterManagedAccountAsync`) — write its prompt
brief the same way once I30 is in.