---
id: plans-milestones-readme
title: "Lane register + in-progress plans"
tier: living
kind: guide
status: current
audiences: [developer, agent, platform-maintainer]
related:
  - docs/archive/README.md
  - docs/DOCS-CONVENTIONS.md
  - docs/archive/lanes/improve-sec/plan-improve-sec.md
  - docs/archive/lanes/improve-sec/improve-sec-handoff-notes.md
updated: 2026-12-31
---

> **Abstract:** where the *current* lane's register and in-progress unit plans
> live, and where the *shipped* history went. Read this to know which folder
> holds an in-flight milestone; see
> [the archive](../archive/README.md) for everything that shipped.
> **Who is it for:** anyone working a milestone or lane in this repo.
> **When to read the rest:** before you create or look for a lane's plan files.

# `docs/plans-milestones/` — the current lane register

This folder holds the **in-progress** work only. Shipped-lane history
(the former `done/`) moved to [`docs/archive/lanes/`](../archive/lanes/) by
`D02` of the IMPROVE-DOCS lane — the path map and the conventions that used
to live here are in
[`docs/archive/README.md`](../archive/README.md).

## Layout

- **A lane folder per in-flight lane** — the lane register
  (`plan-*.md`) + the unit plans for the *current* work. Each lane folder is
  named for the lane (the `m3b` / `group-posts` shapes are the common
  layouts — the M-lettered milestones use `mNN/`, the named lanes
  use `<lane-slug>/`).
- An **`in-progress/`** folder (re-created as needed) — unit plans for a
  milestone that is *actively* being built, one folder per in-flight unit,
  empty when the current milestone is between units or just closed.

## Current in-progress lane

**IMPROVE-SOCIETY round 6 (the `J` round) — proposed (2026-12-31)** — an
independent verification round, measured from `development` `3c7ac44a`:
[`plan-improve-society-j.md`](plan-improve-society-j.md) is the register and
[`j00-cold-start-prompt.md`](j00-cold-start-prompt.md) the cold-start prompt.
Its scope is the held evidence round 5 left: re-drive the round-3
edit/erasure journeys live (J1), re-prove the known-red ledger against its
first-red commits (J2), ask the scales B–D question (J3), close at J99 with
the verdict in the handoff. It is a verification round — its deliverable is
evidence, not code (JD1); any defect it finds opens round 7.

**IMPROVE-SOCIETY round 5 (the `H` round) — shipped and closed at H99 (2026-12-31)** — [`plan-improve-society-h.md`](plan-improve-society-h.md) is the register; the cold-start prompt is [`h00-cold-start-prompt.md`](h00-cold-start-prompt.md) and the next-round prompt is [`h00b-cold-start-prompt.md`](h00b-cold-start-prompt.md). H01a/H01b closed N1 (check-in as the managed person, HD1), H02 re-based `bare_status` 721→725 (HD3), H04 fixed the lane-owned `SecurityTxtResponseTests` red, H03 enforced the UX gate in CI + added `ux`/`society` steps to `tools/check.ps1` (HD2, Per 2026-12-31), and the H99 cold read passed on a running instance. The closing log is the H-round entry in [`archive/lanes/improve-society/improve-society-handoff-notes.md`](../archive/lanes/improve-society/improve-society-handoff-notes.md).

**IMPROVE-SOCIETY round-4 remediation — shipped and closed at G16 (2026-12-26)** — [`plan-improve-society-g-remediation.md`](../archive/lanes/improve-society/plan-improve-society-g-remediation.md) records the follow-up to the held G99 cold read: render/write authorization separation (G12), the Web write pre-gates resolving the editor instead of the raw actor (G13), the scheduled reminder tick firing and reaching the helper's mailbox (G14), the verification/code-ratchet debt closed with no silent rebaseline (G15), and the final documentation + re-cold-read pass (G16). G12–G15 closed at `019bd62f`; the re-cold-read passed on a running instance. The `g*-prompt` unit prompts moved to the archive at [`archive/lanes/improve-society/`](../archive/lanes/improve-society/) as the lane's record of the close; the closing log is the G16 entry in [`archive/lanes/improve-society/improve-society-handoff-notes.md`](../archive/lanes/improve-society/improve-society-handoff-notes.md).

The [`g19-close-remediation-prompt.md`](../archive/lanes/improve-society/g19-close-remediation-prompt.md) follow-up covered the remaining acting-seam test stabilization and close-documentation reconciliation. It does not reopen the G16 shipped scope or claim the outstanding follow-up work has landed.

**G19 (2026-12-30) — the final remediation close, started from `c2437775`.** The close-documentation reconciliation landed: ADR 0308's round-4 section no longer claims the two ratchet exceptions are current (G18 retired them), the remediation plan's decision table carries the accepted D1–D5 outcomes, and the original G plan's status/DoD agree with the delivered work. The named acting-seam flake was re-investigated — **0 failures in 5 isolated + 9 full-suite runs** — and is **held as an unreproduced historical flake** (owner: the improve-society acting-seam lane), not papered over. Closing log: the G19 entry in [`archive/lanes/improve-society/improve-society-handoff-notes.md`](../archive/lanes/improve-society/improve-society-handoff-notes.md).

