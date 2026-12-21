---
id: f12a-prompt
title: "Prompt: IMPROVE-SOCIETY F12a — never mail a managed account: the email nudge skips Profile.IsManaged, the inbox row stays"
tier: archive
kind: plan
status: proposed
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-fix.md
lane: improve-society-fix
updated: 2026-12-18
landed: 6004a723
---

> **Abstract:** copy-ready prompt for a fresh-context agent implementing
> IMPROVE-SOCIETY **F12a** — a managed account (ADR 0308 D1: no password,
> cannot sign in) is **never mailed**, yet the notification email-nudge lane
> (`NotificationService.StageEmailNudgeAsync`) stages an outbox email for any
> recipient with a known address, managed or not. The stage decision must skip
> `Profile.IsManaged` recipients; the inbox row is still written (D7 — the
> inbox is the durable record). F12a is independent; F12b (copy to helpers)
> builds on it.
> **Who is it for:** the next coding agent of the fix round.
> **When to read the rest:** when starting F12a — read this whole file,
> then the plan's "Rules for every F unit" section.

# Fresh-context prompt: IMPROVE-SOCIETY F12a

You are working in the Kumunita repository (`.NET 10`; Marten +
Wolverine; server-rendered Razor). Start from `development` and **note
the commit you start from** — F11 landed as `8682207d` (the notice
surfaces' `lang`/`dir` describe the text they render: `dir` from
`TextDirection.For`, the swap returns the language of the text it chose),
stamped as `c7f09662`. Your baseline is whatever `development` is at the
time you start; say so in the commit body.

The plan is
[`plan-improve-society-fix.md`](plan-improve-society-fix.md).
**F01–F06, F08–F11 are landed (F07 was dropped — FD5).** Your unit is
F12a (plan's units table, F12a row).

## What changes (plan F12a row)

Never mail a managed account. `NotificationService.StageEmailNudgeAsync`
(`src/Kumunita.Core/Notifications/NotificationService.cs` — the (5) phase,
the `IMailerStage` nudge) stages an outbox email for any recipient whose
`profile` is non-null with a non-blank `Email`. A **managed account**
(`Profile.IsManaged` = true, ADR 0308 D1) must never receive mail — the
managed lane already stages nothing for it elsewhere (no verification email,
no outbox row — see `IIdentityService.RegisterManagedAccountAsync` and the
sign-in guard's comments). The nudge lane must honour the same rule: a
managed recipient keeps its **inbox row** (D7 — the inbox is the durable
record, written in every branch), but the email is **skipped** — no
`IMailerStage.StageAsync` call. Grep for every other `IMailerStage` caller
that resolves a recipient address and apply the same guard where the plan
names it (the F12a row names `NotificationService.cs` and
`IMailerStage.cs` — read both before deciding the guard's shape; if a second
caller needs the same skip, say so in the commit body rather than silently
expanding scope).

The guard belongs in the stage decision, ordered with the existing gates
(the D7 email-kind gate, the M4 `event.reminder` hand-off, the M20
quiet-hours deferral, the F17 bounce gate) — read their order in the method
and place the managed skip deliberately, with a comment citing the ADR
(0308 D1), never a unit code.

## The test-first rule

Add a test (house idiom: the Core suite's direct-construction / NSubstitute
shape — see the sibling notification tests, e.g.
`tests/Kumunita.Core.Tests/Notifications/BounceSuppressionGateTests.cs`):
a **managed recipient** (`Profile.IsManaged` = true) → the inbox row is
stored and returned, but **no outbox row** is staged. The plan's done-when:
"test: managed recipient → inbox row, no outbox row". Do not invent a
TestServer/Postgres harness if the sibling notification tests don't need one.

## Rules (from the plan — they apply to every F unit)

- Start from `development`, note the commit you started from, **one
  commit per unit**.
- Read only the files named here (+ the plan's units table row). The
  unit's shape is: the stage-decision guard + the test.
- **Cite ADRs in code comments, never unit codes.** The lane-code ratchet
  is `tools/devx/devx-check.ps1` — run it and keep it green. Note: its
  matching is case-insensitive, so lowercase `f12a`-shaped tokens in test
  id literals count too — use letter-suffixed ids or no id at all.
- The repo's Marten/Wolverine patterns in training data are often older
  majors — check the actual APIs in the current `.csproj`; follow the
  ADRs, not memory.
- **Open questions are asked, not decided.** A `// TODO ❓` is a question
  for Per: stop at it and ask. Don't resolve it "per the don't-pause
  rule".
- Gates: `pwsh tools/check.ps1 -Fast` red set identical to baseline (stash
  and re-run, don't assume — compare violation SETS, not exit codes; note
  the code ratchet counts file/method LINE growth, so fold added lines
  where you can); `python3 tools/society/society-measure.py --check` and
  `python3 tools/ux/ux-measure.py --check` exit 0. If
  `docs/dev/code-map.md` goes stale (devx `code-map` rule), regenerate
  with `pwsh tools/devx/code-map.ps1` and commit it with the unit.

## Files to read first

- `src/Kumunita.Core/Notifications/NotificationService.cs` —
  `StageEmailNudgeAsync` (the (4)–(5) phase: the D7 email-kind gate, the
  M4 hand-off, the M20 quiet-hours deferral, the F17 bounce gate, the
  `IMailerStage` nudge). The managed skip goes in the stage decision.
- `src/Kumunita.Core/Identity/IMailerStage.cs` — the staging seam (read
  it; the guard must not break its contract).
- `src/Kumunita.Core/UserInfo/Profile.cs` — `IsManaged` (ADR 0308 D1:
  never mailed; the doc comment is the contract).
- A sibling notification test for the harness idiom (e.g.
  `tests/Kumunita.Core.Tests/Notifications/BounceSuppressionGateTests.cs`).
- The plan's "The units" table, F12a row, and "Rules for every F unit".

## Done when

1. A managed recipient gets the inbox row and **no** outbox email; an
   unmanaged recipient's behaviour is byte-identical to before (the existing
   notification tests stay green).
2. The new test is green; the suite has no managed-recipient email path
   left unguarded (grep the plan's named files).
3. `pwsh tools/check.ps1 -Fast` red set identical to baseline; both
   measure gates exit 0; `tools/devx/devx-check.ps1` green.

## Commit

    fix(core): a managed account is never mailed — the email nudge skips IsManaged recipients (IMPROVE-SOCIETY F12a)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). In the body: the commit you started from,
the surfaces covered, the added test pin, and how the test failed before
the change.

After the commit, stamp this file's front matter `landed: <hash>` and
commit that stamp (the lane's convention). Then consult the plan's
"Suggested order" for the next unit (F12b builds on F12a) — its prompt is
a separate file; do not start it here.
