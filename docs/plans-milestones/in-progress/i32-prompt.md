---
id: i32-prompt
title: "Prompt: IMPROVE-SOCIETY I32 — guardian \"add a child without email\" lane"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i36-prompt.md
lane: improve-society
updated: 2026-12-11
landed: 3697735f
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I32** — the guardian "add a child without email" option:
> the guardian creates a managed account for a child (no email, cannot sign in)
> and becomes its helper through a preset-scoped grant + the existing guardian
> link. **Done when:** tests: child created with no email; guardian can act for
> it. **Who is it for:** the next coding agent (fresh context). **When to read
> the rest:** when starting I32 — I31 landed at `db3ce851` (`Profile.IsManaged`
> + `RegisterManagedAccountAsync`), I34 landed at `f5fa84a1` (`HelperScope`),
> I35 landed at `b199cc4c` (the grant write seams), I36 landed at `f9f03464`
> (the acting-as grant resolution); read ADR 0308 D1–D3 first.

# Fresh-context prompt: IMPROVE-SOCIETY I32

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](../plan-improve-society.md) is merged;
**ADR 0308 landed at `6c1d4fa7`**, **I31 landed at `db3ce851`**
(`Profile.IsManaged` + `RegisterManagedAccountAsync` — no password, cannot
sign in, never mailed), **I34 landed at `f5fa84a1`** (`HelperScope` closed
vocabulary), **I35 landed at `b199cc4c`** (the grant write seams:
`CreateGrantAsync` / `NarrowGrantAsync` / `RenewGrantAsync` /
`RevokeGrantAsync`), **I36 landed at `f9f03464`** (the acting-as grant
resolution: `IActingAsContext`, `GetActiveGrantForOwnerAsync`,
`CanActForAsync`). The next unit is **I32**:

> **I32** — Guardian "add a child without email" option →
> `RegisterManagedAccountAsync` + the existing guardian link; the guardian is
> the helper (grant with preset scope); tests. **Done when:** child created
> with no email; guardian can act for it.

Current state you are building on:

- **The managed-account Core seam exists (I31):**
  `IIdentityService.RegisterManagedAccountAsync(displayName, createdById)`
  creates a `Profile.IsManaged` account — no password, cannot sign in (the
  sign-in lane guard refuses it), never mailed. It stages nothing outward
  (no verify token, no OutboxEmail, no signup notification). It writes one
  audit row (`managed-account.create`, via: Admin).
- **The helper vocabulary exists (I34):** `HelperScope.Preset` (read, rsvp,
  post, reply, comment, react, message, inventory.checkout) + the `Never` set
  (account.manage, grant.change, export, delete, vote), `Narrow()` removes
  only. The grant's scope is seeded from the preset.
- **The grant write seams exist (I35):** `IUserInfoService.CreateGrantAsync`
  seeds the preset scope, `To` = From + 12 months, one `delegation.grant`
  audit row each.
- **The resolution exists (I36):** `IUserInfoService.CanActForAsync(helperId,
  managedAccountId, actionId)` answers "may this actor perform action X for
  managed account Y?" from the live grant rows; the acting-as marker is
  `IActingAsContext` (default: none). The Web switch that fills it per
  request is **I37 — not this unit**.

## Rules

- **The guardian lane is the child shape, not the adult-request shape.** ADR
  0308 D2: for a **child**, the guardian lane applies unchanged (no approval
  needed) — the guardian creates the managed account and is its helper. This
  unit does NOT touch `ManagedAccountRequest` / the admin approve queue (that
  is the adult-request lane, I33/I39).
- **The guardian is the helper.** The managed account is created through the
  existing `RegisterManagedAccountAsync` seam; the guardian link is the existing
  `GuardianLink` / guardian lane (ADR 0028/0038) — a guardian does not act
  *as* the child through the guardian link (that direction is *controls over*),
  but the guardian IS the helper through the `DelegationGrant`. Wire both: the
  managed account (I31) + the helper grant (I35, preset scope) + the guardian
  link, in the order the lanes already sequence (account first, then the
  derivative rows).
- **No email, by construction.** The managed account carries the synthetic
  `managed+{id}@kumunita.invalid` email (I31) only to satisfy Identity's
  `RequireUniqueEmail` — it is never mailed and the account cannot sign in.
  Do NOT add a real email field to the guardian form; the "without email"
  option is the whole point.
- **Thin-token, fat-authorization (the house rule):** the acting-as switch is
  NOT this unit (I37). This unit lands the *creation* lane + the tests that
  prove the child exists with no email and the guardian holds a preset-scoped
  grant. The resolution the guardian's actions ride on already exists (I36).
- Additive only: no existing seam's meaning changes; their tests stay green.
- House comment rule (what/when/throws + ADR number): cite ADR 0308, never
  unit codes like `I32` in code comments (the lane-code ratchet —
  `tools/devx/devx-check.ps1`; write "invariant C-3" not `C3`, and cite the
  ADR number, not a raw lane code).

## Gates before you commit

1. `pwsh tools/check.ps1 -Fast` — the red set must be identical to
   baseline (`git stash -u` + re-run; do not assume counts). The `web` /
   `docs` / `code` steps carry pre-existing reds; the `devx` code-map step
   goes stale whenever the context list changes — regenerate with
   `pwsh tools/devx/code-map.ps1` if it fails on your diff.
2. The new tests pass under the assembly fixture (mirror the
   `ManagedAccountRequestLaneTests` shape in `tests/Kumunita.Core.Tests/`
   for the two-store boot if the lane crosses EF + Marten; the guardian lane
   may be Marten-only — check what `GuardianController`'s tests use).
3. `python3 tools/society/society-measure.py --check` → exit 0;
   `python3 tools/ux/ux-measure.py --check` → exit 0. Note: the society
   gate's `email_bound_account_paths` exempts `*Managed*` names — keep the
   new seam's name on that shape if it adds a `Register*`/`*Invite*` method.

## Commit

One commit, house style (em dash, lane reference):

    feat(core): guardian add-a-child-without-email lane — managed account + helper grant + guardian link (IMPROVE-SOCIETY I32)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note which ADR 0308 decisions the lane
implements (D1 managed account, D2 child-shape guardian lane, D3 preset
scope) and what stays out of scope (the acting-as Web switch — I37; the
admin approve queue — I39).

After the commit: stamp this file's front matter with `landed: <hash>`.
The following units are **I37** (the Web "acting as" switch — the
data-protected cookie + middleware that fills `IActingAsContext`; depends on
I36) and **I39** (the resident request form + admin queue; depends on I33) —
write the next prompt brief.