---
id: i31-prompt
title: "Prompt: IMPROVE-SOCIETY I31 — Profile.IsManaged + RegisterManagedAccountAsync"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i30-prompt.md
lane: improve-society
updated: 2026-12-09
landed: db3ce851
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I31** — the Core seam for managed accounts:
> `Profile.IsManaged` + `RegisterManagedAccountAsync(displayName,
> createdById)`: no password, cannot sign in (explicit guard in the
> sign-in lane), never mailed. **Done when:** tests green (created,
> sign-in refused, no mail staged). **Who is it for:** the next coding
> agent (fresh context). **When to read the rest:** when starting I31 —
> ADR 0308 landed at `6c1d4fa7`; read it first, it pins the account shape
> this unit implements.

# Fresh-context prompt: IMPROVE-SOCIETY I31

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](../plan-improve-society.md) is merged; the
helper-core decisions are recorded in **ADR 0308** (I30 landed at
`6c1d4fa7`) — read it before anything else. The next unit is **I31**:

> **I31** — Core: `Profile.IsManaged` + `RegisterManagedAccountAsync(displayName, createdById)` —
> no password, cannot sign in (explicit guard in the sign-in lane), never
> mailed. **Read first:** `IdentityService.cs:220-300` (`RegisterCoreAsync`),
> `User.cs`, ADR 0308. **Depends:** I30 (landed). **Done when:** tests:
> created, sign-in refused, no mail staged.

Current state you are building on:

- **`Profile.IsManaged` does not exist.** `src/Kumunita.Core/UserInfo/Profile.cs`
  carries `Verified`, `Blocked`, `IsGuest` (M19/ADR 0120 — the precedent
  flag shape: additive bool, false default, no migration, evaluated at the
  Identity↔cookie seam exactly as `Verified` is). `IsManaged` is the same
  additive shape (ADR 0004 §B.1 — the M1 `Admin`, ADR 0013 `Group`, ADR
  0028 `AccessVia.Guardian` precedent: value/field addition, never a
  renumbering, no stored row's meaning changes).
- **`RegisterCoreAsync`** (`src/Kumunita.Core/Identity/IdentityService.cs:238`)
  is the shared body of `RegisterAsync` (self-serve, password set) and
  `RegisterChildAccountAsync` (ADR 0146, password-less, verify link sets
  it). The managed lane is a **third caller** — but NOT the verify lane:
  a managed account has **no verify email at all** (ADR 0308 D1: never
  mailed). The `mailer.StageAsync` call inside `RegisterCoreAsync` must
  NOT run for it; the token store must not either (no sign-in ⇒ no verify).
- **The sign-in lane needs an explicit guard** — an `IsManaged` account
  cannot sign in even with a password (the guard is a test, not a hope).
  Find the sign-in / password sign-in seam in `IdentityService` / the
  Web `AccountController` and refuse managed accounts there.
- **`// TODO ❓` (plan, I31 card):** Identity's
  `RequireUniqueEmail` (`src/Kumunita.Web/Program.cs:597`) needs an
  email. Two options the plan leaves open: a synthetic
  `managed+{id}@kumunita.invalid` (RFC 2606 reserved domain, suppressed
  from every mail path) or relaxing the validator for managed users. The
  plan says ask Per when you reach it — but per AGENTS.md don't-pause,
  prefer the synthetic-email option if it doesn't fight the code (the
  `.invalid` TLD can never resolve; the mailer never stages for it by
  construction) and record the choice as a `// TODO ❓` comment for the
  SEC review (I51). Do not re-open the decision in a doc.

## Rules

- **Core-only seam:** `Profile.cs` (the flag + its doc comment),
  `IIdentityService.cs` + `IdentityService` (the new
  `RegisterManagedAccountAsync`), the sign-in guard, and tests. No Web
  surface (I32/I33), no grant seam (I34/I35), no views, no keys. ≤ ~5
  files + the test file(s).
- The managed account is a real Identity user + real `Profile` (the
  ADR 0120 guest-account precedent — real documents, real authorization
  seams; the flag shapes behavior, it does not bypass it).
- **Never mailed:** no verify email, no outbox row for the managed lane.
  A test pins that no email is staged.
- **Sign-in refused:** an explicit guard + a test (create managed, attempt
  sign-in, assert refusal).
- Additive only: no existing row's meaning changes; `IsManaged=false`
  default means every existing account is unmanaged (the guest-flag
  precedent). The `[DataClass]` row on `Profile` may need a note if the
  SecGate test (`tests/Kumunita.Web.Tests/SecGate/`) keys on fields —
  read it first.
- House comment rule (what/when/throws + ADR number): the new flag and
  method carry ADR 0308 in their comments. No unit codes.

## Gates before you commit

1. `pwsh tools/check.ps1 -Fast` — the red set must be identical to
   baseline (`git stash -u` + re-run; do not assume counts). The known
   reds are carried, not fixed here.
2. The new Core tests pass under the assembly fixture (ADR 0307 D2 —
   `[assembly: AssemblyFixture(typeof(PostgresFixture))]` shape; mirror
   the existing Identity service tests in
   `tests/Kumunita.Core.Tests/`).
3. `python3 tools/society/society-measure.py --check` → exit 0;
   `python3 tools/ux/ux-measure.py --check` → exit 0. Note: the society
   gate tracks `managed_account_path` (currently **false**) — if I31's
   seam makes it true, that is the intended direction; check the gate's
   expect list does not pin it false.

## Commit

One commit, house style (em dash, lane reference):

    feat(core): managed-account Core seam — Profile.IsManaged + RegisterManagedAccountAsync (IMPROVE-SOCIETY I31)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note in the body which ADR 0308 decisions
the seam implements (D1's shape) and what stays out of scope (I32–I43).

After the commit: stamp this file's front matter with `landed: <hash>`.
The following units are **I34** (`HelperScope.Preset` + `Never`) and
**I35** (grant write seams) — I32 depends on I31, I34, I35, so write
the I34 prompt brief next (it has no Core dependency beyond this unit).
