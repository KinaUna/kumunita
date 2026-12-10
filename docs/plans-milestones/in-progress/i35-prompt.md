---
id: i35-prompt
title: "Prompt: IMPROVE-SOCIETY I35 — grant write seams (Create/Narrow/Renew/Revoke)"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i34-prompt.md
lane: improve-society
updated: 2026-12-10
landed: b199cc4c
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I35** — the Core `DelegationGrant` write seams:
> `CreateGrantAsync` / `NarrowGrantAsync` / `RenewGrantAsync` /
> `RevokeGrantAsync` (owner, approver or GlobalAdmin), `To` default
> +12 months, one audit row each. **Done when:** tests per seam incl.
> revoke keeps the row. **Who is it for:** the next coding agent
> (fresh context). **When to read the rest:** when starting I35 — I34
> landed at `f5fa84a1` (the `HelperScope` closed vocabulary); read ADR
> 0308 D3 first, it pins the preset/Narrow shape this unit writes against.

# Fresh-context prompt: IMPROVE-SOCIETY I35

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](../plan-improve-society.md) is merged;
**ADR 0308 landed at `6c1d4fa7`**, **I31 landed at `db3ce851`** (the
`Profile.IsManaged` + `RegisterManagedAccountAsync` Core seam), **I34
landed at `f5fa84a1`** (the `HelperScope` closed vocabulary: `Preset`,
`Never`, `Narrow()` removes-only, `IsKnownAction`). The next unit is
**I35**:

> **I35** — Core grant write seams: `CreateGrantAsync` /
> `NarrowGrantAsync` / `RenewGrantAsync` / `RevokeGrantAsync` (owner,
> approver or GlobalAdmin), `To` default +12 months; one audit row each;
> tests. **Read first:** `UserInfo/Group.cs:87` (`DelegationGrant`),
> `UserInfo/IUserInfoService.cs:76-82` (the pre-existing
> `GrantDelegationAsync` / `RevokeDelegationAsync`),
> `UserInfo/UserInfoService.cs:356-420` (their impls + audit shape),
> `UserInfo/HelperScope.cs`, ADR 0308 D3. **Depends:** I34 (landed).
> **Done when:** tests per seam incl. revoke keeps the row.

Current state you are building on:

- **`HelperScope` now exists** (`src/Kumunita.Core/UserInfo/HelperScope.cs`
  — I34): `Preset` (the eight helper action ids: read, rsvp, post,
  reply, comment, react, message, inventory.checkout), `Never` (the five:
  account.manage, grant.change, export, delete, vote), `Narrow(ids)`
  (removes only), `IsKnownAction(id)` (the closed-vocabulary admission
  test). These are the vocabulary your write seams write against.
- **The pre-existing grant surface is first-grant-only, always on, and
  has no narrowing/renewal:** `IUserInfoService` exposes
  `GetActiveGrantAsync(delegateId)` (`:37`),
  `GrantDelegationAsync(ownerId, delegateId, scope, from, to)` (`:76`)
  and `RevokeDelegationAsync(grantId, revokedBy)` (`:82`); the impls are
  in `UserInfoService.cs` (`:117`, `:356`, `:394`) — one session per
  call, an `AccessAudit` row each (`Action = "delegation.grant"` /
  `"delegation.revoke"`, `Via` derived owner/admin, `TargetKind =
  "delegation_grant"`). **Do not break these signatures** — the Web and
  authorization paths already call them; the plan's four named seams are
  additions alongside (the ADR 0006-E compatible-addition idiom this
  file uses, see the placeholder comments at
  `IUserInfoService.cs:85-110`).
- **ADR 0308 D3 pins the write shape:** the helper's standing is a
  `DelegationGrant` (owner = the managed account, delegate = the helper)
  with the **fixed preset** scope, **narrowable only** (`Narrow()`
  removes; never adds — I34 pinned it); `To` = **+12 months, renewable**.
  Revoke **keeps the row** (the `RevokedBy` precedent — the grant is
  closed, not erased). One audit row per seam.
- **The authorization resolution does NOT read the new seams yet** — that
  is I36 (`GetActiveGrantAsync(delegateId, actingAsOwnerId)` + the
  scoped `IActingAsContext`). I35 writes the rows; the read path keeps
  behaving exactly as today.

## Rules

- **Core-only seam:** the four write seams on `IUserInfoService` +
  `UserInfoService`, and tests. No Web surface (I37/I38), no
  authorization resolution change (I36), no views, no keys, no
  notifications (the renewal tick is I40). ≤ ~4 files + the test
  file(s).
