---
id: i51-prompt
title: "Prompt: IMPROVE-SOCIETY I51 — the SEC review of I31–I50 (the managed-account lane cluster)"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i50-prompt.md
lane: improve-society
updated: 2026-12-13
landed: e2f10521
---

> **Abstract:** copy-ready prompt for a fresh agent running the IMPROVE-SEC
> review over the managed-account lane cluster **I31–I50** — the audit-by-
> default invariant, the thin-token / fat-authorization posture, the
> audience-bearing reads, the PII-in-log-templates rule, and the
> `[DataClass]` / erasure / export coverage, all reviewed against ADR 0308
> + ADR 0298 + `docs/SECURITY.md`. **Done when:** the review is written,
> every finding is either fixed in-lane or recorded as a known-red / a
> follow-up unit, and the security-audit doc reflects the cluster's state.
> **Who is it for:** the next coding agent (fresh context).
> **When to read the rest:** when starting I51 — I50 must have landed first
> (the privacy lane for `ManagedAccountRequest`); read ADR 0308 + ADR 0298
> + `docs/SECURITY.md` + `docs/SECURITY-AUDIT.md` first.

# Fresh-context prompt: IMPROVE-SOCIETY I51

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](../plan-improve-society.md) is merged. The
managed-account lane cluster **I31–I50** has landed (the helper core
I31–I38, the upgrade lane I48 at `39279fff`, the Web upgrade form I49 at
`5b1c10df`, the privacy lane I50). The next unit is **I51**:

> **I51** — The SEC review of I31–I50. **Done when:** the review is
> written, every finding is either fixed in-lane or recorded as a known-red
> / a follow-up unit, and the security-audit doc reflects the cluster's
> state.

## The I51 scope (read each before writing)

- **The cluster under review:** every file the I31–I50 lanes touched —
  the managed-account docs (`ManagedAccountRequest`, the `IsManaged`
  `Profile` flag), the identity seams (`RegisterManagedAccountAsync`,
  `AttachEmailAsync`, the verify-completion lane, the sign-in guard), the
  grant seams (`CreateGrantAsync` / `NarrowGrantAsync` / `RenewGrantAsync`
  / `RevokeGrantAsync`), the acting-as switch (`IActingAsContext`, the
  data-protected cookie), the `_Byline` partial, the Web upgrade form
  (`GuardianController.UpgradeAccount` + the `_GuardianUpgradeForm`
  partial), and the privacy lane (I50's `[DataClass]` + erasure + export).
- **The review lenses (the IMPROVE-SEC posture):**
  - **Audit-by-default:** every audience-restricted access logs; the
    managed-account creation / upgrade / grant / revoke lanes each carry
    their audit row (the `managed-account.create` /
    `managed-account.upgrade` / grant verbs). Verify no write lane is
    silent.
  - **Thin token, fat authorization:** no relational data in the Identity
    token (ADR 0001 §B); the standing is resolved per-request by the
    `Authorization` service / the Core seam's caller gate, never a claim.
    Verify the acting-as cookie is data-protected + validated every request
    (stale → cleared), never an Identity claim.
  - **Audience-bearing reads:** a new read of an audience-bearing type is
    decided in-method or marked `// SEC-READ:` (ADR 0298). Verify the
    managed-account lanes never leak a managed person's content (the G·1
    posture: the guardian page shows ids/names, never the child's posts or
    profile body).
  - **PII in log templates:** log templates never carry a PII placeholder
    (the `LogRedact.EmailDomain` idiom). Verify the upgrade / attach lanes
    redact the email domain, never log the address.
  - **`[DataClass]` / erasure / export:** the I50 coverage — verify the
    `ManagedAccountRequest` type is in exactly one eraser + the export
    scope (the SecGate `ErasureHandledTypes` pin).

## Rules

- **The review is a reading, not a rewrite.** Fix in-lane only what is a
  genuine finding; record the rest as a known-red (the
  `docs/SECURITY-AUDIT.md` known-reds shape) or a follow-up unit. Do NOT
  widen the cluster's surface under the banner of a review.
- **House rules:** views never carry an inline `on*` handler or a `<script>`
  block (the SecGate tests); the comment rule — cite the ADR number, never
  raw unit codes in code comments (the lane-code ratchet —
  `tools/devx/devx-check.ps1`).

## Gates before you commit

1. `pwsh tools/check.ps1 -Fast` — the red set must be identical to baseline
   (`git stash -u` + re-run; do not assume counts). The `web` / `docs` /
   `code` steps carry pre-existing reds; the `devx` code-map step goes stale
   whenever the context list changes — regenerate with
   `pwsh tools/devx/code-map.ps1` if it fails on your diff.
2. New tests mirror the existing SecGate / security test harness shape.
   Name the test file after the behavior, not a lane code.
3. `python3 tools/society/society-measure.py --check` → exit 0;
   `python3 tools/ux/ux-measure.py --check` → exit 0 (re-base the ux
   baseline with an honest note if the lane legitimately moves a count —
   the I49 precedent).

## Commit

One commit, house style (em dash, lane reference):

    docs(security): SEC review of the managed-account lane cluster I31–I50 (IMPROVE-SOCIETY I51)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note the findings (fixed / known-red /
follow-up) and the ADRs the cluster's decisions cite.

After the commit: stamp this file's front matter with `landed: <hash>`.