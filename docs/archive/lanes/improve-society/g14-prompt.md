---
id: g14-prompt
title: "Prompt: IMPROVE-SOCIETY round 4 — G14, prove the scheduled reminder reaches the helper"
tier: archive
kind: plan
status: done
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-g-remediation.md
  - docs/archive/lanes/improve-society/plan-improve-society-g.md
  - docs/adr/0308-managed-accounts-and-helpers.md
  - docs/philosophy/in-code.md
  - docs/dev/testing-and-ci.md
  - docs/dev/live-server-debugging.md
lane: improve-society
updated: 2026-12-25
---

> **Abstract:** copy-ready prompt for the next clean-slate agent. G12/G13
> landed: render and write resolution are separated, and in-scope helpers can
> edit through the UI with exactly one `delegation.edit` Allow row. But the
> **G08 reminder** has only service-level coverage — the real scheduled
> `EventReminderTick`, the running job, and Mailpit delivery are **unproven**,
> and the tick was observed dead-lettering. This prompt implements **G14
> only** — diagnose and prove the reminder actually reaches the helper in a
> running instance. Later units (G15 the ratchet/verification debt, G16 the
> close) are separate clean-slate prompts. **Who is it for:** the agent
> starting the G14 unit.
> **When to read the rest:** the whole file is short — read it, then the
> "Read first" list.

# IMPROVE-SOCIETY round 4 — G14: the scheduled reminder must reach the helper, proven at the running seam

You are working in the Kumunita repository (`.NET 10`; Marten + Wolverine;
server-rendered Razor). Start from `development`; **note the commit you start
from** in the commit body (G13 is `c2e6b35c`). The governing lens is
[`docs/philosophy/in-code.md`](../../../philosophy/in-code.md): a component's green
tests do not prove the workflow — the scheduled path, the running job, and the
delivered mail **are** the workflow.

The plan is
[`plan-improve-society-g-remediation.md`](plan-improve-society-g-remediation.md).
This prompt implements **G14 only** — the reminder's scheduled tick, the
`EventReminderHandler` adapter, the running job, and Mailpit evidence.
**G15/G16 are out of scope**; do not improvise them.

> **Decision caveat (D4).** D4 is an **open investigation**, not a confirmed
> defect: diagnose the scheduled handler and the environment **first**; change
> the G08 recipient logic **only if evidence shows a product defect**. If you
> hit a genuine contradiction with a shipped behaviour or an ADR, **stop and
> surface it** — do not silently choose a fix.

## The gap (why this unit exists)

The G08 lane added the reminder service (one reminder per active helper, the
"for {name}" inbox shape, no managed `.invalid` recipient) with **service-level**
tests. What is unproven:

- The **scheduled tick** (`EventReminderTick` / the Wolverine handler that
  fires it) was observed **dead-lettering**; nobody has captured the handler,
  schedule, and service-location evidence that explains why.
- The real **`EventReminderHandler` adapter** (Wolverine → service) has not
  been exercised end-to-end.
- **Mailpit delivery** on a running instance has not been observed: did the
  helper actually receive the mail, labelled for the managed person?

Service-level green is not enough: the plan's verification matrix requires the
**scheduled path firing** and the **helper receiving the reminder in the
running instance** — or, if the failure is environment-specific, an explicit
owner, evidence, and next action for it.

## Read first (only these, plus the plan's G14 + the philosophy file)

- The reminder lane's code: `EventReminderService` (the tick logic, recipient
  resolution, "for {name}" shape) and its **`EventReminderHandler`** adapter;
  the Wolverine schedule registration in the Events context's
  `DependencyInjection.cs`. Grep for `EventReminderTick`, `ReminderEnabled`,
  and the handler/schedule names to find them.
- The existing **service-level reminder tests** (grep `EventReminder` in
  `tests/`) — the invariants already pinned (one per active helper, no
  `.invalid` recipient) that the running-instance evidence must confirm, not
  replace.
