---
id: start-improve-society-g-prompt-g99
title: "Prompt: IMPROVE-SOCIETY round 3 — next unit (G99)"
tier: archive
kind: plan
status: done
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-g.md
  - docs/adr/0308-managed-accounts-and-helpers.md
lane: improve-society
updated: 2026-12-25
---

> **Abstract:** copy-ready prompt for the next clean-slate agent. Start after
> G11 (`70b5c9f1`); implement **G99 only** — the cold read of the whole round
> on a running instance. Stop after G99.

# Start prompt — IMPROVE-SOCIETY round 3, next unit (G99)

Start from `development` at `70b5c9f1` (the G11 commit — the known-red ledger
in `tools/known-reds.json`, `tools/check.ps1` annotating reds as known/new) and
record that commit in the commit body. The round is measured from `19b31b0f`.
G07a–G11 are done: the seam (`6fc1b809`), posts/replies (`a4cc5bea`), group
posts (`344224bb`), events + announcements (`7494ec65`), projects family
(`73fc9c97`), Web batch 1 (`773c7e82`), Web batch 2 (`31a7d873`), event
reminders to helpers (`d44a32e6`), the via-label's no-fallback contract
(`2585b170`), erasure pseudonymizing `ActedById` (`8fa19be4`), the fallback
deletion (`294daa14`), the known-red ledger (`70b5c9f1`). The pattern is
established — do not re-derive it.

Read the plan's **the G99 row and Rules**, then only these files:

- `docs/archive/lanes/improve-society/plan-improve-society-g.md` — the G99 row + rules +
  the Definition of Done.
- The handoff note's F99/G06 sections
  (`docs/archive/lanes/improve-society/improve-society-handoff-notes.md`) —
  the cold-read checklist of the fix round.
- `docs/dev/live-server-debugging.md` and
  `docs/dev/agent-environment-quirks.md` — how to run the instance and the
  sandbox quirks.

## The unit (G99 — the cold read)

Walk the round-3 journeys on a **running instance** (fresh context, no
in-session knowledge):

1. A helper acting as the managed person **edits and deletes** Ingrid's post
   and event, each action writing an audit row with both ids.
2. Narrow the grant to `post` only → the event edit is **refused** (refusal
   audit row).
3. An event Ingrid RSVPed Going (via helper) → the reminder reaches the
   **helper's mailbox** (Mailpit), none to the `.invalid` address.
4. Erase the helper → her posts keep their text, `ActedById` is tombstoned,
   and **no id or "via" label** appears in the HTML.
5. A short re-walk of the fix round's eight journeys (the handoff's F99 list)
   to confirm nothing regressed at the joins.

## Rules

- One commit, ≤ ~5 files plus tests; gates unchanged
  (`pwsh tools/check.ps1 -Fast`) — the web/docs/code/devx failures are
  pre-existing and now in `tools/known-reds.json`; any red the gate prints as
  **"new"** is a finding — record it, prove whether it is pre-existing
  (worktree trick at `19b31b0f`), and report. Do not rebaseline silently.
- A `// TODO ❓` is asked, not decided.
- **Lane-code ratchet:** new code comments cite the ADR number (ADR 0308),
  never a raw unit code.
- **Do not "fix" or skip a known red** — they are the recorded drift; G99
  records, it does not repair (a repair is a later unit's scope).

## Stop and report

Append the cold-read outcome to the handoff note (what passed, what is held,
with evidence — screenshot/log ids, Mailpit captures). **Held close is
honest**: if anything fails, say what and stop. Do not start any unit after
G99.