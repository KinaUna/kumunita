---
id: i49-prompt
title: "Prompt: IMPROVE-SOCIETY I49 — the upgrade form on the guardian child page and /admin/managed-accounts"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i48-prompt.md
lane: improve-society
updated: 2026-12-13
landed: 5b1c10df
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I49** — the Web upgrade form: the managed person's own
> email is attached on the **guardian child page** (`Guardian/Detail.cshtml`)
> and on the **`/admin/managed-accounts` queue** (`AdminGuests/Index.cshtml`
> shape), routing through `IIdentityService.AttachEmailAsync` (I48, landed at
> `39279fff`); keys. **Done when:** end to end.
> **Who is it for:** the next coding agent (fresh context).
> **When to read the rest:** when starting I49 — read ADR 0308 D8 first;
> I48 landed at `39279fff` (the Core upgrade lane). **Dependency watch:** the
> plan rows I49 depends on the **I39 view** (`/admin/managed-accounts` queue)
> — verify I39 has landed before building the admin surface; if it has not,
> the guardian-child-page half still lands (the plan's E3/E4 posture: the
> child-shape lane is the one the guardian page owns).

# Fresh-context prompt: IMPROVE-SOCIETY I49

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](../plan-improve-society.md) is merged. Landed so
far: **ADR 0308** at `6c1d4fa7`, the helper core **I31–I38** (`db3ce851` …
`0b70da33`), **I41–I43** (`b7f9c260` / `8cb7e890` / `64fba44b`), **I44–I46**
(the `_Byline` batches), and **I48** at `39279fff` (the Core upgrade lane:
`IIdentityService.AttachEmailAsync(managedId, email, actorId)` — the caller
gate is the managed account's guardian or a GlobalAdmin; the upgrade completes
on verify, not on attach). The next unit is **I49**:

> **I49** — Upgrade form on the guardian child page and
> `/admin/managed-accounts`; keys. **Done when:** end to end.

## The I49 surfaces (read each before writing)

- **The Core seam (I48, landed):** `IIdentityService.AttachEmailAsync` in
  `src/Kumunita.Core/Identity/` — the attach step + the standard verification
  machinery. The Web form's only job is the caller gate + the email input;
  the lane refuses anyone else (`UnauthorizedAccessException`).
- **The guardian child page:** `src/Kumunita.Web/Views/Guardian/Detail.cshtml`
  (+ its controller partial — find the `GuardianController` file that renders
  it). The form posts the managed person's own email; the acting guardian is
  the caller.
- **The admin queue:** the I39 view shape — `src/Kumunita.Web/Views/AdminGuests/Index.cshtml`
  and `AdminGuestsController`. **Verify I39 landed first** (grep for the
  managed-account request queue); if the queue does not exist yet, the admin
  half is blocked on it — land the guardian-page half and note the dependency
  (the I47-blocked precedent: record the finding, do NOT widen the unit).
- **The keys:** `src/Kumunita.Core/Localization/Keys/{en,de,fr,da}/translations.json`
  — the new form labels + flash messages (the house shape: en first, then the
  other three; the closed-set translation-key tests pin parity —
  `KnownTranslationKeysClosureTests` / `KnownTranslationKeys_ParityTests`).

## Rules

- **The upgrade completes on verify, not on attach** (ADR 0308 D8): the form
  must NOT promise "you are now a resident" on post — the honest flash is
  "a verification email is on its way; the account upgrades when the link is
  opened". The post-attach state is still managed (the sign-in guard still
  refuses it).
- **The caller gate is the seam's, not the view's:** the Web form surfaces the
  refusal (`UnauthorizedAccessException` → a user-presentable error via the
  house flash shape — `this.FlashAsync(...)`), it does not re-implement the
  standing check. No new authorization policy is invented in the controller
  (the ADR 0308 standing-check posture: the seam takes the actor id).
- **House rules:** views never carry an inline `on*` handler or a `<script>`
  block (the SecGate tests in `tests/Kumunita.Web.Tests/SecGate/`); a new
  flash/localization key follows the closed-set translation-key tests; the
  comment rule — cite ADR 0308, never raw unit codes in code comments (the
  lane-code ratchet — `tools/devx/devx-check.ps1`).

## Gates before you commit

1. `pwsh tools/check.ps1 -Fast` — the red set must be identical to baseline
   (`git stash -u` + re-run; do not assume counts). The `web` / `docs` /
   `code` steps carry pre-existing reds; the `devx` code-map step goes stale
   whenever the context list changes — regenerate with
   `pwsh tools/devx/code-map.ps1` if it fails on your diff.
2. New Web tests mirror the existing controller-test harness shape (the
   `GuardianDeleteChildTests` / `GuardianRemoveMyselfSteeringTests`
   NSubstitute posture). Name the test file after the behavior, not a lane
   code.
3. `python3 tools/society/society-measure.py --check` → exit 0;
   `python3 tools/ux/ux-measure.py --check` → exit 0.

## Commit

One commit, house style (em dash, lane reference):

    feat(web): managed-account upgrade form — attach email from the guardian child page + admin queue (IMPROVE-SOCIETY I49)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note which ADR 0308 decisions the lane
implements (D8 the upgrade-in-place — the Web half) and what stays out of
scope (I50 the privacy/erasure lane for `ManagedAccountRequest`).

After the commit: stamp this file's front matter with `landed: <hash>`.
The following units are **I50** (privacy: `[DataClass]` + erasure block +
export scope for `ManagedAccountRequest`; the GDPR-rights posture) and
**I51** (the SEC review of I31–I50) — write the next prompt brief.