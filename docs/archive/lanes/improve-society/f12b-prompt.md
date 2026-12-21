---
id: f12b-prompt
title: "Prompt: IMPROVE-SOCIETY F12b — a managed account's inbound notification is also copied to each active helper's inbox"
tier: archive
kind: plan
status: proposed
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-fix.md
lane: improve-society-fix
updated: 2026-12-18
landed: 4625e0f6
---

> **Abstract:** copy-ready prompt for a fresh-context agent implementing
> IMPROVE-SOCIETY **F12b** — FD6 decided 2026-12-15: notifications written
> for a recipient whose `Profile.IsManaged` is true are **also** copied, one
> row per **active helper**, to each helper's own inbox (same kind and link,
> new additive `Notification.OnBehalfOfId` = the managed account, so the row
> can later be labelled "for Ingrid" and answered as them). F12b depends on
> F12a (landed `6004a723`) and is itself a dependency of F12c/F12d.
> **Who is it for:** the next coding agent of the fix round.
> **When to read the rest:** when starting F12b — read this whole file,
> then the plan's "Rules for every F unit" section.

# Fresh-context prompt: IMPROVE-SOCIETY F12b

You are working in the Kumunita repository (`.NET 10`; Marten +
Wolverine; server-rendered Razor). Start from `development` and **note
the commit you start from** — F14 landed as `1817ae3c` (the I01/I03
layout pins match the real `<html>` tag, not the Razor comment above it),
stamped as `879a6227`. Your baseline is whatever `development` is at the
time you start; say so in the commit body.

The plan is
[`plan-improve-society-fix.md`](plan-improve-society-fix.md).
**F01–F06, F08–F12a, F14 are landed (F07 was dropped — FD5).** Your unit is
F12b (plan's units table, F12b row). It depends on **F12a** (landed
`6004a723`) — the email nudge now skips `Profile.IsManaged` recipients;
the inbox row still gets written.

## What changes (plan F12b row — FD6)

When a notification is written for a recipient whose `Profile.IsManaged` is
true, **also write one row per active helper**: same kind and link, with a
new **additive** `Notification.OnBehalfOfId` = the managed account. The
idempotency key gets a `:for:{helperId}` suffix. The helper's own email
preferences and quiet hours apply to the copy (the helper is a real user
with real prefs — never override them).

Surfaces named in the plan's row:

- `NotificationService.cs` — the write lane (the copy loop).
- `Notification.cs` — the new additive field (`OnBehalfOfId`; additive per
  ADR 0004 — no breaking schema change; check the Marten doc-type surface
  conventions in the current code, not memory).
- `IUserInfoService.cs:37-70` + `UserInfoService.cs` — new
  `GetActiveHelpersAsync(ownerId)`; follow the existing grant-read shape
  there (active = not expired, not revoked).
- The done-when test is **closed-loop**: neighbor replies to Ingrid → her
  helper's inbox has the row with `OnBehalfOfId` = Ingrid; an expired or
  revoked grant gets **nothing**.

F12c/F12d (read-as-Ingrid views, the "for Ingrid" label) build on this —
do not do their work here.

## The test-first rule

Write the closed-loop test **first** and watch it fail for the right reason
(the copy rows don't exist yet), then make it green. The plan's done-when
for F12b: neighbor replies to Ingrid → her helper's inbox has the row with
`OnBehalfOfId` = Ingrid; an expired or revoked grant gets nothing.

## Rules (from the plan — they apply to every F unit)

- Start from `development`, note the commit you started from, **one
  commit per unit**.
- Read only the files named here (+ the plan's units table row). No scope
  creep into F12c/F12d's surfaces (the controllers, the views).
- **Cite ADRs in code comments, never unit codes.** The lane-code ratchet
  is `tools/devx/devx-check.ps1` — run it and keep it green. Do not add
  NEW lane-code-shaped tokens in comments (rewrite as "the copy lane" or
  cite the ADR); existing lane codes in the touched files are already
  counted by the shrink-only floor.
- Marten/Wolverine patterns in training data are often older majors — check
  the actual APIs in the current `.csproj`; follow ADR 0004 (additive
  schema evolution), not memory.
- **Open questions are asked, not decided.** A `// TODO ❓` is a question
  for Per: stop at it and ask.
- Gates: `pwsh tools/check.ps1 -Fast` red set identical to baseline (stash
  and re-run, don't assume — compare violation SETS, not exit codes);
  `python3 tools/society/society-measure.py --check` and
  `python3 tools/ux/ux-measure.py --check` exit 0. If
  `docs/dev/code-map.md` goes stale (devx `code-map` rule), regenerate
  with `pwsh tools/devx/code-map.ps1` and commit it with the unit.

## Files to read first

- `src/Kumunita.Core/.../NotificationService.cs` (~260-330: the
  `StageEmailNudgeAsync` lane F12a just touched — the write lane is the
  copy-loop's home).
- `src/Kumunita.Core/.../Notification.cs` — the document; the new
  `OnBehalfOfId` field goes here (additive, ADR 0004).
- `src/Kumunita.Core/.../IUserInfoService.cs:37-70` + its
  `UserInfoService.cs` implementation — the grant reads to model
  `GetActiveHelpersAsync(ownerId)` on.
- The plan's units table row F12b (above) and FD6 (plan line ~58).
- F12a's landed test (the managed-recipient → inbox-row, no-outbox-row
  test added in `6004a723`) — the closed-loop test extends that shape.

## Done when

1. The closed-loop test is green: neighbor replies to Ingrid → each active
   helper's inbox has the row with `OnBehalfOfId` = Ingrid, same kind and
   link; the idempotency key carries the `:for:{helperId}` suffix.
2. An expired or revoked grant gets nothing.
3. `pwsh tools/check.ps1 -Fast` red set identical to baseline; both measure
   gates exit 0; `tools/devx/devx-check.ps1` green.

## Commit

    fix(core): a managed account's inbound notification is also copied to each active helper's inbox (IMPROVE-SOCIETY F12b)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). In the body: the commit you started from,
the surfaces covered, and how the closed-loop test failed before the fix.

After the commit, stamp this file's front matter `landed: <hash>` and
commit that stamp (the lane's convention). Then consult the plan's
"Suggested order" for the next unit (F12c depends on F06 + F12b) — its
prompt is a separate file; do not start it here.
