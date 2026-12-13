---
id: i43-prompt
title: "Prompt: IMPROVE-SOCIETY I43 — the ActedById write lanes, batch 3 (messages / group messages)"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i42-prompt.md
lane: improve-society
updated: 2026-12-13
landed: 64fba44b
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I43** — the `ActedById` (additive) field set by the
> batch-3 write lanes while a helper is acting for a managed account:
> 1:1 messages, group messages. **Done when:** tests: acting message
> stores both ids.
> **Who is it for:** the next coding agent (fresh context).
> **When to read the rest:** when starting I43 — read ADR 0308 D4/D9 first;
> I42 landed at `8cb7e890` (the batch-2 write lanes: announcement comments /
> to-do comments / event RSVPs / inventory check-outs).

# Fresh-context prompt: IMPROVE-SOCIETY I43

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](../plan-improve-society.md) is merged. Landed so
far: **ADR 0308** at `6c1d4fa7`, **I31** at `db3ce851`, **I33** at `46fb267d`,
**I34** at `f5fa84a1`, **I35** at `b199cc4c`, **I36** at `f9f03464` (the
acting-as grant resolution: `IActingAsContext`, `GetActiveGrantForOwnerAsync`,
`CanActForAsync`), **I32** at `3697735f`, **I37** at `63f94e11` (the Web
"acting as" switch), **I38** at `0b70da33` (the account-menu "Act as …" list +
the persistent banner), **I41** at `b7f9c260` (the batch-1 `ActedById` write
lanes: posts / replies / group posts / group replies), **I42** at `8cb7e890`
(the batch-2 `ActedById` write lanes). The next unit is **I43**:

> **I43** — `ActedById` (additive) set by write lanes while acting — batch 3:
> messages, group messages; tests. **Done when:** tests: acting message stores
> both ids.

Current state you are building on:

- **The batch-1 + batch-2 write lanes exist:** `Post` / `PostReply` /
  `AnnouncementComment` / `TodoComment` / `EventRsvp` / `InventoryCheckout`
  carry the additive `ActedById` (nullable, null by default). Each owning
  service takes an optional `IActingAsContext? actingAs` ctor param and a
  private `ResolveActedById(actorId)` that records the acting-as owner while
  the marker names a different account. **Mirror this exact shape** on the
  batch-3 surfaces.
- **The acting-as resolution exists (I36):** `IActingAsContext` (the
  request-scoped seam — the Web side fills it from the I37 cookie marker). No
  switch ⇒ the helper is themself.

## The batch-3 surfaces (read each before writing)

- **1:1 messages:** `src/Kumunita.Core/Messaging/Message.cs` (the
  `SenderId` field — the message's sender) + the `SendAsync` lane in
  `src/Kumunita.Core/Messaging/MessagingService.cs` (the `SenderId = actorId`
  store site) + `src/Kumunita.Core/Messaging/DependencyInjection.cs`.
- **Group messages:** `src/Kumunita.Core/GroupMessaging/GroupMessage.cs` (the
  `SenderId` field) + the send lane in
  `src/Kumunita.Core/GroupMessaging/GroupMessagingService.cs` (the
  `SenderId = actorId` store site) +
  `src/Kumunita.Core/GroupMessaging/DependencyInjection.cs`.

NOTE: the messaging services already take optional nullable ctor params
(`userInfo?`, `notifications?`, `mentions?` — the CS1736 shape). Add
`IActingAsContext? actingAs = null` as the **last** optional param; the
existing positional call sites (several Core tests construct
`new MessagingService(store)` / `new GroupMessagingService(store, userInfo,
…)`) keep compiling unchanged.

## Rules

- **`ActedById` is additive** (ADR 0004 §B.1 additive — the same posture as
  the batch-1 / batch-2 fields). The field is **null by default** (no acting —
  the sender is themself); it is set **only while a helper is acting for a
  managed account** (the request's acting-as owner from the `IActingAsContext`).
  The write lane records **both** ids: the sender id (`SenderId` — the actor
  the message is attributed to) and `ActedById` (the acting-as owner — the
  managed account the helper acts for). The display contract "· via {helper}"
  (ADR 0308 D4) hangs off this pair — the rendering is the later `_Byline`
  unit, this unit is the **write** side only.
- **The acting-as owner comes from the `IActingAsContext`, never a claim**
  (the thin-token invariant, ADR 0308 D9 + ADR 0001 §B): the write lane reads
  the request's acting-as state through the scoped seam (the I37 middleware
  fills it), not from an identity claim. When no switch is set, `ActedById`
  stays null (the helper is themself — the sender IS the actor).
- **The action must be within the grant's scope** (invariant C-2 / ADR 0308
  D3): the write lane does not re-derive authorization (that is the
  `Authorization` service's job — thin-token, fat-authorization); it records
  the pair when the acting-as context is set.
- **Additive only:** no existing seam's meaning changes; their tests stay
  green. The sender-id / read / lane semantics stay as-is. The
  `convo_uidx_pair`-style business keys and the unread-marker reads key off
  `SenderId` only — `ActedById` must NOT enter any index or read predicate.
- House comment rule (what/when/throws + ADR number): cite ADR 0308, never
  unit codes like `I43` in code comments (the lane-code ratchet —
  `tools/devx/devx-check.ps1`; write "invariant C-2" not `C2`, and cite the
  ADR number, not a raw lane code). Even a bare `C3` in a comment counts as a
  ratchet hit — keep comments to ADR numbers.

## Gates before you commit

1. `pwsh tools/check.ps1 -Fast` — the red set must be identical to
   baseline (`git stash -u` + re-run; do not assume counts). The `web` /
   `docs` / `code` steps carry pre-existing reds; the `devx` code-map step
   goes stale whenever the context list changes — regenerate with
   `pwsh tools/devx/code-map.ps1` if it fails on your diff.
2. The new Core tests pass under the assembly fixture (mirror the
   `ActedByIdWriteLaneTests` / `ActedByIdWriteLaneTestsBatch2`
   `BootStoreAsync` shape in `tests/Kumunita.Core.Tests/Posts/` — a fresh
   scratch Postgres DB per test, the Marten store bootstrapped with the
   features + doc registrations). Name the new test file after the behavior,
   not a lane code (the `test-files-at-root` / `lane-named-test-files` devx
   gates).
3. `python3 tools/society/society-measure.py --check` → exit 0;
   `python3 tools/ux/ux-measure.py --check` → exit 0.

## Commit

One commit, house style (em dash, lane reference):

    feat(core): ActedById write lanes, batch 3 — messages/group messages record the acting helper (IMPROVE-SOCIETY I43)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note which ADR 0308 decisions the lane
implements (D4 the display contract's write side, D9 the thin-token marker)
and what stays out of scope (the `_Byline` "· via {helper}" rendering; the
remaining `_Byline` batches).

After the commit: stamp this file's front matter with `landed: <hash>`.
The following unit is **I47** (the `_Byline` "· via {helper}" rendering;
depends on I41–I46) — write the next prompt brief.