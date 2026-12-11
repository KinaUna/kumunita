---
id: i38-prompt
title: "Prompt: IMPROVE-SOCIETY I38 — the account-menu \"Act as …\" list + the persistent acting-as banner"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i37-prompt.md
lane: improve-society
updated: 2026-12-11
landed: 0b70da33
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I38** — the account-menu "Act as …" list + the
> persistent "You're acting as X — switch back" banner in
> `_LayoutNotices`; keys. **Done when:** banner on every page while acting.
> **Who is it for:** the next coding agent (fresh context). **When to read
> the rest:** when starting I38 — read ADR 0308 D9 first; I37 landed at
> `63f94e11` (the Web "acting as" switch: the data-protected cookie marker +
> the middleware filling `IActingAsContext`).

# Fresh-context prompt: IMPROVE-SOCIETY I38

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
The next unit is **I38**:

> **I38** — Account menu "Act as …" list + persistent banner "You're acting
> as X — switch back" in `_LayoutNotices`; keys. **Done when:** banner on
> every page while acting.

Current state you are building on:

- **The switch exists (I37):** `POST /acting-as/{ownerId}` /
  `POST /acting-as/clear` (the `ActingAsController`), the data-protected
  `kumunita.acting-as` cookie marker (never an Identity claim — the
  thin-token invariant, ADR 0001 §B), validated every request against a live
  grant (`GetActiveGrantForOwnerAsync`) — stale → cleared, not honored. The
  per-request `IActingAsContext` (the scoped `ActingAsContext`) is filled by
  the `ActingAsMiddleware`. No switch ⇒ the helper is themself.
- **The grant resolution exists (I36):** `IUserInfoService.GetActiveGrantForOwnerAsync(delegateId, ownerId)`
  (the named-owner grant query) + `CanActForAsync(helperId, managedAccountId, actionId)`.
- **The managed-account shape exists (I31/I33):** `Profile.IsManaged`,
  `ManagedAccountRequest` + the approve lane (approve mints the managed
  account + the helper grant the switch validates against).

## Rules

- **The banner is server-rendered, not a claim** (the thin-token invariant,
  ADR 0308 D9 + ADR 0001 §B): the "You're acting as X — switch back" banner
  reads the request's acting-as state from the `IActingAsContext` (filled by
  the I37 middleware), never from an identity claim. The banner must render on
  **every page** while acting (the done-when) — it lives in `_LayoutNotices`
  (the shared notices partial the layout renders).
- **The account-menu "Act as …" list** shows the managed accounts the signed-in
  helper may act for (the accounts for which they hold a live grant). Each
  entry is a `POST /acting-as/{ownerId}` form (antiforgery-covered — the
  global `AutoValidateAntiforgeryTokenAttribute`); the "switch back" action is
  `POST /acting-as/clear`. The list is derived from the helper's live grants
  (one helper may serve several managed accounts — per-named-owner, never
  first-grant-only).
- **Keys:** the new user-facing strings get localization keys (the
  `known-translation-keys` gate — the closed-set translation-key test pins;
  add the keys to the localization JSON + the closed-set list). The house
  pattern: a `Shared/_AccountNav.cshtml` list + a `_LayoutNotices` banner,
  both reading the acting-as state.
- **Additive only:** no existing seam's meaning changes; their tests stay
  green. The I37 switch lanes stay as-is (this unit is the Web display surface
  on top of them).
- House comment rule (what/when/throws + ADR number): cite ADR 0308, never
  unit codes like `I38` in code comments (the lane-code ratchet —
  `tools/devx/devx-check.ps1`; write "invariant C-4" not `C4`, and cite the
  ADR number, not a raw lane code).

## Gates before you commit

1. `pwsh tools/check.ps1 -Fast` — the red set must be identical to
   baseline (`git stash -u` + re-run; do not assume counts). The `web` /
   `docs` / `code` steps carry pre-existing reds; the `devx` code-map step
   goes stale whenever the context list changes — regenerate with
   `pwsh tools/devx/code-map.ps1` if it fails on your diff.
2. The new tests pass under the assembly fixture (mirror the
   `BlockedAccountMiddlewareTests` / `AnnouncementControllerTests` harness
   shape for the Web surface; the closed-set translation-key test pins the new
   keys).
3. `python3 tools/society/society-measure.py --check` → exit 0;
   `python3 tools/ux/ux-measure.py --check` → exit 0.

## Commit

One commit, house style (em dash, lane reference):

    feat(web): account-menu "Act as …" list + persistent acting-as banner (IMPROVE-SOCIETY I38)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note which ADR 0308 decisions the lane
implements (D9 the switch + the thin-token marker) and what stays out of
scope (the `ActedById` write lanes — I41–I43; the `_Byline` "· via {helper}"
rendering — I47).

After the commit: stamp this file's front matter with `landed: <hash>`.
The following units are **I39** (the resident form "Request a managed account
for someone" + the `/admin/managed-accounts` queue; depends on I33) and
**I41** (the `ActedById` write lanes, batch 1: posts/replies/group posts/
group replies; depends on I36) — write the next prompt brief.