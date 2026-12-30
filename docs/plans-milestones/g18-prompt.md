---
id: g18-ratchet-debt
title: "Prompt — G18, the code ratchet debt G15 deferred"
tier: living
kind: plan
status: proposed
audiences: [developer, agent]
related: [
    "docs/adr/0308-managed-accounts-and-helpers.md",
    "docs/archive/lanes/improve-society/improve-society-handoff-notes.md",
    "docs/philosophy/in-code.md",
    "tools/known-reds.json",
    "tools/code/code-check.ps1"
]
lane: improve-society
updated: 2026-12-30
---

> **Abstract:** copy-ready prompt for the next clean-slate agent — G18, the code ratchet debt G15 held with `adr:` reasons and deferred to a dedicated cleanup unit.
> **Who is it for:** the agent starting the G18 ratchet-debt cleanup.
> **When to read the rest:** when starting a new session to resolve the two ratchet reds G15 deferred.

# G18 prompt — the two G15 ratchet exceptions, deferred to the dedicated cleanup lane

You are working in the Kumunita repository (`.NET 10`; Marten + Wolverine; server-rendered Razor). Start from `development`; **note the commit you start from** in the commit body. The close doctrine is `docs/philosophy/in-code.md`: *a red must be explained (first-red + owner) or fixed* — never silently rebaselined.

> **Decision caveat.** This is a **cleanup unit**, not a new capability. G15 closed with two ratchet exceptions, each carrying an explicit `adr:` reason (0308) that names this unit as the cleanup owner. The goal is to **resolve both** so the `adr:` reasons can be retired, the baselines can be lowered, and the code / devx gates are clean without an exception. Do not open new functional scope.

## The two deferred debts (why this unit exists)

G15 closed with the code step at **90 violations** (down from 93) and the devx step **passing** (up from 2 failures). Both of those wins were won with an explicit `adr:` exception — not a silent rebaseline:

**1. `SendRemindersAsync` — line/CC ceiling (the `adr:` reason names the cleaner fix).**
`EventReminderService.SendRemindersAsync` (9-param signature, `src/Kumunita.Core/Events/EventReminderService.cs:110`) is **151 lines / CC 41** — over the 80-line / 15-CC ceiling. G15 re-baselined the `code-baseline.json` entry to the correct 9-param signature with an `adr:` reason (0308, the G15 exception) that explicitly names the cleaner fix: **extract the recipient-resolution and per-recipient-staging helpers**. That extraction is what this unit lands.

**2. `lane_code_hits` — cross-lane drift (the `adr:` reason names the scrub owner).**
`devx-baseline.json`'s `lane_code_hits` was raised **12231 → 12240** at G15 with an `adr:` reason (0308, the G15 exception) that names the **dedicated code-cleanup lane** as the scrub owner. The drift (+9 since the DX32 floor of 12231) is cross-lane; the top file carries 168 tokens. The ratchet is shrink-only from 12240. This unit scrubs the drift down and retires the exception.

## Read first (only these, plus whatever they link to)

- `src/Kumunita.Core/Events/EventReminderService.cs` — the `SendRemindersAsync` method (151 lines, CC 41) and its enclosing class. Understand the recipient-resolution and per-recipient-staging logic that G15's `adr:` reason names for extraction.
- `tools/code/code-baseline.json` — the `SendRemindersAsync` baseline entry and its `adr:` reason. This is the entry to lower after the split.
- `tools/devx/devx-baseline.json` → `lane_code_hits` — the 12240 floor and its `adr:` reason. This is the floor to lower after the scrub.
- `tools/devx/devx-check.ps1` and `tools/devx/devx-report.ps1` — how `lane_code_hits` is measured and reported.
- `tools/code/code-check.ps1` — the code ratchet gate (line ceiling, CC ceiling, how baselines are compared).
- `docs/philosophy/in-code.md` — the ratchet rule: the baseline only goes down; raising needs an `adr:` reason.
- The **G15 handoff entries** (`docs/archive/lanes/improve-society/improve-society-handoff-notes.md`, § "G15 item 1" and § "G15 item 3") — the two `adr:` exceptions in full, with the cleaner-fix and scrub-owner language.

## The contract to land (G18)

Resolve both debts so the `adr:` reasons can be retired and the baselines lowered:

**1. Split `SendRemindersAsync`.**
Extract the recipient-resolution and per-recipient-staging logic into private helpers (or a partial file) so the method drops below the 80-line / 15-CC ceiling. Verify: `dotnet build Kumunita.slnx -c Debug` — 0 errors; `EventReminderServiceTests` (10/10) + `EventReminderHandlerTests` (3/3) pass; `code-check` shows `SendRemindersAsync` is no longer over ceiling. Then **lower the `code-baseline.json` entry** to the new (smaller) sizes and **remove the `adr:` reason**.

**2. Scrub `lane_code_hits`.**
Find the lane-code tokens (raw unit codes like `G15`, `C03`, `F18`, `D02` in code comments and string literals) that are pushing the count above the 12231 floor. Replace them with ADR-number citations (the house rule: code comments cite the ADR, not a raw unit code). Run `pwsh tools/devx/devx-report.ps1` to confirm the count has dropped. Then **lower the `devx-baseline.json` `lane_code_hits` floor** to the new (lower) count and **remove the `adr:` reason**.

**3. Retire the `adr:` exceptions.**
For each debt that is fully resolved, remove its `adr:` reason from its baseline file so the ratchet resumes shrink-only from the new, lower value. The `SendRemindersAsync` entry retires cleanly on the split. The `lane_code_hits` floor retires cleanly **only if** the scrub returns it to the DX32 floor — if the cross-lane drift cannot be fully scrubbed in this scope, do not quietly lower the floor and retire the exception; instead record a new, honest `adr:` reason in the handoff with the count and a named owner for the remainder.

## Scope guard

- Do **not** touch `Milestones.cs`, `WhatsNew.cs`, or `WhatsNewTests` — this is a cleanup unit, not a new capability.
- Do **not** change the FD2 pair shape (ADR 0308 D4) or the `IActingAuthorship` seam contract.
- Do **not** add new entries to `tools/known-reds.json`.
- The diff is confined to: `src/Kumunita.Core/Events/EventReminderService.cs` (the split), the files carrying the lane-code tokens (the scrub), `tools/code/code-baseline.json` (lower the entry + retire the `adr:`), and `tools/devx/devx-baseline.json` (lower the floor + retire the `adr:`).

## Done when

- `SendRemindersAsync` is under the 80-line / 15-CC ceiling; `EventReminderServiceTests` + `EventReminderHandlerTests` pass; `code-check` no longer reports it; its `adr:` reason is removed from `code-baseline.json`.
- `lane_code_hits` is scrubbed down and `devx-check` passes; **if** the scrub returns it to the DX32 floor (≤12231), the `adr:` reason is removed from `devx-baseline.json`. **If** the drift is genuinely cross-lane and cannot be fully scrubbed in this scope, record a new, honest `adr:` reason in the handoff (not in `devx-baseline.json`) with the exact count, the scrub that was done, and a named owner for the remainder — per the close doctrine, a red that cannot be fixed is *explained*, not silently rebaselined.
- `dotnet build Kumunita.slnx -c Debug` — 0 errors.
- The handoff notes (a new "## The G18 unit" section) record: the two debts, the split + scrub, the new baseline values, and the commit you started from.
- Commit message: `refactor(core): split SendRemindersAsync + scrub lane-code drift (improve-society G15 debt)`.

No step in this prompt authorizes touching any file outside the two debts' named sources and their baseline entries.
