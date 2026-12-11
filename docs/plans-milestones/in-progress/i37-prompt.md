---
id: i37-prompt
title: "Prompt: IMPROVE-SOCIETY I37 — the Web \"acting as\" switch"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i32-prompt.md
lane: improve-society
updated: 2026-12-11
landed: 63f94e11
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I37** — the Web "acting as" switch: a data-protected
> cookie marker (never an Identity claim), validated against a live grant each
> request, middleware filling `IActingAsContext`, one audit row per switch.
> **Done when:** tests: revoked grant clears the marker. **Who is it for:** the
> next coding agent (fresh context). **When to read the rest:** when starting
> I37 — read ADR 0308 D9 first.

# Fresh-context prompt: IMPROVE-SOCIETY I37

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](../plan-improve-society.md) is merged. Landed so
far: **ADR 0308** at `6c1d4fa7`, **I31** at `db3ce851` (`Profile.IsManaged`
+ `RegisterManagedAccountAsync`), **I33** at `46fb267d`
(`ManagedAccountRequest` + the request/approve/decline lane), **I34** at
`f5fa84a1` (`HelperScope`), **I35** at `b199cc4c` (the grant write seams),
**I36** at `f9f03464` (the acting-as grant resolution: `IActingAsContext`,
`GetActiveGrantForOwnerAsync`, `CanActForAsync`), **I32** at `3697735f` (the
guardian "add a child without email" lane). The next unit is **I37**:

> **I37** — Web: `POST /acting-as/{ownerId}` / `POST /acting-as/clear`;
> marker in a data-protected cookie (not a claim), validated each request
> against an active grant (stale → cleared); middleware fills
> `IActingAsContext`; audit row per switch; tests. **Done when:** tests:
> revoked grant clears the marker.

Current state you are building on:

- **The resolution exists (I36):** `IUserInfoService.GetActiveGrantForOwnerAsync(delegateId, ownerId)`
  (the named-owner grant query) + `CanActForAsync(helperId, managedAccountId,
  actionId)`. The marker seam is `IActingAsContext`
  (`src/Kumunita.Core/Authorization/IActingAsContext.cs`) with
  `NoActingAsContext` as the registered default; `AuthorizationService` takes
  an optional `IActingAsContext?` and resolves through it at both grant call
  sites.
- **The creation lanes exist:** the guardian child shape (I32,
  `IManagedAccountService.CreateManagedChildAsync`) and the adult-request
  approve lane (I33, `ApproveAsync`) — both mint the managed account + the
  helper grant the switch validates against.
- **The grant revoke path exists (I35):** `RevokeGrantAsync` — a revoked
  grant is what makes the marker stale.

## Rules

- **The marker is server-side — a data-protected cookie, never an Identity claim**
  (the thin-token invariant, ADR 0308 D9 + ADR 0001 §B: no relational data in
  the token). The cookie value is the **owner's subject id**; it is validated
  **every request** against a live grant (`GetActiveGrantForOwnerAsync`) —
  stale (revoked / expired / gone) → **cleared**, not honored. No switch ⇒ the
  helper is themself (the default context is none). One helper may serve
  several people — the switch is per-named-owner, never first-grant-only.
- **Audit row per switch** (audit-by-default): switch-on and switch-clear each
  append one audit row (mirror the `delegation.*` verb family; `Via:
  Delegation`). Additive only — the I36 refusal audit stays as-is.
- **Thin-token, fat-authorization:** the middleware fills `IActingAsContext`
  from the cookie + the live grant — it invents no new authorization surface.
- Additive only: no existing seam's meaning changes; their tests stay green.
- House comment rule (what/when/throws + ADR number): cite ADR 0308, never
  unit codes like `I37` in code comments (the lane-code ratchet —
  `tools/devx/devx-check.ps1`; write "invariant C-4" not `C4`, and cite the
  ADR number, not a raw lane code).

## Gates before you commit

1. `pwsh tools/check.ps1 -Fast` — the red set must be identical to
   baseline (`git stash -u` + re-run; do not assume counts). The `web` /
   `docs` / `code` steps carry pre-existing reds; the `devx` code-map step
   goes stale whenever the context list changes — regenerate with
   `pwsh tools/devx/code-map.ps1` if it fails on your diff.
2. The new tests pass under the assembly fixture (the middleware test mirrors
   the `Security/*Middleware` harness shape: back `Response.Body` with a
   MemoryStream; `StringValues.ToString()` is "" not null; the grant tests
   mirror `ManagedAccountRequestLaneTests`' two-store boot if they cross
   EF + Marten).
3. `python3 tools/society/society-measure.py --check` → exit 0;
   `python3 tools/ux/ux-measure.py --check` → exit 0.

## Commit

One commit, house style (em dash, lane reference):

    feat(web): acting-as switch — data-protected cookie + middleware filling IActingAsContext, validated per request (IMPROVE-SOCIETY I37)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note which ADR 0308 decisions the lane
implements (D9 the switch + the thin-token marker) and what stays out of scope
(the account-menu "Act as …" list + the persistent banner — I38; the
`ActedById` write lanes — I41–I43).

After the commit: stamp this file's front matter with `landed: <hash>`.
The following units are **I38** (the account-menu "Act as …" list + the
persistent "You're acting as X — switch back" banner; depends on I37) and
**I41** (the `ActedById` write lanes, batch 1: posts/replies/group posts/
group replies; depends on I36) — write the next prompt brief.
