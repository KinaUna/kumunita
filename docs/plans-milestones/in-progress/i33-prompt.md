---
id: i33-prompt
title: "Prompt: IMPROVE-SOCIETY I33 — ManagedAccountRequest doc + approve lane"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i35-prompt.md
lane: improve-society
landed: 46fb267d
updated: 2026-12-10
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I33** — the Core `ManagedAccountRequest` doc
> (`[DataClass]`) + `IManagedAccountService.RequestAsync` /
> `ApproveAsync` / `DeclineAsync`; approve = the I31 managed-account
> creation + the I35 grant in one session; audit rows; tests.
> **Done when:** tests: approve creates account + grant; decline
> creates nothing. **Who is it for:** the next coding agent (fresh
> context). **When to read the rest:** when starting I33 — I31 landed
> at `db3ce851` (`Profile.IsManaged` + `RegisterManagedAccountAsync`),
> I35 landed at `b199cc4c` (the `CreateGrantAsync` / `NarrowGrantAsync`
> / `RenewGrantAsync` / `RevokeGrantAsync` write seams); read ADR 0308
> D2 first, it pins the request → approve shape this unit implements.

# Fresh-context prompt: IMPROVE-SOCIETY I33

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](../plan-improve-society.md) is merged;
**ADR 0308 landed at `6c1d4fa7`** (the managed-account decisions D1–D4,
D8, D9), **I31 landed at `db3ce851`** (the `Profile.IsManaged` +
`RegisterManagedAccountAsync` Core seam), **I35 landed at `b199cc4c`**
(the Core grant write seams: `CreateGrantAsync` / `NarrowGrantAsync` /
`RenewGrantAsync` / `RevokeGrantAsync`, `To` default +12 months, one
audit row each). The next unit is **I33**:

> **I33** — Core: `ManagedAccountRequest` doc (`[DataClass]`) +
> `IManagedAccountService.RequestAsync(requesterId, displayName,
> consentAttested)` / `ApproveAsync(id, adminId, scope)` /
> `DeclineAsync`; approve = I31 + grant to the requester in one
> session; audit rows; tests. **Read first:** `CoreDocTypes.cs` (the GU
> approval lane shape — `CommunityMembershipRequest` + its
> `GuardianService.Approvals.cs` approve/decline impls),
> `Identity/Invitation.cs` (doc style), `Identity/IdentityService.cs`
> (`RegisterManagedAccountAsync`), `UserInfo/HelperScope.cs`, ADR 0308
> D2. **Depends:** I31, I35 (both landed). **Done when:** tests:
> approve creates account + grant; decline creates nothing.

Current state you are building on:

- **`ManagedAccountRequest` does not exist.** ADR 0308 D2 pins the
  shape: a resident requests a managed account for an adult; the
  requester attests consent; a GlobalAdmin approves (approve creates the
  account **and** the grant in one session; both steps audited). For a
  **child**, the guardian lane applies unchanged — ADR 0028/0038, no
  approval needed (I32 reuses the existing guardian link; the guardian
  is the helper). The request row is the pending-approval state; the
  **membership fact** (the managed account + the helper grant) never
  lands on the request document — approve creates them (the
  `CommunityMembershipRequest` precedent: the request is history, the
  live rows are the fact).
- **I31 landed:** `IIdentityService.RegisterManagedAccountAsync(displayName,
  createdById)` (`src/Kumunita.Core/Identity/IdentityService.cs`)
  creates the managed account (no password, `Profile.IsManaged = true`,
  never mailed) and returns a `ThinPrincipal`. The approve lane calls it
  — do not re-implement account creation.
- **I35 landed:** `IUserInfoService` now carries `CreateGrantAsync(ownerId,
  delegateId, actorId, scope?, from?)` (seeds `HelperScope.Preset`, `To`
  = From + 12 months, one `delegation.grant` audit row), `NarrowGrantAsync`,
  `RenewGrantAsync`, `RevokeGrantAsync` (`src/Kumunita.Core/UserInfo/`).
  The approve lane's grant step calls `CreateGrantAsync` (or seeds the
  preset scope directly — your call, test pins it).
- **`HelperScope` exists** (`src/Kumunita.Core/UserInfo/HelperScope.cs`
  — I34): `Preset` (the eight helper action ids), `Never` (the five),
  `Narrow(ids)` (removes only), `IsKnownAction(id)`. The `scope`
  parameter of `ApproveAsync` is the approver's narrowing lever: the
  granted scope is the preset minus the narrowed ids (the ADR 0308 D3
  narrowable-only rule — `HelperScope.Narrow`).
