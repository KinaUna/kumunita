---
id: g17-flaky-acting-seam
title: "Prompt — G17, the flaky acting-seam core test"
tier: living
kind: plan
status: proposed
audiences: [developer, agent]
related: [
    "docs/adr/0308-managed-accounts-and-helpers.md",
    "docs/archive/lanes/improve-society/improve-society-handoff-notes.md",
    "docs/philosophy/in-code.md",
    "tools/known-reds.json"
]
lane: improve-society
updated: 2026-12-26
---

> **Abstract:** copy-ready prompt for the next clean-slate agent — G17, the flaky acting-seam core test surfaced at G16 close.
> **Who is it for:** the agent starting the G17 flaky-test-stabilization unit.
> **When to read the rest:** when starting a new session to stabilize the `ActedByIdWriteLaneTests*` family.

# G17 prompt — the flaky acting-seam core test

You are working in the Kumunita repository (`.NET 10`; Marten + Wolverine; server-rendered Razor). Start from `development`; **note the commit you start from** in the commit body (a fresh agent has no other session context). The close doctrine is `docs/philosophy/in-code.md`: *a red must be explained (first-red + owner) or fixed* — never silently rebaselined.

> **Decision caveat.** This is a **stabilization unit**, not a new capability: the goal is to make `core` return to G15's known 7 reds with no `[new]` red, and to leave the acting-seam test family deterministic. If the flake proves unfixable in this scope, the unit's *output* is an honest explanation (root cause, first-red, why it is out of scope) — not a silent add to `tools/known-reds.json`.

## The open item (why this unit exists)

At G16 close (`pwsh tools/check.ps1`), `core` reported **8** reds: G15's 7 known localization/parity reds **plus one `[new]` red**:

```
ActedByIdWriteLaneTestsBatch2.CreateAnnouncementCommentAsync_WhileActing_StoresBothIds
(DisplayName: "CreateAnnouncementCommentAsync: acting comment stores AuthorId=managed
 and ActedById=helper (FD2)")
```

Investigated at G16 and confirmed **flaky, not a regression**:

- Run in isolation **9×**, it failed **once** and passed 8×.
- In **two full-suite runs** it failed (full-suite Postgres load).
- The G16 live re-cold-read proved the acting-seam behaviour **correct** on a running instance (the FD2 pair stores with exactly one `delegation.edit` Allow row).
- It is a **round-3 (G07a-era) test**, not a round-4 file; G16's diff has **zero Core changes**, so G16 did not introduce it.

It is a **named open item**, owned by the **improve-society acting-seam lane** (the `ActedByIdWriteLaneTests*` family). It is **not** in `tools/known-reds.json`.

## Read first (only these, plus whatever they link to)

- `docs/archive/lanes/improve-society/improve-society-handoff-notes.md` — the G16 "Gates at G16 (honestly)" paragraph (the flaky-test description is there).
- `docs/adr/0308-managed-accounts-and-helpers.md` — D4 (the FD2 pair shape), D9 (thin-token invariant); the Round-4 consequences section (the flaky-test line).
- `tests/Kumunita.Core.Tests/Posts/ActedByIdWriteLaneTestsBatch2.cs` — the flaky test (the FD2 acting-comment pair) and the shared harness (`NewSeam`, `NewStore`).
- `tests/Kumunita.Core.Tests/Posts/ActedByIdWriteLaneTests.cs` — the batch-1 sibling (same harness shape; stable by contrast).
- `docs/philosophy/in-code.md` — the close doctrine.
- `tools/known-reds.json` — what is already claimed carried (this test is **not** in it).

## The contract to land (G17)

Make the acting-seam test family **deterministic** — specifically, resolve or root-cause the flake in `ActedByIdWriteLaneTestsBatch2.CreateAnnouncementCommentAsync_WhileActing_StoresBothIds`:

1. **Reproduce under load.** Run the `core` test suite (`dotnet test tests/Kumunita.Core.Tests -c Debug`) multiple times. Confirm the red appears under full-suite Postgres load and (typically) not in isolation. This is the first-red.
2. **Diagnose the root cause.** Likely candidates (investigate, don't assume):
   - Shared `PostgresFixture` under concurrent test-class load — a stale connection, a rolled-back but uncommitted prior test's row, or a timing-sensitive `ApplyAllConfiguredChangesToDatabaseAsync` race.
   - The `NewSeam` / `NewStore` harness in `ActedByIdWriteLaneTestsBatch2` differs subtly from the batch-1 sibling in a way that only manifests under load.
   - An assertion that depends on insertion order or count of Allow rows and is sensitive to concurrent writes from other test classes hitting the same scratch DB.
3. **Fix it** (or document why it cannot be fixed in scope):
   - If it is a fixture/connection issue, fix the fixture or the test's isolation.
   - If it is an assertion-ordering issue, tighten the assertion to be order-independent.
   - If it is genuinely unfixable in scope, record the root cause + first-red in the handoff and name the owner — do **not** add it to `tools/known-reds.json` silently.

## Scope guard

- Do **not** touch `Milestones.cs`, `WhatsNew.cs`, or `WhatsNewTests` — this is not a new capability or milestone.
- Do **not** add the flaky test to `tools/known-reds.json` without an explicit, reasoned ADR or handoff entry naming it and the owner.
- Do **not** change the FD2 pair shape (ADR 0308 D4) or the `IActingAuthorship` seam contract.
- The diff should be confined to the `ActedByIdWriteLaneTests*` family (test harness, assertions, or fixture), and possibly `PostgresFixture` if the root cause is there.

## Done when

- The `core` test suite returns to G15's known 7 reds with **no `[new]` red** (the flaky test passes consistently, or is documented as a named open item with root cause + owner in the handoff).
- `dotnet build Kumunita.slnx -c Debug` — 0 errors.
- The handoff notes (a new "## The G17 unit" section) record: the first-red, the root cause (or why it is out of scope), and the fix (or the decision).
- Commit message: `test(core): stabilize flaky acting-seam test (ADR 0308)`.

No step in this prompt authorizes touching any file outside the acting-seam test family (and `PostgresFixture` if the root cause is there).