- The mail stage: how the reminder mail is staged/delivered, and how the
  sandbox reaches **Mailpit** (`docs/dev/agent-environment-quirks.md`,
  `docs/dev/live-server-debugging.md`; the sandbox's mail/SMTP wiring).
- `tools/known-reds.json` and the current `pwsh tools/check.ps1 -Fast` output
  — any reminder-related red you inherit; prove what is carried before
  calling it pre-existing.
- The "Round-3 consequences" section of
  [`docs/adr/0308-managed-accounts-and-helpers.md`](../../../adr/0308-managed-accounts-and-helpers.md)
  — the reminder is part of the managed-account contract (the helper is the
  recipient; the managed account is the label, never a `.invalid` address).

## The contract to land (G14)

Evidence, then fix only what the evidence condemns:

1. **Reproduce, with evidence.** Make the dead-letter (or the missing
   delivery) reproduce on demand and capture the triad: **handler** (which
   Wolverine handler ran, and with what input), **schedule** (when/why the
   tick fired or did not), and **service location** (which
   `EventReminderService` call ran, with what recipients). This triad is the
   unit's primary deliverable — record it in the handoff, not just in your
   session.
2. **Classify the failure.** From the evidence, state which of the two it is:
   **(a)** a wiring/product defect (handler not registered, schedule pointing
   at the wrong service, recipient resolution wrong on the scheduled path) —
   fix it in the code; or **(b)** a sandbox/environment limitation (SMTP
   unreachable, Mailpit not wired) — record the explicit owner, evidence, and
   next action; do **not** mask it as a product fix.
3. **Prove the running path.** Exercise the real `EventReminderHandler`
   adapter (not a stub of it), then the running job, then Mailpit. The
   required observable results (the plan's matrix): **one reminder per active
   helper**; inbox/mail copy **labelled for the managed person** ("for
   {name}"); **no** reminder staged to a managed `.invalid` recipient; a
   **re-run stages nothing new** (no duplicates).
4. **Do not change the service invariants** pinned by the existing tests
   (one-per-helper, "for {name}" shape, no `.invalid`) unless the evidence
   shows the invariant itself is wrong — and even then, surface it first.
5. **No scope creep:** G15 (ratchet/known-red/render-HTML debt) and G16
   (close docs/cold read) are separate clean-slate prompts.

## Implement (evidence first)

1. **Capture the triad** (handler / schedule / service location) for a failed
   or unobserved reminder on a running instance. Dead-lettered: read the
   Wolverine dead-letter store and the handler's input payload. Not firing:
   inspect the schedule registration and the environment's job runner.
2. **Fix the defect class the evidence names.** Wiring defect → fix the
   handler registration / schedule / adapter, with a test that exercises the
   **adapter** (real `EventReminderHandler`, stubbed service) in addition to
   the existing service tests. Environment limitation → record owner +
   evidence + next action in the handoff; leave the code as-is.
3. **Prove delivery end-to-end** on the running instance: fire the tick,
   confirm the helper's Mailpit inbox holds the reminder labelled "for
   {name}", confirm no `.invalid` recipient, then re-run and confirm no
   duplicate staging. Record the commands/observations.

## Scope guard

- **In:** `EventReminderService` **only if** the evidence shows a product
  defect there, the `EventReminderHandler` adapter + its schedule
  registration, the adapter-level tests, and the running-instance evidence.
- **Out (do not do in this unit):** G15, G16, any ratchet rebaseline,
  `WhatsNew`/`Milestones` close flips, and any `// TODO ❓` the owner must
  answer (D4 stays an open investigation until the evidence resolves it).

## Done when

- The handler / schedule / service-location triad is recorded with evidence,
  and the failure is classified as wiring (fixed) or environment (owner +
  next action recorded).
- The scheduled path fires and the helper **receives** the reminder in the
  running instance, labelled for the managed person, with no `.invalid`
  recipient and no duplicate staging on a re-run — or the environment
  limitation is honestly recorded with owner and next action.
- The existing service-level reminder tests still pass; any new adapter-level
  test exercises the real `EventReminderHandler`.
- `dotnet build Kumunita.slnx -c Debug` succeeds; `pwsh tools/check.ps1 -Fast`
  introduces **no new** red relative to the starting commit (carried reds are
  pre-existing — record their first-red, don't hide them).

No step in this prompt authorizes a silent rebaseline, a skipped known red,
or a shipped claim before G16's integrated cold read.