- **The request → approve state machine** mirrors the GU
  community-approval lane (`CommunityMembershipRequest`:
  `Pending → { Approved, Declined }`, a resolved row is an invalid
  transition, re-request resets to Pending — see
  `src/Kumunita.Core/UserInfo/CommunityMembershipRequest.cs` +
  `GuardianService.Approvals.cs`). The `ManagedAccountRequest` row
  carries: requester id, the requested person's display name, the consent
  attestation timestamp, status, resolved-at/by. The `[DataClass]`
  attribute follows the closest neighbor (`CommunityMembershipRequest` /
  `Invitation`: `DataClassKind.AuditModeration`, erasure + export scope
  decided per I50's privacy unit — for now mirror the neighbor).

## Rules

- **Core-only seam:** the `ManagedAccountRequest` doc + the
  `IManagedAccountService` interface + its impl + DI registration +
  `CoreDocTypes` registration + tests. No Web surface (I39), no
  notifications (I40), no views, no keys. ≤ ~5 files + the test file(s).
- **`RequestAsync(requesterId, displayName, consentAttested)`:** creates
  a `Pending` request row (one audit row — the request is the resident's
  action; the audit action verb is yours to choose, mirror the
  `community.membership.request` shape). No account, no grant, no mail
  (the "never mailed" contract, ADR 0308 D1 — the request stages nothing
  outward; the notification is I40).
- **`ApproveAsync(id, adminId, scope)`:** the GlobalAdmin approves —
  creates the managed account (`RegisterManagedAccountAsync`, I31) **and**
  the helper grant (`CreateGrantAsync`, I35 — owner = the managed
  account, delegate = the **requester**, scope = the preset narrowed by
  the approver's `scope` argument via `HelperScope.Narrow`) **in one
  session**; flips the request row to `Approved` (resolved-at/by); audit
  rows for both steps. **The standing check (who may approve) lives with
  the caller** — the Core seam takes the admin id as a parameter and
  records it in the audit row; do not invent an authorization policy here
  (the same posture as the I35 seams).
- **`DeclineAsync(id, adminId)`:** flips the request row to `Declined`
  (resolved-at/by); audit row; **creates no account, no grant** (the
  done-when: decline creates nothing).
- **A resolved row is an invalid transition:** approving or declining an
  already-resolved request throws `InvalidOperationException` (the
  `CommunityMembershipRequest` / `GroupJoinRequest` state-machine
  precedent). A re-request after a resolution resets the row to `Pending`
  (the `GroupInvitation` C-M2b·3 reset shape) — your call whether
  `RequestAsync` reuses the row or mints a new one; test pins it.
- **DI:** register `IManagedAccountService` in the module's
  `DependencyInjection.cs` (the `AddTransient` shape the siblings use)
  and the doc in `CoreDocTypes.Configure` (the `CommunityMembershipRequest`
  shape — business-key unique index if the row is keyed by a pair, else
  the conventional string Id).
- Additive only: no existing row's meaning changes; the pre-existing
  seams keep working (their tests stay green).
- House comment rule (what/when/throws + ADR number): the new doc +
  service carry ADR 0308 in their comments. No unit codes in code
  comments (the lane-code ratchet — `tools/devx/devx-check.ps1` counts
  raw lane/unit codes in src/tests comments against a shrink-only floor;
  cite the ADR number, not `I33`). **Careful:** the ratchet regex also
  matches single letters + digits (e.g. `C3`, `o2`) in comments — the
  I35 commit hit this; do not write bare `C<n>` tokens in new comments
  (write "invariant C-3" or spell it out).

## Gates before you commit

1. `pwsh tools/check.ps1 -Fast` — the red set must be identical to
   baseline (`git stash -u` + re-run; do not assume counts). The known
   reds are carried, not fixed here.
2. The new Core tests pass under the assembly fixture (ADR 0307 D2 —
   `[assembly: AssemblyFixture(typeof(PostgresFixture))]` shape; mirror
   the existing UserInfo service tests in
   `tests/Kumunita.Core.Tests/UserInfo/` — e.g. the
   `ManagedAccountGrantSeamTests` shape — and the
   `tests/Kumunita.Core.Tests/Identity/ManagedAccountTests.cs` two-store
   boot for the approve-lane account creation).
3. `python3 tools/society/society-measure.py --check` → exit 0;
   `python3 tools/ux/ux-measure.py --check` → exit 0.

## Commit

One commit, house style (em dash, lane reference):

    feat(core): ManagedAccountRequest + approve lane — Request/Approve/Decline, account+grant in one session (IMPROVE-SOCIETY I33)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note in the body which ADR 0308 D2
decisions the seam implements and what stays out of scope (I39 Web
surface, I40 notifications, I50 privacy).

After the commit: stamp this file's front matter with `landed: <hash>`.
The following units are **I36** (the acting-as grant resolution —
depends on I35) and **I32** (guardian "add a child without email" —
depends on I31, I34, I35, all landed) — write the I36 prompt brief next.