- **`CreateGrantAsync`:** seeds a helper grant's `Scope` from
  `HelperScope.Preset` (not free strings — the vocabulary is closed;
  reject a scope the vocabulary cannot express via
  `HelperScope.IsKnownAction`), `To` defaults to `From + 12 months`,
  one audit row (the `delegation.grant` shape the pre-existing
  `GrantDelegationAsync` already writes — mirror its audit fields).
- **`NarrowGrantAsync`:** removes only. The narrowed scope must stay a
  subset of the preset (use `HelperScope.Narrow` — never widen; a Never
  id cannot enter, pinned by I34's test, but do not reintroduce free
  strings here). One audit row per narrowing.
- **`RevokeGrantAsync`:** the grant row is **kept** (history — the
  `RevokedBy` precedent, ADR 0308 D3); sets `RevokedBy`, appends one
  audit row. Idempotent-or-explicit: a second revoke of a revoked grant
  is either a no-op or throws — your call, but a test pins whichever you
  choose (the pre-existing `RevokeDelegationAsync` behavior is the
  precedent to follow; read it).
- **`RenewGrantAsync`:** pushes `To` out by another 12 months from the
  current `To` (or from now when `To` is null/open-ended — your call,
  test pins it); one audit row. Renewal is deliberate (ADR 0308 D3:
  "renewal is deliberate, not silent") — the *notification* is I40, not
  this unit.
- **Actor standing:** the plan names the actors as owner, approver or
  GlobalAdmin. The Core seam takes the actor id as a parameter and
  records it in the audit row (`ActorId`); the standing *check* (who may
  narrow/revoke which grant) lives with the callers until the acting-as
  resolution (I36/I37) — do not invent an authorization policy here, but
  do not leave the audit row without an actor.
- Additive only: no existing row's meaning changes; the pre-existing
  `GrantDelegationAsync` / `RevokeDelegationAsync` keep working
  unchanged (their tests stay green).
- House comment rule (what/when/throws + ADR number): the new seams
  carry ADR 0308 in their comments. No unit codes in code comments (the
  lane-code ratchet — `tools/devx/devx-check.ps1` rule 13 counts raw
  unit codes in src/tests comments against a shrink-only floor of
  12231; cite the ADR number, not `I35` — the I31 commit hit this).

## Gates before you commit

1. `pwsh tools/check.ps1 -Fast` — the red set must be identical to
   baseline (`git stash -u` + re-run; do not assume counts). The known
   reds are carried, not fixed here.
2. The new Core tests pass under the assembly fixture (ADR 0307 D2 —
   `[assembly: AssemblyFixture(typeof(PostgresFixture))]` shape; mirror
   the existing UserInfo service tests in
   `tests/Kumunita.Core.Tests/UserInfo/` — e.g. the grant/revoke seam
   tests if any exist, else the `GuardianTimeLimitEvaluatorTests` /
   service-test shape).
3. `python3 tools/society/society-measure.py --check` → exit 0;
   `python3 tools/ux/ux-measure.py --check` → exit 0. Note: the society
   gate tracks `delegation_surface` — its truth function
   (`tools/society/society-measure.py:233`) greps
   `src/Kumunita.Core/IUserInfoService.cs` for **`CreateGrantAsync` AND
   `RevokeGrantAsync`** (note the path is `IUserInfoService.cs` at the
   Core root, while the interface actually lives in `UserInfo/` — the
   truth function returns false today and stays false; **do not touch
   the measure script** — flipping `delegation_surface` is a gate change,
   confirm with Per or leave it as-is for this unit; the prompt's done
   criterion is the tests, not the measure).

## Commit

One commit, house style (em dash, lane reference):

    feat(core): DelegationGrant write seams — Create/Narrow/Renew/RevokeGrantAsync, To +12 months (IMPROVE-SOCIETY I35)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note in the body which ADR 0308 D3
decisions the seams implement and what stays out of scope (I36
authorization resolution, I37 Web surface, I40 renewal notification).

After the commit: stamp this file's front matter with `landed: <hash>`.
The following units are **I33** (`ManagedAccountRequest` + approve —
depends on I31, I35) and **I36** (the acting-as grant resolution) — I32
depends on I31, I34, I35, so write the I33 prompt brief next (it is now
unblocked: I31 + I35 landed).