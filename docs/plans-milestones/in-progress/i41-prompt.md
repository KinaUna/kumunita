---
id: i41-prompt
title: "Prompt: IMPROVE-SOCIETY I41 — the ActedById write lanes, batch 1 (posts / replies / group posts / group replies)"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i37-prompt.md
lane: improve-society
updated: 2026-12-11
landed: b7f9c260
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I41** — the `ActedById` (additive) field set by the
> write lanes while a helper is acting for a managed account, batch 1: posts,
> replies, group posts, group replies. **Done when:** tests: acting post
> stores both ids. **Who is it for:** the next coding agent (fresh context).
> **When to read the rest:** when starting I41 — read ADR 0308 D4/D9 first;
> I36 landed at `f9f03464` (the acting-as grant resolution), I37 at
> `63f94e11` (the Web "acting as" switch).

# Fresh-context prompt: IMPROVE-SOCIETY I41

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](../plan-improve-society.md) is merged. Landed so
far: **ADR 0308** at `6c1d4fa7`, **I31** at `db3ce851`
(`Profile.IsManaged` + `RegisterManagedAccountAsync`), **I33** at `46fb267d`
(`ManagedAccountRequest` + the request/approve/decline lane), **I34** at
`f5fa84a1` (`HelperScope`), **I35** at `b199cc4c` (the grant write seams),
**I36** at `f9f03464` (the acting-as grant resolution: `IActingAsContext`,
`GetActiveGrantForOwnerAsync`, `CanActForAsync`), **I32** at `3697735f` (the
guardian "add a child without email" lane), **I37** at `63f94e11` (the Web
"acting as" switch: `POST /acting-as/{ownerId}` / `POST /acting-as/clear`,
the data-protected cookie marker, the middleware filling `IActingAsContext`).
The next unit is **I41**:

> **I41** — `ActedById` (additive) set by write lanes while acting — batch 1:
> posts, replies, group posts, group replies; tests. **Done when:** tests:
> acting post stores both ids.

Current state you are building on:

- **The acting-as resolution exists (I36):** `IActingAsContext` (the
  request-scoped seam — the Web side fills it from the I37 cookie marker),
  `IUserInfoService.GetActiveGrantForOwnerAsync(delegateId, ownerId)` (the
  named-owner grant query), `CanActForAsync(helperId, managedAccountId, actionId)`
  (the action-scoped resolution). When a helper is acting for a managed
  account, the request's acting-as owner is available through the
  `IActingAsContext`.
- **The switch exists (I37):** the data-protected `kumunita.acting-as` cookie
  marker (never an Identity claim — the thin-token invariant, ADR 0001 §B),
  validated every request against a live grant; the `ActingAsMiddleware` fills
  the per-request `IActingAsContext`. No switch ⇒ the helper is themself.
- **The write lanes exist:** `PostService` create/reply lanes
  (`CreatePostAsync` / the reply lane), `GroupPostService`
  (`CreateGroupPostAsync` / the group reply lane) — these are the batch-1
  surfaces that must record **who acted** (`ActedById`) alongside **who authored**
  (`AuthorId`).

## Rules

- **`ActedById` is additive** (ADR 0004 §B.1 additive — the same posture as
  the prior additive `Post` fields: M3b's `Status`, ADR 0013's `GroupId`,
  ADR 0018's authored-in-language). The field is **null by default** (no
  acting — the author is themself); it is set **only while a helper is acting
  for a managed account** (the request's acting-as owner from the
  `IActingAsContext`). The write lane records **both** ids: `AuthorId` (the
  managed account the content is attributed to) and `ActedById` (the helper who
  acted). The display contract "· via {helper}" (ADR 0308 D4) hangs off this
  pair — the rendering is a later unit (I44–I47), this unit is the **write**
  side only.
- **The acting-as owner comes from the `IActingAsContext`, never a claim** (the
  thin-token invariant, ADR 0308 D9 + ADR 0001 §B): the write lane reads the
  request's acting-as state through the scoped seam (the I37 middleware fills
  it), not from an identity claim. When no switch is set, `ActedById` stays
  null (the helper is themself — the author IS the actor).
- **The action must be within the grant's scope** (invariant C2 / ADR 0308 D3):
  a helper may only act for a managed account on actions the grant's scope
  carries (`CanActForAsync(helperId, managedAccountId, actionId)`). The write
  lane does not re-derive authorization (that is the `Authorization`
  service's job — thin-token, fat-authorization); it records the pair when the
  acting-as context is set.
- **Additive only:** no existing seam's meaning changes; their tests stay
  green. The `AuthorId` / audience / group-lane semantics stay as-is.
- House comment rule (what/when/throws + ADR number): cite ADR 0308, never
  unit codes like `I41` in code comments (the lane-code ratchet —
  `tools/devx/devx-check.ps1`; write "invariant C-2" not `C2`, and cite the
  ADR number, not a raw lane code).

## Gates before you commit

1. `pwsh tools/check.ps1 -Fast` — the red set must be identical to
   baseline (`git stash -u` + re-run; do not assume counts). The `web` /
   `docs` / `code` steps carry pre-existing reds; the `devx` code-map step
   goes stale whenever the context list changes — regenerate with
   `pwsh tools/devx/code-map.ps1` if it fails on your diff.
2. The new Core tests pass under the assembly fixture (mirror the
   `ActingAsGrantResolutionTests` `BootStoreAsync` shape in
   `tests/Kumunita.Core.Tests/UserInfo/` — a fresh scratch Postgres DB per
   test, the Marten store bootstrapped with the features + doc registrations).
3. `python3 tools/society/society-measure.py --check` → exit 0;
   `python3 tools/ux/ux-measure.py --check` → exit 0.

## Commit

One commit, house style (em dash, lane reference):

    feat(core): ActedById write lanes, batch 1 — posts/replies/group posts/group replies record the acting helper (IMPROVE-SOCIETY I41)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note which ADR 0308 decisions the lane
implements (D4 the display contract's write side, D9 the thin-token marker)
and what stays out of scope (the `_Byline` "· via {helper}" rendering —
I44–I47; the batch-2/3 write lanes — I42/I43).

After the commit: stamp this file's front matter with `landed: <hash>`.
The following units are **I42** (the batch-2 write lanes: announcement
comments, to-do comments, event RSVPs, inventory check-outs; depends on I36)
and **I44** (the `_Byline` partial, batch 1; depends on I41) — write the
next prompt brief.