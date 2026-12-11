---
id: i36-prompt
title: "Prompt: IMPROVE-SOCIETY I36 — acting-as grant resolution"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i33-prompt.md
lane: improve-society
updated: 2026-12-10
landed: f9f03464
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I36** — the acting-as grant resolution: given a helper
> acting for a managed account, resolve the grant that makes it possible
> (the `DelegationGrant` read-side over the I34 `HelperScope` vocabulary),
> with the display contract "· via {helper}" (ADR 0308 D4). **Done when:**
> tests: a helper's action on a managed account resolves through the grant;
> an action outside the grant's scope is refused. **Who is it for:** the next
> coding agent (fresh context). **When to read the rest:** when starting I36 —
> I33 landed at `46fb267d` (the `ManagedAccountRequest` doc + the
> approve lane), I35 landed at `b199cc4c` (the grant write seams),
> I34 landed at `f5fa84a1` (`HelperScope`); read ADR 0308 D3/D4 first.

# Fresh-context prompt: IMPROVE-SOCIETY I36

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](../plan-improve-society.md) is merged;
**ADR 0308 landed at `6c1d4fa7`**, **I31 landed at `db3ce851`**
(`Profile.IsManaged` + `RegisterManagedAccountAsync`), **I34 landed at
`f5fa84a1`** (the `HelperScope` closed vocabulary), **I35 landed at
`b199cc4c`** (the grant write seams: `CreateGrantAsync` / `NarrowGrantAsync`
/ `RenewGrantAsync` / `RevokeGrantAsync`), **I33 landed at `46fb267d`**
(the `ManagedAccountRequest` doc + the `IManagedAccountService` approve
lane — approve creates the managed account + the grant to the requester).
The next unit is **I36**:

> **I36** — Core: the acting-as grant resolution — resolve a helper's
> standing to act on a managed account's behalf through the
> `DelegationGrant` (the read-side over the I34 `HelperScope` vocabulary):
> "may this actor perform action X for managed account Y?" answered from
> the live grant + the closed scope, not from identity claims (thin-token,
> fat-authorization). The display contract "· via {helper}" (ADR 0308 D4)
> hangs off the same resolution. **Done when:** tests: a helper's action
> resolves through the grant; an action outside the scope is refused.

Current state you are building on:

- **The write side exists (I35):** `IUserInfoService.CreateGrantAsync`
  seeds the grant's scope from the fixed `HelperScope.Preset` vocabulary,
  `To` = From + 12 months, one `delegation.grant` audit row each. The
  approve lane (I33) owns the managed account + the grant-to-the-requester.
  **What does NOT exist:** the read/resolution side — given (actor,
  managed account, action id), is the actor the managed account's helper
  and is the action within the grant's scope? That is this unit.
- **`HelperScope` exists (I34):** `Preset` / `Never` / `Narrow` /
  `IsKnownAction`, the nested `HelperActionId` constants. The resolution
  checks an action id against the **live grant's scope**, not the preset
  alone (a narrowed grant refuses what a preset grant would allow).
- **Thin-token, fat-authorization (the house rule):** "may this actor see
  that resource?" is resolved by the `Authorization` service per request,
  never an identity claim. The acting-as resolution follows the same
  posture — a query-time decision over the live rows (invariant C-4: live
  rows read directly, no projection).
- **The display contract (ADR 0308 D4):** "· via {helper}" — where a
  managed person's authored content is displayed, the acting helper is
  named. The resolution seam this unit lands is what such a display would
  call to learn *who* the helper is; this unit is the **Core resolution**
  only — no views, no Web surface (that is the Web unit that follows).

## Rules

- **Core-only seam:** the resolution surface on the Core side (the
  `IUserInfoService` grant reads or a small dedicated seam — the house
  precedent is to extend `IUserInfoService`'s grant family:
  `GetActiveGrantAsync(delegateId)` already exists from I35; the new
  resolution is the **action-scoped** question on top of it). ≤ ~5 files +
  the test file(s). No Web surface, no views, no keys.
- **The resolution question:** given (helperId, managedAccountId, actionId)
  — is helperId within the live, unexpired grant that managedAccountId
  granted to them, and does the grant's scope carry actionId? A Never id
  can never resolve true (the closed vocabulary — `HelperScope.Narrow`
  only removes, so a Never id never enters; the resolution must still
  refuse it by construction). Expired grants (`To` < now) refuse.
- **Audit posture:** a resolution that **refuses** an action is an audit
  question — follow the `Authorization` service's audit-by-default shape
  for denied content reads (access to audience-restricted content is always
  logged). A successful resolution that is merely a read may append none
  (the ADR 0308 D4 display contract renders the name; the audit row is the
  refusal's record).
- **No new authorization enum value** unless the resolution genuinely
  needs one (the additive-append precedent: `AccessVia` values are frozen
  unless the least-distortion slot demands a new one — check
  `src/Kumunita.Core/Authorization/Decision.cs` first; the existing values
  likely suffice).
- Additive only: no existing seam's meaning changes; their tests stay green.
- House comment rule (what/when/throws + ADR number): cite ADR 0308, never
  unit codes like `I36` in code comments (the lane-code ratchet —
  `tools/devx/devx-check.ps1`; write "invariant C-3" not `C3`).

## Gates before you commit

1. `pwsh tools/check.ps1 -Fast` — the red set must be identical to
   baseline (`git stash -u` + re-run; do not assume counts). Note: the
   `web` / `docs` / `code` steps carry pre-existing reds; the `devx`
   code-map step goes stale whenever the context list changes — regenerate
   with `pwsh tools/devx/code-map.ps1` if it fails on your diff.
2. The new Core tests pass under the assembly fixture (mirror the
   `ManagedAccountGrantSeamTests` shape in
   `tests/Kumunita.Core.Tests/UserInfo/`).
3. `python3 tools/society/society-measure.py --check` → exit 0;
   `python3 tools/ux/ux-measure.py --check` → exit 0.

## Commit

One commit, house style (em dash, lane reference):

    feat(core): acting-as grant resolution — action-scoped helper standing (IMPROVE-SOCIETY I36)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note which ADR 0308 decisions the seam
implements and what stays out of scope (the Web display surface, the
"· via {helper}" rendering).

After the commit: stamp this file's front matter with `landed: <hash>`.
The following units are **I32** (guardian "add a child without email" —
depends on I31, I34, I35, all landed) and the Web display unit that
follows I36 — write the next prompt brief.