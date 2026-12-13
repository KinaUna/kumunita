---
id: i48-prompt
title: "Prompt: IMPROVE-SOCIETY I48 — AttachEmailAsync upgrade lane (D8): managed account → verified resident"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i47-prompt.md
lane: improve-society
updated: 2026-12-13
landed: 39279fff
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I48** — the Core upgrade-in-place lane (ADR 0308 D8):
> `AttachEmailAsync(managedId, email, actorId)` → standard email verification;
> on verify `IsManaged=false` and every grant owned by the account is revoked.
> **Done when:** tests: same id, grants revoked.
> **Who is it for:** the next coding agent (fresh context).
> **When to read the rest:** when starting I48 — read ADR 0308 D8 first;
> I41–I43 (the `ActedById` write lanes) landed at `b7f9c260` / `8cb7e890` /
> `64fba44b`.

# Fresh-context prompt: IMPROVE-SOCIETY I48

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](../plan-improve-society.md) is merged. Landed so
far: **ADR 0308** at `6c1d4fa7`, the helper core **I31–I38** (`db3ce851` …
`0b70da33`), **I41** at `b7f9c260`, **I42** at `8cb7e890`, **I43** at
`64fba44b` (the batch-3 `ActedById` write lanes: messages / group messages).
The next unit is **I48**:

> **I48** — Core upgrade in place (D8): `AttachEmailAsync(managedId, email,
> actorId)` (guardian of the child / GlobalAdmin) → standard verification; on
> verify `IsManaged=false` and every grant owned by the account revoked;
> audit; tests. **Done when:** tests: same id, grants revoked.

## The I48 surfaces (read each before writing)

- **The upgrade lane:** the managed-account doc + the sign-in / verification
  lanes in `src/Kumunita.Core/Identity/` (`IdentityService.cs` — the
  `RegisterManagedAccountAsync` lane I31 added; the email-verification lane
  the verify path runs through).
- **The grant seams (I35):** `CreateGrantAsync` / `RevokeGrantAsync` on the
  `UserInfo` seam — the revoke-everything-on-upgrade step reuses them.
- **The caller gate:** guardian-of-the-child or GlobalAdmin (`Authorization`
  service, ADR 0003 roles) — the lane refuses anyone else.

## Rules

- **Same id, upgraded in place (ADR 0308 D8):** the managed account's subject
  id survives the upgrade — no delete-and-recreate; `IsManaged` flips to
  `false` on verified email, and **every grant owned by the account is
  revoked** (the helper the child acted for no longer needs a grant — the
  account is now a resident themself). Audit rows for both steps.
- **The standard verification path:** attaching the email routes through the
  existing email-verification machinery (no new verification channel); the
  upgrade completes on verify, not on attach.
- **House comment rule:** cite ADR 0308 (and ADR 0001 §B where relevant),
  never raw unit codes in code comments (the lane-code ratchet —
  `tools/devx/devx-check.ps1`; write "invariant C-2" not `C2`).

## Gates before you commit

1. `pwsh tools/check.ps1 -Fast` — the red set must be identical to baseline
   (`git stash -u` + re-run; do not assume counts). The `web` / `docs` /
   `code` steps carry pre-existing reds; the `devx` code-map step goes stale
   whenever the context list changes — regenerate with
   `pwsh tools/devx/code-map.ps1` if it fails on your diff.
2. New Core tests mirror the existing Identity test harness shape (fresh
   scratch Postgres DB per test, the Marten store bootstrapped with the
   features + doc registrations). Name the test file after the behavior, not
   a lane code.
3. `python3 tools/society/society-measure.py --check` → exit 0;
   `python3 tools/ux/ux-measure.py --check` → exit 0.

## Commit

One commit, house style (em dash, lane reference):

    feat(core): AttachEmailAsync upgrade lane — managed account becomes a verified resident, owned grants revoked (IMPROVE-SOCIETY I48)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note which ADR 0308 decisions the lane
implements (D8 the upgrade-in-place) and what stays out of scope (the I49
upgrade form on the guardian child page + `/admin/managed-accounts`).

After the commit: stamp this file's front matter with `landed: <hash>`.
The following unit is **I49** (the upgrade form on the guardian child page
and `/admin/managed-accounts`; keys) — write the next prompt brief.