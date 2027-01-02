---
id: a06-source-nullability-prompt
title: "A06 — clear all compiler warnings from src/"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md
  - docs/dev/testing-and-ci.md
lane: audit-2027-01-02
updated: 2027-01-02
---

> **Abstract:** cold-start prompt for unit A06 — fix the 14 compiler
> warnings in production code (`src/`), each at its exact file:line.
> **Who is it for:** a clean-slate agent with a ~50K-token window.
> **When to read the rest:** you are dispatched A06 only.

# A06 — source nullability and hygiene

You are picking up unit **A06** of the audit-remediation lane in
`/home/agent/projects/kumunita`, on branch `development`, measured from
`eb1d8b1e`. The contract is
[`plan-audit-remediation.md`](plan-audit-remediation.md) — read its
§Rules first.

**Read first, in order:**

1. `AGENTS.md` (repo root).
2. `docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md` (§Rules).
3. Each warning site below — read the enclosing method/partial before
   editing. Line numbers are from the audit build at `eb1d8b1e`; locate
   by symbol if the file has moved.

## Ground truth — the 14 warnings (clean `dotnet build --no-incremental`)

| Warning | Site | What it means |
|---|---|---|
| `CS8714` | `src/Kumunita.Core/UserInfo/ManagedAccountService.cs:513` | `FirstOrDefaultAsync` over `IQueryable<string?>` — a real nullability mismatch; the query is over nullable strings. Fix the query/expression, not the constraint. |
| `CS8604` | `src/Kumunita.Web/Services/KioskItemCatalog.cs:210` | `roles` possibly null passed to `ResolveAnnouncementAsync`. Trace where `roles` comes from; if it can legitimately be null, decide the null semantics from the callee's contract, not from the warning. |
| `CS8602` | `src/Kumunita.Web/Views/Shared/_LayoutNotices.cshtml:285` | Dereference of a possibly null reference in a Razor view. Guard or `?.` per the view's existing pattern. |
| `CS8604` | `src/Kumunita.Web/Views/Shared/_ViaHelper.cshtml:27` | `subjectId` possibly null passed to `GetProfileAsync`. Same discipline as the kiosk row. |
| `CS9113` ×2 | `src/Kumunita.Web/Controllers/ReportsMineController.cs:64,65` | `localization` and `translationProvider` constructor parameters are unread. Check whether the controller's base/DI needs them (an unused injected service may be a missed call) before removing the parameters — if they are genuinely dead, remove them and update the DI registration if any. |
| `CS0108` | `src/Kumunita.Web/Controllers/ManagedAccountsController.cs:88` | `Request(ManagedAccountRequestForm)` hides `ControllerBase.Request`. Add `new` if the hiding is intentional (it is — a distinct action), or rename if not. |
| `CS0105` | `src/Kumunita.Web/Controllers/PostsController.cs:8` | Duplicate `using Kumunita.Core.UserInfo`. Delete one. |

Rules that bind every fix: no `!` suppressions, no `#pragma warning
disable`, no `NoWarn`. If a warning is a genuine design question (the
kiosk `roles` null semantics, the `ReportsMineController` parameters),
stop and report rather than guessing.

## Exit gate (run exactly this, in order)

```bash
dotnet build Kumunita.slnx -c Debug --no-incremental > .tmp/a06-build.txt 2>&1
grep -E 'warning (CS8602|CS8604|CS8714|CS9113|CS0108|CS0105)' .tmp/a06-build.txt | grep -v '/tests/' || echo "src/ clean"
grep -c 'error CS' .tmp/a06-build.txt
```

The grep must print `src/ clean` and the error count must be `0`.
Test-project warnings (A07/A08) may remain — they are other units.
Also run `python3 tools/society/society-measure.py --check` and
`python3 tools/ux/ux-measure.py --check`; record both exit codes in the
commit message.

## Commit

One commit, only the 7 write-list files:

```
fix(web): clear the 14 compiler warnings in src/ — nullability, unused injections, and hiding …
```

When done, hand back.
