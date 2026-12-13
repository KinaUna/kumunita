---
id: i39-prompt
title: "Prompt: IMPROVE-SOCIETY I39 — the resident request form + the admin managed-accounts queue"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i37-prompt.md
lane: improve-society
updated: 2026-12-13
landed: 8c56db38
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I39** — the resident "Request a managed account for
> someone" form (name + consent attestation) + the `/admin/managed-accounts`
> queue (approve with narrowable scope checkboxes, decline, list helpers +
> renewal dates); keys. **Done when:** request → approve end to end. **Who is
> it for:** the next coding agent (fresh context). **When to read the rest:**
> when starting I39 — I33 landed at `46fb267d` (`ManagedAccountRequest` + the
> `IManagedAccountService` Request/Approve/Decline lane), I32 landed at
> `3697735f` (the guardian child-shape lane), and **I51 landed at `e2f10521`**
> (the SEC review of the cluster — it verified the Core seams this unit wires
> to the Web); read ADR 0308 D2/D3 first.

# Fresh-context prompt: IMPROVE-SOCIETY I39

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](../plan-improve-society.md) is merged;
**ADR 0308 landed at `6c1d4fa7`**, **I31 landed at `db3ce851`**, **I33 landed
at `46fb267d`** (the `ManagedAccountRequest` doc + the
`IManagedAccountService.RequestAsync` / `ApproveAsync` / `DeclineAsync` lane),
**I34 landed at `f5fa84a1`**, **I35 landed at `b199cc4c`**, **I36 landed at
`f9f03464`**, **I32 landed at `3697735f`** (the guardian "add a child without
email" lane), and the cluster's SEC review **I51 landed at `e2f10521`** (the
review verified the Core seams below — no finding required an in-lane fix, so
the state it describes stands). The next unit is **I39**:

> **I39** — Resident form "Request a managed account for someone" (name,
> consent attestation) + `/admin/managed-accounts` queue (approve with
> narrowable scope checkboxes, decline, list helpers + renewal dates); keys.
> **Done when:** request → approve end to end.

Current state you are building on:

- **The Core lane exists (I33):** `IManagedAccountService`
  (`src/Kumunita.Core/UserInfo/IManagedAccountService.cs`):
  `RequestAsync(requesterId, displayName, consentAttested)` lands a Pending
  `ManagedAccountRequest` row + one `managed-account.request` audit row;
  `ApproveAsync(id, adminId, scope)` creates the managed account + the
  preset-scoped helper grant (scope = the preset narrowed by the approver's
  lever via `HelperScope.Narrow`) and flips the row to Approved;
  `DeclineAsync(id, adminId)` flips it to Declined. A resolved row is an
  invalid transition; a re-request resets it to Pending. The standing check
  (who may approve) lives with the caller — the seam takes the admin id.
- **The helper vocabulary exists (I34):** `HelperScope.Preset` + `Never`;
  `Narrow()` removes only.
- **The child-shape creation lane exists (I32):**
  `IManagedAccountService.CreateManagedChildAsync(guardianId, displayName)` —
  the guardian creates the managed account + the helper grant + the guardian
  link. This unit is the **adult-request shape** (the resident form + the admin
  queue), NOT the guardian child shape.

## Rules

- **Two surfaces, one Core lane:** the resident request form (the name + the
  consent attestation checkbox — the `AddChildForm.GuardianConsent` precedent:
  a bare `[Required]` on a bool accepts `false`, so the controller checks it
  explicitly) and the `/admin/managed-accounts` admin queue (the
  `Views/AdminGuests/Index.cshtml` admin list shape — the plan's named read
  first). The request form is the resident's action (their subject id is the
  `requesterId` — minted from the signed-in principal, never a form field);
  the approve/decline actions record the acting GlobalAdmin's id.
- **Approve carries the narrowable scope checkboxes:** the admin queue's
  approve action posts the scope the approver narrows (the `HelperScope.Narrow`
  removes-only lever) — a scope the closed helper vocabulary cannot express is
  rejected by the grant seam (`CreateGrantAsync` throws `ArgumentException`;
  the controller maps it to the form's error surface, never a 500).
- **Keys:** every new UI string goes through the closed key registry
  (`src/Kumunita.Core/Localization/Keys/{en,de,fr,da}/<surface>.json` + the
  `KwLRegistryConsistencyTests` / parity pins auto-extend). Follow the
  `guardian.*` surface's shape; pick the surface's first dot-segment deliberately.
- **Standing:** the admin queue is GlobalAdmin-only (the existing admin
  authorization shape — check how `AdminGuestsController` / the admin hub gate
  and mirror it). The request form is for any signed-in resident (the request
  is their action; the standing check is the admin's, on the approve lane).
- Additive only: no existing seam's meaning changes; their tests stay green.
- House comment rule (what/when/throws + ADR number): cite ADR 0308, never
  unit codes like `I39` in code comments (the lane-code ratchet —
  `tools/devx/devx-check.ps1`; write "invariant C-3" not `C3`, and cite the
  ADR number, not a raw lane code).

## Gates before you commit

1. `pwsh tools/check.ps1 -Fast` — the red set must be identical to
   baseline (`git stash -u` + re-run; do not assume counts). The `web` /
   `docs` / `code` steps carry pre-existing reds; the `devx` code-map step
   goes stale whenever the context list changes — regenerate with
   `pwsh tools/devx/code-map.ps1` if it fails on your diff.
2. The new tests pass under the assembly fixture (mirror the
   `ManagedAccountRequestLaneTests` two-store boot for the Core seam if a test
   crosses EF + Marten; the Web controller tests mirror the
   `GuardianRemoveMyselfSteeringTests` / `AdminGuestsControllerTests` harness
   shape).
3. `python3 tools/society/society-measure.py --check` → exit 0;
   `python3 tools/ux/ux-measure.py --check` → exit 0.

## Commit

One commit, house style (em dash, lane reference):

    feat(web): resident managed-account request form + /admin/managed-accounts approve queue (IMPROVE-SOCIETY I39)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note which ADR 0308 decisions the lane
implements (D2 the request → approve state machine) and what stays out of scope
(the helper-renewal notification — I40; the `ActedById` write lanes — I41–I43).

After the commit: stamp this file's front matter with `landed: <hash>`.
The following units are **I40** (the notifications: `managed.request` →
GlobalAdmins, `managed.decided` → requester, `helper.renewal` 30 days before
`To`; depends on I33/I35) and **I41** (the `ActedById` write lanes, batch 1;
depends on I36) — write the next prompt brief.