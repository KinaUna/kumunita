---
id: start-improve-society-g-prompt
title: "Prompt: IMPROVE-SOCIETY round 3 — start the editor seam (G07a)"
tier: living
kind: plan
status: proposed
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society-g.md
  - docs/archive/lanes/improve-society/plan-improve-society-fix.md
  - docs/archive/lanes/improve-society/improve-society-handoff-notes.md
  - docs/adr/0308-managed-accounts-and-helpers.md
lane: improve-society
updated: 2026-12-22
---

> **Abstract:** copy-ready prompt for the first clean-slate agent of
> IMPROVE-SOCIETY round 3. The round-2 verification found every
> round-1 finding fixed, plus three seam gaps; GD1 (decided 2026-12-22)
> sets the rule: a helper acting as the managed person may edit and
> delete what was written as that person, within the grant's scope.
> This prompt implements **G07a only** — the editor seam and the ADR
> amendment — and stops. Later units (G07b and on) are separate
> clean-slate prompts, one per unit. **Who is it for:** the agent that
> starts round 3. **When to read the rest:** the whole file is short —
> read it, then only the "Read first" list below.

# Start IMPROVE-SOCIETY round 3 — G07a

You are working in the Kumunita repository (`.NET 10`; Marten +
Wolverine; server-rendered Razor). Start from `development` and
**note the commit you start from** in the commit body; the round is
measured from `19b31b0f`.

The plan is
[`plan-improve-society-g.md`](plan-improve-society-g.md). The Decisions
table (GD1–GD5) and the Rules section are binding; this prompt
implements **G07a only**. If G07a needs a change beyond its scope
(the seam + tests + ADR), stop and ask; do not improvise a later unit.

## Read first (only these, plus the plan's Rules)

- `src/Kumunita.Core/Authorization/ActingAuthorship.cs` and `IActingAuthorship.cs` — the seam you extend.
- `src/Kumunita.Core/Identity/UserInfoService.cs`, `CanActForAsync` (~lines 200–270) — the existing acting/scope/audit-row shape you mirror.
- `tests/Kumunita.Core.Tests/.../ActingAuthorshipTests.cs` — the test file you extend.
- [`docs/adr/0308-managed-accounts-and-helpers.md`](../adr/0308-managed-accounts-and-helpers.md) — the ADR you amend.
- The plan's G07a row and GD1/GD2 rows.

## The unit — G07a: editor seam + ADR (GD1, GD2)

Add `ResolveEditorAsync(actorId, actionId, targetId)` to
`IActingAuthorship`/`ActingAuthorship`:

- **Not acting** → returns the actor unchanged (no audit row needed —
  nothing delegated happened).
- **Acting and in scope** → returns the **managed account** and writes
  an **Allow** audit row: `delegation.edit`, actor = helper, effective
  principal = managed account, target = the item id.
- **Acting and out of scope** → throws, leaving the `CanActForAsync`
  refusal row as the only row (do not double-log).

Then:

- **Delete `IsAuthorAsync` or redefine it** to call the new seam — no
  plain-identity copy of the comparison left behind (grep proves it).
- **Amend ADR 0308** with GD1 and GD2 (status: GD1 decided, GD2
  proposed-follows-GD1), including the "unticking the action removes
  the right to change items with it" consequence.

**Tests (write first, see them failing, then make them pass):**

1. Not acting → `ResolveEditorAsync` returns the actor.
2. Acting in scope → returns the managed account **and** an Allow
   audit row with both ids and the target.
3. Acting out of scope → throws, and exactly one Deny row exists.

## Rules (from the plan — non-negotiable)

- One commit, ≤ ~5 files plus tests.
- The test crosses the seam it fixes, written first and seen failing.
- Gates unchanged: `pwsh tools/check.ps1 -Fast` green before you call
  it done. If a red appears, prove it pre-existing on `19b31b0f`
  (record the first-red commit) before claiming it.
- The author-only comparisons in later lanes must stay **inline** —
  G07a does not touch lanes, but do not introduce any helper that
  hides a decision from the method body (decision-free-read gate).
- A `// TODO ❓` is asked, not decided.

**Commit message shape:** `feat(authorization): G07a editor seam — ResolveEditorAsync with audit rows (GD1/GD2)`

## Stop and report

When G07a is done: report what changed, the test results (the three
seam tests), the gate results, the commit hash, and any open
questions. **Do not start G07b or any later unit** — each is its own
clean-slate prompt.
