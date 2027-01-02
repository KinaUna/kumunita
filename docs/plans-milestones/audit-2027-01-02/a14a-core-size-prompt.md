---
id: a14a-core-size-prompt
title: "A14a — split Core files and methods over the code-gate ceilings"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md
  - docs/philosophy/in-code.md
  - docs/adr/0006-module-boundary-contracts.md
  - docs/adr/0004-data-persistence-and-schema-evolution.md
lane: audit-2027-01-02
updated: 2027-01-02
---

> **Abstract:** cold-start prompt for unit A14a — bring the `src/Kumunita.Core`
> files and methods over the code-gate ceilings back under them by
> extracting helpers/partials, without changing behaviour.
> **Who is it for:** a clean-slate agent with a ~50K-token window.
> **When to read the rest:** you are dispatched A14a only.

# A14a — Core size splits

You are picking up unit **A14a** of the audit-remediation lane in
`/home/agent/projects/kumunita`, on branch `development`, measured from
`eb1d8b1e`. The contract is
[`plan-audit-remediation.md`](plan-audit-remediation.md) — read its
§Rules and **Decision R2** (no `--tighten`, no baseline edits in this
unit) first.

**Read first, in order:**

1. `AGENTS.md` (repo root).
2. `docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md` (§Rules, R2).
3. `docs/philosophy/in-code.md` (§the ratchet, the split, the comment).
4. The pattern this repo already uses: `src/Kumunita.Core/Identity/IdentityService.AccountOps.cs`
   (a partial-class split of `IdentityService`) and
   `src/Kumunita.Core/Moderation/ModerationService.ReportIntake.cs`
   (a partial split of `ModerationService`).
5. `tools/code/code-check.ps1` — it just runs `CodeMetrics --check`
   against `tools/code/code-baseline.json`. Ceilings: file 600 code
   lines, method 80 lines / CC 15.

## Ground truth — Core violations at `eb1d8b1e` (from `code-check`)

Files:

| File | Now | Limit |
|---|---|---|
| `src/Kumunita.Core/UserInfo/UserInfoService.cs` | 802 | 600 ceiling (NEW) |
| `src/Kumunita.Core/Posts/PostService.cs` | 623 | 600 ceiling (NEW) |
| `src/Kumunita.Core/Bootstrap/SampleDataSeeder.cs` | 2065 code lines | baseline max 2061 |

Methods (grew past baseline max, or NEW over ceiling):

| Method | Now | Limit |
|---|---|---|
| `PostService.CreatePostAsync` | 91 lines | baseline max 90 |
| `PostService.CreateReplyAsync` | 66 lines | baseline max 65 |
| `ModerationService.ResolveReportAsync` | 81 lines, CC 21 | ceiling 80 / CC 15 (NEW) |
| `ModerationService.ListMyReportsAsync` | CC 17 | CC ceiling 15 (NEW) |
| `GroupPostService.CreateGroupPostAsync` | 81 lines | ceiling 80 (NEW) |
| `EventRsvpGuardianService.RsvpAsync` | 126 lines | baseline max 122 |
| `TodoCommentService.CreateTodoCommentAsync` | 70 lines | baseline max 68 |

Classes/interfaces:

| Type | Now | Limit |
|---|---|---|
| `IdentityService` (public methods) | 26 | ceiling 25 (NEW) |
| `IUserInfoService` (methods) | 25 | ceiling 20 (NEW) |

## What to do

- **Files over 600:** split `UserInfoService` and `PostService` into
  partial-class files (the `IdentityService.AccountOps.cs` pattern),
  keeping every public signature identical. Split
  `SampleDataSeeder` by only 4 lines past its baseline max — extract one
  cohesive helper.
- **Methods:** extract cohesive private helpers until each method is
  within its limit (baseline max for the "grew" rows, ceiling for the
  NEW rows). Behaviour must not change: no new `public` surface, no
  signature changes, no test edits.
- **`IUserInfoService` (25 > 20):** this one needs a decision, not a
  mechanical split — either a second interface in the same context
  (e.g. a profile-only seam) that the existing consumers switch to, or
  moving some members behind an existing narrower interface. If you
  cannot find a consumer-safe split, **stop and report** — do not
  re-baseline it here (that is A15b's call, with an ADR).
- **`IdentityService` (26 > 25):** move one cohesive public method
  group behind an existing interface or into a collaborator the service
  already delegates to; if none exists, stop and report.

## Exit gate (run exactly this, in order)

```bash
dotnet build Kumunita.slnx -c Debug
dotnet exec tests/Kumunita.Core.Tests/bin/Debug/net10.0/Kumunita.Core.Tests.dll
pwsh -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/code/code-check.ps1 > .tmp/a14a-code.txt 2>&1; grep -E 'UserInfoService|PostService|SampleDataSeeder|ModerationService|GroupPostService|EventRsvpGuardianService|TodoCommentService|IdentityService|IUserInfoService' .tmp/a14a-code.txt || echo "Core size violations gone"
```

The grep must print `Core size violations gone` and the suite must
show only the known translation reds (A01/A02). Also run
`python3 tools/society/society-measure.py --check` and
`python3 tools/ux/ux-measure.py --check`; record both exit codes in the
commit message. **Do not edit `tools/code/code-baseline.json`.**

## Commit

One commit, only the `src/Kumunita.Core/**` files you split (plus any
new partial-class files):

```
refactor(core): split UserInfoService, PostService and the over-ceiling Core methods under the code gate — …
```

When done, hand back. (A14b does the Web half; A15b tightens the baseline.)
