---
id: i40-prompt
title: "Prompt: IMPROVE-SOCIETY I40 — the managed-account notification lane (managed.request / managed.decided / helper.renewal)"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i39-prompt.md
lane: improve-society
updated: 2026-12-14
landed: bba7dd35
landed: bba7dd35
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I40** — three notification kinds for the managed-account
> cluster: `managed.request` → GlobalAdmins, `managed.decided` → requester,
> `helper.renewal` 30 days before the grant's `To`. **Done when:** the three
> kinds are emitted with links. **Who is it for:** the next coding agent
> (fresh context). **When to read the rest:** when starting I40 — I33 landed
> at `46fb267d` (the request/approve/decline lane), I35 at `b199cc4c` (the
> grant write seams), I39 at `8c56db38` (the Web surfaces); read ADR 0308
> D2/D3 first.

# Fresh-context prompt: IMPROVE-SOCIETY I40

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](../plan-improve-society.md) is merged; the
managed-account cluster is built: **I31–I39 + I48–I51 are landed** (the
request → approve lane, the helper grant seams, the Web surfaces, the upgrade
lane). The next unit is **I40**:

> **I40** — Notifications: `managed.request` → GlobalAdmins;
> `managed.decided` → requester; `helper.renewal` 30 days before `To` →
> helper + admins; add to `NotificationKinds.Known`; tests. **Done when:**
> three kinds emitted with links.

Current state you are building on:

- **The request lane exists (I33):** `IManagedAccountService`
  (`src/Kumunita.Core/UserInfo/IManagedAccountService.cs`): `RequestAsync` /
  `ApproveAsync` / `DeclineAsync` — each already writes its
  `managed-account.request` / `.approve` / `.decline` audit row in the same
  commit (invariant C-3). The notification emission rides those seams —
  additive, no existing seam's meaning changes.
- **The grant seams exist (I35):** `CreateGrantAsync` / `RenewGrantAsync` /
  `RevokeGrantAsync` (`src/Kumunita.Core/UserInfo/UserInfoService.cs`); the
  grant's `To` defaults to +12 months. `helper.renewal` is the 30-days-before-
  `To` window — it needs a **scheduled read** (check how the existing
  scheduled ticks work before inventing one; the plan's named read is "an
  existing scheduled tick").
- **The notification vocabulary is closed:** `NotificationKinds.Known`
  (`src/Kumunita.Core/Notifications/NotificationKinds.cs`) — add the three
  kinds there (additively); the emitter is `INotificationEmitter` (the
  `ManagedAccountService` ctor currently takes none — check the DI registration
  and the `IdentityService` emitter wiring precedent).
- **The Web surfaces exist (I39):** `ManagedAccountsController` +
  `Views/ManagedAccounts/` — the request form's flash and the queue are
  in place; notification links should point at surfaces that exist (the
  `/admin/managed-accounts` queue; the requester's own request state — there
  is no resident-facing "my requests" page yet; do not invent one, link to
  what exists or to the form).

## Rules

- **Additive only:** no existing seam's meaning changes; their tests stay
  green. The three kinds join `NotificationKinds.Known`; the emitter call
  sites ride the existing service methods (the notification write is part of
  the same commit as the state write where the lane already commits —
  invariant C-3).
- **Keys:** every new UI string goes through the closed key registry
  (`src/Kumunita.Core/Localization/Keys/{en,de,fr,da}/<surface>.json`); the
  notification-kind label keys follow the existing notification-surface shape —
  check how the existing kinds' labels are registered and mirrored.
- Additive baseline discipline: `society-baseline.json` / `ux-baseline.json`
  only move if a measurement genuinely moves; re-base honestly with a note.
- House comment rule (what/when/throws + ADR number): cite ADR 0308, never
  unit codes like `I40` in code comments (the lane-code ratchet —
  `tools/devx/devx-check.ps1`).

## Gates before you commit

1. `pwsh tools/check.ps1 -Fast` — the red set must be identical to baseline
   (`git stash -u` + re-run; do not assume counts). The `web` / `docs` /
   `code` steps carry pre-existing reds; the `devx` code-map step goes stale
   whenever the context list changes — regenerate with
   `pwsh tools/devx/code-map.ps1` if it fails on your diff.
2. The new tests pass under the assembly fixture (mirror the
   `ManagedAccountRequestLaneTests` two-store boot for the Core seam; the
   notification-emitter contract shape is pinned by
   `tests/Kumunita.Core.Tests/Notifications/NotificationEmitterContractTests.cs`).
3. `python3 tools/society/society-measure.py --check` → exit 0;
   `python3 tools/ux/ux-measure.py --check` → exit 0.

## Commit

One commit, house style (em dash, lane reference):

    feat(core): the managed-account notification lane — managed.request / managed.decided / helper.renewal (IMPROVE-SOCIETY I40)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note which ADR 0308 decisions the lane
implements and what stays out of scope (the `ActedById` write lanes are landed
I41–I43; the `_Byline` rendering is I44–I46, landed).

After the commit: stamp this file's front matter with `landed: <hash>`. The
following units are **I47** (the `_Byline` "· via {helper}" label — the brief
exists at `i47-prompt.md`, unstamped) and **I52** (the governance guidance
docs) — write the next prompt brief.