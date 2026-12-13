---
id: i50-prompt
title: "Prompt: IMPROVE-SOCIETY I50 — the privacy lane for ManagedAccountRequest: [DataClass] + erasure block + export scope"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i49-prompt.md
lane: improve-society
updated: 2026-12-13
landed: 3c9f0b47
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I50** — the GDPR-rights posture for the
> `ManagedAccountRequest` doc: `[DataClass]`, the erasure block
> (`ResidentContentEraser` / `ResidentThreadPseudonymizer` /
> `ResidentAccountRowsEraser` — exactly one of the three, the SecGate
> `ErasureHandledTypes` pin), and the portability export scope. **Done
> when:** the type carries the decorator, the erasure block lands in
> exactly one eraser, the export scope covers it, tests pin all three, and
> the SecGate erasure-handlers test passes.
> **Who is it for:** the next coding agent (fresh context).
> **When to read the rest:** when starting I50 — I49 landed at `5b1c10df`
> (the Web upgrade form); the `ManagedAccountRequest` doc landed at I33
> (`46fb267d`). **Dependency watch:** the erasure-block choice (which of
> the three erasers owns the type) is a per-type decision — read the
> SecGate `ErasureHandledTypes` test's current membership list before
> choosing; the type is a *request* row (a resolution record), not resident
> content, so the account-rows eraser is the likely owner — verify against
> the test's existing entries, do not assume.

# Fresh-context prompt: IMPROVE-SOCIETY I50

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](../plan-improve-society.md) is merged. Landed so
far: **ADR 0308** at `6c1d4fa7`, the helper core **I31–I38** (`db3ce851` …
`0b70da33`), **I41–I43** (`b7f9c260` / `8cb7e890` / `64fba44b`), **I44–I46**
(the `_Byline` batches), **I48** at `39279fff` (the Core upgrade lane), and
**I49** at `5b1c10df` (the Web upgrade form: the guardian child page's
upgrade section routes through `IIdentityService.AttachEmailAsync`; the
admin-queue half is blocked on the I39 view, which has NOT landed — the
guardian-page half is end to end). The next unit is **I50**:

> **I50** — Privacy: `[DataClass]` + erasure block + export scope for
> `ManagedAccountRequest`; the GDPR-rights posture. **Done when:** the type
> carries the decorator, the erasure block lands in exactly one eraser, the
> export scope covers it, tests pin all three, and the SecGate
> erasure-handlers test passes.

## The I50 surfaces (read each before writing)

- **The doc:** `src/Kumunita.Core/UserInfo/ManagedAccountRequest.cs` — the
  I33 request row (`[DataClass]` per ADR 0298 / the IMPROVE-SEC posture).
  It carries a `RequesterId` (a subject id) + a display name + a consent
  attestation + the resolution stamps. It is **not** audience-bearing
  content (it is a resolution record), but it IS personal data (a subject
  id + a name) — the GDPR-rights posture applies.
- **The `[DataClass]` decorator:** a new registered doc type carries
  `[DataClass]` (ADR 0298, the IMPROVE-SEC lane). Verify the type already
  carries it (I33 may have landed it); if not, add it.
- **The erasure block:** exactly ONE of the three erasers owns the type —
  the SecGate `ErasureHandledTypes` test pins "one fact lives in one place"
  (every `[DataClass]` row must be in exactly one of
  `ResidentContentEraser.HandledTypes`,
  `ResidentThreadPseudonymizer.HandledTypes`,
  `ResidentAccountRowsEraser.HandledTypes`). The current membership list is
  the source of truth — read it, then choose the eraser that owns a
  *resolution record* (the account-rows eraser is the likely owner — it
  owns the resolution / state-machine rows; verify, do not assume).
- **The export scope:** the portability export
  (`AdminPortabilityController` / the portability seam) — add the type to
  the export scope so a data-subject export carries their request rows (the
  GDPR art. 15 / 20 posture). Read the existing export-scope shape (the
  `MyPortability` / `AdminPortability` surfaces) and mirror it.

## Rules

- **One eraser, one fact (the SecGate pin).** The type's erasure block
  lands in exactly one of the three erasers — the SecGate
  `ErasureHandledTypes` test fails loud on a type in two erasers or in
  none. Choose by the type's *nature* (a resolution record → the
  account-rows eraser), not by convenience.
- **No new authorization policy.** The erasure / export lanes ride the
  existing eraser + portability seams (the ADR 0308 standing-check posture:
  the seam takes the actor id; the Web surfaces the refusal).
- **House rules:** views never carry an inline `on*` handler or a `<script>`
  block (the SecGate tests); a new flash/localization key follows the
  closed-set translation-key tests; the comment rule — cite ADR 0308 (or
  the relevant ADR), never raw unit codes in code comments (the lane-code
  ratchet — `tools/devx/devx-check.ps1`).

## Gates before you commit

1. `pwsh tools/check.ps1 -Fast` — the red set must be identical to baseline
   (`git stash -u` + re-run; do not assume counts). The `web` / `docs` /
   `code` steps carry pre-existing reds; the `devx` code-map step goes stale
   whenever the context list changes — regenerate with
   `pwsh tools/devx/code-map.ps1` if it fails on your diff.
2. New tests mirror the existing eraser / portability test harness shape.
   Name the test file after the behavior, not a lane code.
3. `python3 tools/society/society-measure.py --check` → exit 0;
   `python3 tools/ux/ux-measure.py --check` → exit 0 (re-base the ux
   baseline with an honest note if the lane legitimately moves a count —
   the I49 precedent).

## Commit

One commit, house style (em dash, lane reference):

    feat(core): ManagedAccountRequest privacy lane — [DataClass] + erasure block + export scope (IMPROVE-SOCIETY I50)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note which ADR 0308 / ADR 0298 decisions the
lane implements and what stays out of scope (I51 the SEC review of I31–I50).

After the commit: stamp this file's front matter with `landed: <hash>`.
The following unit is **I51** (the SEC review of I31–I50) — write the next
prompt brief.