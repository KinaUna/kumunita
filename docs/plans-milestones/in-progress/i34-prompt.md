---
id: i34-prompt
title: "Prompt: IMPROVE-SOCIETY I34 — HelperScope.Preset + Never"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i31-prompt.md
lane: improve-society
updated: 2026-12-09
landed: f5fa84a1
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I34** — the Core `HelperScope.Preset` (closed
> action-id list) + `HelperScope.Never` pinned by a test; `Narrow()`
> only removes. **Done when:** a test fails if a Never id enters the
> preset. **Who is it for:** the next coding agent (fresh context).
> **When to read the rest:** when starting I34 — I31 landed at
> `db3ce851` (the `Profile.IsManaged` + `RegisterManagedAccountAsync`
> Core seam); read ADR 0308 D3 first, it pins the preset/Narrow shape.

# Fresh-context prompt: IMPROVE-SOCIETY I34

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](../plan-improve-society.md) is merged;
**ADR 0308 landed at `6c1d4fa7`** (the helper-core decisions D1–D4, D8,
D9), **I31 landed at `db3ce851`** (the `Profile.IsManaged` +
`RegisterManagedAccountAsync` Core seam). The next unit is **I34**:

> **I34** — Core: `HelperScope.Preset` (closed action-id list) +
> `HelperScope.Never` pinned by a test (account, grant, export, delete,
> vote); `Narrow()` only removes. **Read first:**
> `Authorization/AccessAction.cs`, `UserInfo/Group.cs` (`DelegationGrant`),
> ADR 0308 D3. **Depends:** none beyond I31 (which is landed). **Done
> when:** a test fails if a Never id enters the preset.

Current state you are building on:

- **`HelperScope` does not exist.** The delegation machinery today is the
  pre-existing, always-on, first-grant-only `DelegationGrant`
  (`UserInfo/Group.cs:87` — `OwnerId`, `DelegateId`, `Scope` (action ids),
  `From`, `To`, `RevokedBy`, `IsActiveAt`). Its `Scope` is a
  `IReadOnlyList<string>` of **action ids** (`AccessAction.Id` —
  `Authorization/AccessAction.cs`); `AuthorizationService.DecideGroupAsync`
  (`:171`) and the actor-context resolution (`:576`) already gate on
  `grant.Scope.Contains(action.Id)`. I34 adds the **fixed "helper"
  preset** + the **Never** set + the `Narrow()` (removes-only) rule on
  top of that shape.
- **ADR 0308 D3 pins the preset:** read, RSVP, post/reply/comment/react,
  messages, inventory check-out. **Never** (pinned by test — an action id
  in this set may never enter the preset): **account management, grant
  changes, export, delete, voting** (scale B). A helper cannot manage the
  account it acts for, cannot change its own standing, cannot export or
  delete its data, and cannot vote on community decisions.
- **`Narrow()` removes only** (never adds) — the D3 rule: the approver
  narrows the preset; it never widens it. This is the I35 `NarrowGrantAsync`
  precondition (I35 is the grant write seams; I34 is the scope vocabulary
  they write against).
- The action-id vocabulary today is tiny (`read`, `moderate` — the
  `AccessAction` record). The helper preset names **action ids that do not
  exist yet** (RSVP, post, reply, comment, react, messages, inventory
  check-out, account-management, grant-changes, export, delete, voting).
  I34 introduces the **closed** `HelperScope` vocabulary (the preset +
  Never + the action ids the preset references); whether those ids become
  first-class `AccessAction` constants is an I34 design call — prefer a
  closed set (a `static readonly IReadOnlyList<string>` / a small enum or
  record) over free strings, and keep the action ids the authorization
  seam (`AuthorizationService`) will eventually read. Do NOT widen into
  the authorization resolution itself (that is I36).

## Rules

- **Core-only seam:** the `HelperScope` vocabulary (preset + Never + the
  action ids), the `Narrow()` (removes-only) rule, and the pinning test.
  No Web surface, no grant write seams (I35), no authorization resolution
  change (I36), no views, no keys. ≤ ~5 files + the test file(s).
- **`Narrow()` removes only** — never adds. The test pins it: narrowing
  the preset with an id NOT in the preset is a no-op (or throws — your
  call, but it must not ADD); narrowing with an id IN the preset removes
  it; the result is always a subset of the preset.
- **The Never set is pinned by test:** an action id in `HelperScope.Never`
  may never enter `HelperScope.Preset` (the D3 rule). The test asserts the
  preset ∩ Never = ∅, and that a Never id cannot be added to a narrowed
  scope.
- Additive only: no existing row's meaning changes. The `HelperScope`
  vocabulary is new; the `DelegationGrant.Scope` field is untouched (the
  preset is what a helper grant's Scope is seeded from — I35 seeds it).
- House comment rule (what/when/throws + ADR number): the new vocabulary
  carries ADR 0308 in its comments. No unit codes in code comments (the
  lane-code ratchet — `tools/devx/devx-check.ps1` rule 13 counts raw unit
  codes in src/tests comments; cite the ADR number, not `I34`).

## Gates before you commit

1. `pwsh tools/check.ps1 -Fast` — the red set must be identical to
   baseline (`git stash -u` + re-run; do not assume counts). The known
   reds are carried, not fixed here. Note: the `devx` step's
   `lane-codes-ratchet` is a **count gate** (12231) — do NOT add a raw
   unit code (`I34`, `I35`, `I51`) to a src/tests comment; cite the ADR
   number instead (the I31 commit hit this — the fix is to rephrase the
   comment, not raise the baseline).
2. The new Core test passes under the assembly fixture (ADR 0307 D2 —
   `[assembly: AssemblyFixture(typeof(PostgresFixture))]` shape; mirror
   the existing Identity service tests in
   `tests/Kumunita.Core.Tests/`).
3. `python3 tools/society/society-measure.py --check` → exit 0;
   `python3 tools/ux/ux-measure.py --check` → exit 0. Note: the society
   gate tracks `managed_account_path` (now **true**, in `expect` — I31
   landed it); I34 does not change it. `delegation_surface` (I35/I36) is
   still false — do not touch it.

## Commit

One commit, house style (em dash, lane reference):

    feat(core): HelperScope preset + Never — the closed helper action-id vocabulary (IMPROVE-SOCIETY I34)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note in the body which ADR 0308 D3
decisions the vocabulary implements and what stays out of scope (I35
grant write seams, I36 authorization resolution).

After the commit: stamp this file's front matter with `landed: <hash>`.
The following units are **I35** (grant write seams) and **I33**
(`ManagedAccountRequest` + approve) — I32 depends on I31, I34, I35, so
write the I35 prompt brief next (it has no Core dependency beyond this
unit).