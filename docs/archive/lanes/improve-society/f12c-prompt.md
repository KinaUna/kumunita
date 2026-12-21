---
id: f12c-prompt
title: "Prompt: IMPROVE-SOCIETY F12c — the notifications and messages pages read the managed account's inbox and threads while acting"
tier: archive
kind: plan
status: proposed
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-fix.md
lane: improve-society-fix
updated: 2026-12-18
landed: adac4137
---

> **Abstract:** copy-ready prompt for a fresh-context agent implementing
> IMPROVE-SOCIETY **F12c** — FD6 decided 2026-12-15: while a helper is acting
> as a managed account (the acting-as marker is set), the `/notifications` and
> `/messages` pages read the **managed account's** inbox and message threads
> (so the inbound is answered as Ingrid); the signed-in subject is used only
> when no switch is set. F12c depends on **F06** (landed `e061b338`, the
> IActingAuthorship reply seam) and **F12b** (landed `4625e0f6`, the
> helper-copy write lane) and is itself a dependency of F12d.
> **Who is it for:** the next coding agent of the fix round.
> **When to read the rest:** when starting F12c — read this whole file,
> then the plan's "Rules for every F unit" section.

# Fresh-context prompt: IMPROVE-SOCIETY F12c

You are working in the Kumunita repository (`.NET 10`; Marten +
Wolverine; server-rendered Razor). Start from `development` and **note
the commit you start from** — F12b landed as `4625e0f6` (a managed
account's inbound notification is copied to each active helper's inbox),
stamped as `cddc9188`. Your baseline is whatever `development` is at the
time you start; say so in the commit body.

The plan is
[`plan-improve-society-fix.md`](plan-improve-society-fix.md).
**F01–F06, F08–F12b, F14 are landed (F07 was dropped — FD5).** Your unit is
F12c (plan's units table, F12c row). It depends on **F06** (landed
`e061b338` — the message/reply lanes go through the IActingAuthorship seam)
and **F12b** (landed `4625e0f6` — the write side of FD6; the copy rows now
exist).

## What changes (plan F12c row — FD6)

While a helper is **acting** as a managed account (the acting-as marker is
set), the `/notifications` and `/messages` pages read the **managed
account's** inbox and message threads — not the helper's own. When no switch
is set, the signed-in subject is used (the ordinary lane, unchanged). The
reply lane goes through **F06's seam** (`IActingAuthorship`) — do not invent
a second authorship path.

The acting-as marker is already filled per request by
`ActingAsMiddleware` (the data-protected `kumunita.acting-as` cookie,
validated against a live grant on every request — a revoked grant refuses on
the very next call; the cookie is never trusted as standing). This unit only
**reads** `IActingAsContext.ActingAsOwnerId` in the two controllers and
routes the reads/replies through the right subject.

Surfaces named in the plan's row:

- `src/Kumunita.Web/Controllers/NotificationsController.cs` — the list,
  mark-read, and reply lanes read the acting-as owner when the marker is set.
- `src/Kumunita.Web/Controllers/MessagesController.cs` — the list, thread,
  and reply lanes do the same; the reply lane goes through F06's seam.
- `src/Kumunita.Core/Authorization/IActingAsContext.cs` — the read contract
  (`ActingAsOwnerId`; null = no switch). Read-only here — do not change it.
- `src/Kumunita.Web/Security/ActingAsMiddleware.cs` — the marker's source.
  Read to understand the per-request validation; do not change it here.

The done-when test is an **integration test**: acting as Ingrid,
`/notifications` and `/messages` show **her** rows; switching back shows the
helper's.

F12d (the "for Ingrid" label + the "Switch to {name}" action in the inbox
view) builds on this — do not do its work here.

## The test-first rule

Write the integration test **first** and watch it fail for the right reason
(the controllers still read the signed-in subject), then make it green. The
plan's done-when for F12c: acting as Ingrid, `/notifications` and
`/messages` show her rows; switching back shows the helper's. Model the
acting-as switch on the landed acting-as tests (`tests/Kumunita.Web.Tests/UserInfo/ActingAsControllerTests.cs`,
`ActingAsSurfaceTests.cs`) — same cookie / marker shape, never an identity
claim (the thin-token invariant, ADR 0001 §B).

## Rules (from the plan — they apply to every F unit)

- Start from `development`, note the commit you started from, **one
  commit per unit**.
- **≤ ~5 files plus tests.** Read only the files named here (+ the plan's
  units table row). No scope creep into F12d's surfaces (the inbox view's
  "for Ingrid" label, the return-URL handling).
- **Cite ADRs in code comments, never unit codes.** The lane-code ratchet
  is `tools/devx/devx-check.ps1` — run it and keep it green. Do not add
  NEW lane-code-shaped tokens in comments (rewrite as "the read-as lane" or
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

- `src/Kumunita.Web/Controllers/NotificationsController.cs` — the list /
  mark-read / reply lanes; where the acting-as owner replaces the signed-in
  subject.
- `src/Kumunita.Web/Controllers/MessagesController.cs` — the list / thread
  / reply lanes; the reply lane goes through F06's `IActingAuthorship` seam.
- `src/Kumunita.Core/Authorization/IActingAsContext.cs` — the read contract
  (`ActingAsOwnerId`; null = no switch — the thin-token invariant).
- `src/Kumunita.Web/Security/ActingAsMiddleware.cs` — the marker's source
  (the data-protected cookie, validated per request against a live grant).
- The plan's units table row F12c (above) and FD6 (plan line ~58).
- F06's landed seam (`src/Kumunita.Core/Authorization/IActingAuthorship.cs`
  and its message-lane consumers) — the reply lane rides it, not a new path.
- The landed acting-as tests (`tests/Kumunita.Web.Tests/UserInfo/ActingAsControllerTests.cs`,
  `ActingAsSurfaceTests.cs`) — the switch shape the integration test models.

## Done when

1. The integration test is green: acting as Ingrid, `/notifications` and
   `/messages` show her rows; switching back shows the helper's.
2. The reply lane goes through F06's seam (no second authorship path).
3. `pwsh tools/check.ps1 -Fast` red set identical to baseline; both measure
   gates exit 0; `tools/devx/devx-check.ps1` green.

## Commit

    fix(web): the notifications and messages pages read the managed account's inbox and threads while acting (IMPROVE-SOCIETY F12c)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). In the body: the commit you started from,
the surfaces covered, and how the integration test failed before the fix.

After the commit, stamp this file's front matter `landed: <hash>` and
commit that stamp (the lane's convention). Then consult the plan's
"Suggested order" for the next unit (F12d depends on F12b + F08) — its
prompt is a separate file; do not start it here.
