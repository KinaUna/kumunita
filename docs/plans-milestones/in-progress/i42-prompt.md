---
id: i42-prompt
title: "Prompt: IMPROVE-SOCIETY I42 — the ActedById write lanes, batch 2 (announcement comments / to-do comments / event RSVPs / inventory check-outs)"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i41-prompt.md
lane: improve-society
updated: 2026-12-11
landed: 8cb7e890
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I42** — the `ActedById` (additive) field set by the
> batch-2 write lanes while a helper is acting for a managed account:
> announcement comments, to-do comments, event RSVPs, inventory check-outs.
> **Done when:** tests: acting comment/RSVP/checkout stores both ids.
> **Who is it for:** the next coding agent (fresh context).
> **When to read the rest:** when starting I42 — read ADR 0308 D4/D9 first;
> I41 landed at `b7f9c260` (the batch-1 write lanes: posts / replies / group
> posts / group replies).

# Fresh-context prompt: IMPROVE-SOCIETY I42

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](../plan-improve-society.md) is merged. Landed so
far: **ADR 0308** at `6c1d4fa7`, **I31** at `db3ce851`, **I33** at `46fb267d`,
**I34** at `f5fa84a1`, **I35** at `b199cc4c`, **I36** at `f9f03464` (the
acting-as grant resolution: `IActingAsContext`, `GetActiveGrantForOwnerAsync`,
`CanActForAsync`), **I32** at `3697735f`, **I37** at `63f94e11` (the Web
"acting as" switch), **I38** at `0b70da33` (the account-menu "Act as …" list +
the persistent banner), **I41** at `b7f9c260` (the batch-1 `ActedById` write
lanes). The next unit is **I42**:

> **I42** — `ActedById` (additive) set by write lanes while acting — batch 2:
> announcement comments, to-do comments, event RSVPs, inventory check-outs;
> tests. **Done when:** tests: acting comment/RSVP/checkout stores both ids.

Current state you are building on:

- **The batch-1 write lanes exist (I41):** `Post` / `PostReply` carry the
  additive `ActedById` (nullable, null by default); `PostService` /
  `GroupPostService` take an optional `IActingAsContext? actingAs` ctor param
  and a private `ResolveActedById(actorId)` that records the acting-as owner
  while the marker names a different account. The DI registration passes the
  live `IActingAsContext` to both services. **Mirror this exact shape** on the
  batch-2 surfaces.
- **The acting-as resolution exists (I36):** `IActingAsContext` (the
  request-scoped seam — the Web side fills it from the I37 cookie marker),
  `IUserInfoService.GetActiveGrantForOwnerAsync(delegateId, ownerId)`,
  `CanActForAsync(helperId, managedAccountId, actionId)`. When a helper is
  acting for a managed account, the request's acting-as owner is available
  through the `IActingAsContext`.
- **The switch exists (I37):** the data-protected `kumunita.acting-as` cookie
  marker (never an Identity claim — the thin-token invariant, ADR 0001 §B),
  validated every request against a live grant; the `ActingAsMiddleware` fills
  the per-request `IActingAsContext`. No switch ⇒ the helper is themself.

## The batch-2 surfaces (read each before writing)

- **Announcement comments:** `src/Kumunita.Core/Announcements/AnnouncementComment.cs`
  (the `AuthorId` field) + the comment write lane in
  `AnnouncementService.Comments.cs` (the `AuthorId = actorId` store site).
- **To-do comments:** `src/Kumunita.Core/Projects/TodoComment.cs` (the
  `AuthorId` field) + `TodoCommentService.cs` / `ITodoCommentService.cs` (the
  comment create lane).
- **Event RSVPs:** `src/Kumunita.Core/Events/EventRsvp.cs` (the `UserId`
  field — the RSVP row's actor) + the `RsvpAsync` lane in
  `EventService.cs` / `IEventService.cs`.
- **Inventory check-outs:** `src/Kumunita.Core/Inventory/InventoryCheckout.cs`
  (the `BorrowerId` field — who checked it out) + the `CheckOutAsync` lane in
  `InventoryService.cs` / `IInventoryService.cs`.

## Rules

- **`ActedById` is additive** (ADR 0004 §B.1 additive — the same posture as
  the batch-1 `Post` / `PostReply` fields). The field is **null by default**
  (no acting — the author is themself); it is set **only while a helper is
  acting for a managed account** (the request's acting-as owner from the
  `IActingAsContext`). The write lane records **both** ids: the author id
  (`AuthorId` / `UserId` / `BorrowerId` — the actor the content is attributed
  to) and `ActedById` (the acting-as owner — the managed account the helper
  acts for). The display contract "· via {helper}" (ADR 0308 D4) hangs off
  this pair — the rendering is the later `_Byline` unit (I47), this unit is
  the **write** side only.
- **The acting-as owner comes from the `IActingAsContext`, never a claim**
  (the thin-token invariant, ADR 0308 D9 + ADR 0001 §B): the write lane reads
  the request's acting-as state through the scoped seam (the I37 middleware
  fills it), not from an identity claim. When no switch is set, `ActedById`
  stays null (the helper is themself — the author IS the actor).
- **The action must be within the grant's scope** (invariant C-2 / ADR 0308
  D3): a helper may only act for a managed account on actions the grant's
  scope carries (`CanActForAsync(helperId, managedAccountId, actionId)`). The
  write lane does not re-derive authorization (that is the `Authorization`
  service's job — thin-token, fat-authorization); it records the pair when the
  acting-as context is set.
- **Additive only:** no existing seam's meaning changes; their tests stay
  green. The author-id / audience / lane semantics stay as-is.
- House comment rule (what/when/throws + ADR number): cite ADR 0308, never
  unit codes like `I42` in code comments (the lane-code ratchet —
  `tools/devx/devx-check.ps1`; write "invariant C-2" not `C2`, and cite the
  ADR number, not a raw lane code).

## Gates before you commit

1. `pwsh tools/check.ps1 -Fast` — the red set must be identical to
   baseline (`git stash -u` + re-run; do not assume counts). The `web` /
   `docs` / `code` steps carry pre-existing reds; the `devx` code-map step
   goes stale whenever the context list changes — regenerate with
   `pwsh tools/devx/code-map.ps1` if it fails on your diff.
2. The new Core tests pass under the assembly fixture (mirror the
   `ActedByIdWriteLaneTests` `BootStoreAsync` shape in
   `tests/Kumunita.Core.Tests/Posts/` — a fresh scratch Postgres DB per test,
   the Marten store bootstrapped with the features + doc registrations).
3. `python3 tools/society/society-measure.py --check` → exit 0;
   `python3 tools/ux/ux-measure.py --check` → exit 0.

## Commit

One commit, house style (em dash, lane reference):

    feat(core): ActedById write lanes, batch 2 — announcement comments/to-do comments/event RSVPs/inventory check-outs record the acting helper (IMPROVE-SOCIETY I42)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note which ADR 0308 decisions the lane
implements (D4 the display contract's write side, D9 the thin-token marker)
and what stays out of scope (the `_Byline` "· via {helper}" rendering — I47;
the batch-3 write lanes — messages / group messages, I43).

After the commit: stamp this file's front matter with `landed: <hash>`.
The following units are **I43** (the batch-3 write lanes: messages, group
messages; depends on I36) and **I47** (the `_Byline` "· via {helper}"
rendering; depends on I41–I46) — write the next prompt brief.