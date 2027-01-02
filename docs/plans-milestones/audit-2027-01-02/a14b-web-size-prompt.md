---
id: a14b-web-size-prompt
title: "A14b — split Web controllers, actions and views over the code-gate ceilings"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md
  - docs/philosophy/in-code.md
  - docs/dev/razor-verification.md
lane: audit-2027-01-02
updated: 2027-01-02
---

> **Abstract:** cold-start prompt for unit A14b — bring the
> `src/Kumunita.Web` controllers, actions, and views over the
> code-gate ceilings back under them by extracting helpers/partials,
> without changing behaviour or rendered output.
> **Who is it for:** a clean-slate agent with a ~50K-token window.
> **When to read the rest:** you are dispatched A14b only.

# A14b — Web size splits

You are picking up unit **A14b** of the audit-remediation lane in
`/home/agent/projects/kumunita`, on branch `development`, measured from
`eb1d8b1e`. The contract is
[`plan-audit-remediation.md`](plan-audit-remediation.md) — read its
§Rules and **Decision R2** (no `--tighten`, no baseline edits in this
unit) first.

**Read first, in order:**

1. `AGENTS.md` (repo root).
2. `docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md` (§Rules, R2).
3. `docs/philosophy/in-code.md` (§the ratchet, the split, the comment).
4. `docs/dev/razor-verification.md` — how to verify a view change.
5. The partial-class pattern: `src/Kumunita.Web/Controllers/AdminController.Communities.cs`
   (a partial split of `AdminController`).

## Ground truth — Web violations at `eb1d8b1e` (from `code-check`)

Files:

| File | Now | Limit |
|---|---|---|
| `src/Kumunita.Web/Controllers/AccountController.cs` | 746 | 600 ceiling (NEW) |
| `src/Kumunita.Web/Controllers/EventController.cs` | 1290 | baseline max 1251 |
| `src/Kumunita.Web/Controllers/GroupsController.cs` | 1670 | baseline max 1641 |
| `src/Kumunita.Web/Controllers/PostsController.cs` | 1037 | baseline max 1004 |
| `src/Kumunita.Web/Controllers/TodosController.cs` | 1095 | baseline max 1092 |

Views (physical lines, ceiling 600):

| View | Now | Limit |
|---|---|---|
| `src/Kumunita.Web/Views/Event/Detail.cshtml` | 739 | baseline max 724 |
| `src/Kumunita.Web/Views/Posts/Detail.cshtml` | 697 | baseline max 662 |
| `src/Kumunita.Web/Views/Guardian/Detail.cshtml` | 642 | 600 ceiling (NEW) |
| `src/Kumunita.Web/Views/Projects/ProjectDetail.cshtml` | 602 | 600 ceiling (NEW) |
| `src/Kumunita.Web/Views/Shared/_Layout.cshtml` | 626 | 600 ceiling (NEW) |

Methods (grew past baseline max, or NEW over ceiling):

| Method | Now | Limit |
|---|---|---|
| `AccountController.Signup` | 81 lines, CC 16 | ceiling 80 / CC 15 (NEW) |
| `GuardianController.SeedChildProfileViewDataAsync` | CC 19 | CC ceiling 15 (NEW) |
| `EventController.Detail` | 143 lines, CC 30 | baseline max 134 / CC max 25 |
| `EventController.Calendar` | 179 lines | baseline max 178 |
| `EventController.Index` | 119 lines | baseline max 118 |
| `GroupsController.Detail` | 156 lines | baseline max 154 |
| `GroupsController.GroupEventDetail` | 69 lines, CC 21 | baseline max 61 / CC max 16 |
| `PostsController.AllSections` | 87 lines | baseline max 86 |
| `PostsController.Detail` | 87 lines | baseline max 85 |
| `PostsController.Index` | 84 lines | baseline max 83 |
| `ProjectsController.ProjectDetail` | 125 lines | baseline max 124 |
| `TodosController.TodoDetail` | 171 lines | baseline max 169 |
| `BoardsController.BoardDetail` | 192 lines | baseline max 191 |
| `AnnouncementController.Index` | 65 lines | baseline max 64 |

Note: `GuardianController.Detail` is reported as a *stale* baseline
(now under ceiling) — leave it; A15b's tighten drops the stale entry.

## What to do

- **Files over 600 / past baseline max:** split controllers into
  partial-class files (the `AdminController.Communities.cs` pattern),
  keeping routes, signatures, and view data identical. `EventController`
  and `GroupsController` are large; split by cohesive action group, not
  by arbitrary line counts.
- **Views:** extract cohesive blocks into `@await Html.PartialAsync`
  partials in the same view folder (or `Views/Shared/` only if the
  block is genuinely shared). Rendered HTML must not change.
- **Methods:** extract cohesive private helpers until each method is
  within its limit. `EventController.Detail` (CC 30) and
  `GroupsController.GroupEventDetail` (CC 21) need real guard-clause
  restructuring, not cosmetic moves.

## Exit gate (run exactly this, in order)

```bash
dotnet build Kumunita.slnx -c Debug
dotnet exec tests/Kumunita.Web.Tests/bin/Debug/net10.0/Kumunita.Web.Tests.dll
pwsh -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/code/code-check.ps1 > .tmp/a14b-code.txt 2>&1; grep -E 'AccountController|EventController|GroupsController|PostsController|TodosController|GuardianController|ProjectsController|BoardsController|AnnouncementController|Detail\.cshtml|ProjectDetail\.cshtml|_Layout\.cshtml' .tmp/a14b-code.txt || echo "Web size violations gone"
```

The grep must print `Web size violations gone` and the suite must show
only the 2 known SecGate reds (A03/A04). Also run
`python3 tools/society/society-measure.py --check` and
`python3 tools/ux/ux-measure.py --check`; record both exit codes in the
commit message. **Do not edit `tools/code/code-baseline.json`.**

## Commit

One commit, only the `src/Kumunita.Web/**` files you split:

```
refactor(web): split over-ceiling controllers, actions and views under the code gate — …
```

When done, hand back. (A14a does the Core half; A15b tightens the baseline.)