**IMPROVE-SOCIETY fix round** — held at F99 (2026-12-21, 5 journeys pass / 1 caveat / 2 fail), **closed by G06** (2026-12-21): G01–G05 fixed the five F99 defects (D1–D5) and the re-cold-read passed all four held legs. The fix-round register, its 22 `f*-prompt.md` unit prompts, the finish prompt, and the closing log moved to the archive at [`archive/lanes/improve-society/`](../archive/lanes/improve-society/) (register [plan-improve-society-fix](../archive/lanes/improve-society/plan-improve-society-fix.md), closing log [improve-society-handoff-notes](../archive/lanes/improve-society/improve-society-handoff-notes.md), § The G06 re-cold-read).

**IMPROVE-SOCIETY** — closed on 2026-12-15 (scale A) — shipped and closed; the register, the `s`/`i`-prompt unit prompts, and the handoff note moved to the archive at [`archive/lanes/improve-society/`](../archive/lanes/improve-society/) (register [plan-improve-society](../archive/lanes/improve-society/plan-improve-society.md), closing log [improve-society-handoff-notes](../archive/lanes/improve-society/improve-society-handoff-notes.md)). Scales B–D stay open in the register.

**IMPROVE-DEVX** — closed on 2026-11-17 — shipped and closed; the register, the `dx*-prompt` unit prompts, and the handoff notes moved to the archive at [`archive/lanes/improve-devx/`](../archive/lanes/improve-devx/) (register [plan-improve-devx](../archive/lanes/improve-devx/plan-improve-devx.md), closing log [improve-devx-handoff-notes](../archive/lanes/improve-devx/improve-devx-handoff-notes.md)).

**IMPROVE-UX** — closed on 2026-11-13 — shipped and closed; the register, the `x`/`r`/`a`/`o`-prompt unit prompts, and the handoff notes moved to the archive at [`archive/lanes/improve-ux/`](../archive/lanes/improve-ux/) (register [plan-improve-ux](../archive/lanes/improve-ux/plan-improve-ux.md), closing log [improve-ux-handoff-notes](../archive/lanes/improve-ux/improve-ux-handoff-notes.md)).

**Latest lane: `CODE-HYGIENE`** — the code-hygiene lane (units `U00`–`U14`,
proposed 2026-11-06) **shipped and closed on 2026-11-09** — the close unit
`CH14` verified the six close criteria green and moved the register, the
`u*-prompt.md` unit prompts, and the handoff notes to the archive at
[`archive/lanes/code-hygiene/`](../archive/lanes/code-hygiene/) (register
[plan-code-hygiene](../archive/lanes/code-hygiene/plan-code-hygiene.md), closing
log
[code-hygiene-handoff-notes.md](../archive/lanes/code-hygiene/code-hygiene-handoff-notes.md)).
Its design doc stays a living
[`docs/design/code-hygiene-design.md`](../design/code-hygiene-design.md)
(per D10 — design docs stay living through lane close); the two M2 successor-scope
reds remain carried by `improve-sec` (IS21–IS23 / IS31–IS32).
When a new lane starts, its register + unit prompts land here first and move to
that archive folder at its close.

The lane before it, `IMPROVE-SEC` — the security & privacy integration lane
(units `IS00`…`IS45`, proposed 2026-11-06) — **shipped on 2026-11-09**; the
close unit `IS45` landed the six-member "shipped" flip and moved its register,
the `is*-prompt.md` unit prompts, and the handoff notes to the archive at
[`archive/lanes/improve-sec/`](../archive/lanes/improve-sec/) (register
[plan-improve-sec](../archive/lanes/improve-sec/plan-improve-sec.md), closing
log
[improve-sec-handoff-notes.md](../archive/lanes/improve-sec/improve-sec-handoff-notes.md)).

The lane before it, `IMPROVE-CODE-3`
(`C3-00`–`C3-08`), **shipped on 2026-11-06** — it finished the two lines its
predecessor held and landed the six-member "shipped" flip — and its register,
the `C2-00`–`C3-08` unit prompts, and the two handoff notes
(`improve-code-2-handoff-notes.md`, `improve-code-3-handoff-notes.md`) all now
live in the archive at
[`archive/lanes/improve-code/`](../archive/lanes/improve-code/) (register
[plan-improve-code-3](../archive/lanes/improve-code/plan-improve-code-3.md),
closing log
[improve-code-3-handoff-notes.md](../archive/lanes/improve-code/improve-code-3-handoff-notes.md)).

The full code-quality history — `IMPROVE-CODE` (round 1), `IMPROVE-CODE-2`
(round 2), and `IMPROVE-CODE-3` (round 3) — is archived together under
[`archive/lanes/improve-code/`](../archive/lanes/improve-code/).

## The three-tier contract (per lane)

Each lane keeps three tiers, described in the lane's register header:

1. **primary** — the design doc under `docs/design/` (the *current truth*
   for the subsystem, updated in place);
2. **secondary** — the register (`plan-*.md`) in this folder (the
   *what/why/how the lane ships* record);
3. **scratch** — the handoff note (`*-handoff-notes.md`) next to the register
   (the running log, frozen at the lane's close).

## Shipped history

Everything that shipped — every M-milestone and named lane — is under
[`docs/archive/lanes/<lane>/`](../archive/lanes/). The
[redirect map](../archive/REDIRECTS.md) carries the old
`plans-milestones/done/<lane>/…` path → new path for any reference you
encounter in older docs, comments, or bookmarks.
