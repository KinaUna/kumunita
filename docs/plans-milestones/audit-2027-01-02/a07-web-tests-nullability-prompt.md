---
id: a07-web-tests-nullability-prompt
title: "A07 — clear compiler warnings from Kumunita.Web.Tests"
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

> **Abstract:** cold-start prompt for unit A07 — fix the 17 compiler
> warnings in `tests/Kumunita.Web.Tests` (nullability, tuple names, and
> mock nullability). **Who is it for:** a clean-slate agent with a
> ~50K-token window. **When to read the rest:** you are dispatched A07 only.

# A07 — Web test warnings

You are picking up unit **A07** of the audit-remediation lane in
`/home/agent/projects/kumunita`, on branch `development`, measured from
`eb1d8b1e`. The contract is
[`plan-audit-remediation.md`](plan-audit-remediation.md) — read its
§Rules first.

**Read first, in order:**

1. `AGENTS.md` (repo root).
2. `docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md` (§Rules).
3. Each warning site below — read the enclosing test before editing.
   Line numbers are from the audit build at `eb1d8b1e`; locate by symbol
   if the file has moved.

## Ground truth — the 17 warnings

| Warning | Site | What it means |
|---|---|---|
| `CS8602` ×5 | `tests/Kumunita.Web.Tests/Authorization/EditorSubjectWriteLaneTests.cs:116,132,154,228,244` | Dereference of possibly null (typically a substitute/mock return or a `First()` result). Fix with a real null guard or an explicit `Assert.NotNull` — never `!`. |
| `CS8602` | `tests/Kumunita.Web.Tests/Identity/DeletionDueHandlerTests.cs:331` | Same shape. |
| `CS8604` ×2 | `tests/Kumunita.Web.Tests/Notifications/NotificationsControllerTests.cs:529,559` | Possibly null argument to `Assert.*` (collection parameter). Guard the value first. |
| `CS8620` | `tests/Kumunita.Web.Tests/Authorization/EditorSubjectBatch2Tests.cs:330` | `Task<IReadOnlyList<AnnouncementTranslation>>` used where a nullable-annotated `Task` is expected (NSubstitute `Returns`). Fix the mock's return type/nullability, not the assertion. |
| `CS8620` ×3 | `tests/Kumunita.Web.Tests/UserInfo/ActingAsControllerTests.cs:49,112,133` | Same shape: `Task<DelegationGrant?>` vs the mock signature. |
| `CS8123` ×2 | `tests/Kumunita.Web.Tests/Kiosk/KioskControllerTests.cs:727` | Tuple element names `token`/`link` ignored because the target uses different names. Rename the declaration to match the target (or drop the names). |

Rules: no `!`, no `#pragma warning disable`, no `NoWarn`. A warning that
turns out to be a real test bug (a mock returning null where the code
under test expects non-null) is a fix in the test setup, not a
suppression.

## Exit gate (run exactly this, in order)

```bash
dotnet build Kumunita.slnx -c Debug --no-incremental > .tmp/a07-build.txt 2>&1
grep -E 'warning (CS8602|CS8604|CS8620|CS8123)' .tmp/a07-build.txt | grep '/tests/Kumunita.Web.Tests/' || echo "Kumunita.Web.Tests clean"
dotnet exec tests/Kumunita.Web.Tests/bin/Debug/net10.0/Kumunita.Web.Tests.dll
```

The grep must print `Kumunita.Web.Tests clean`, and the suite must show
only the 2 known SecGate reds (A03/A04) — no new failures. Also run
`python3 tools/society/society-measure.py --check` and
`python3 tools/ux/ux-measure.py --check`; record both exit codes in the
commit message.

## Commit

One commit, only the 6 write-list files:

```
test(web): clear the 17 compiler warnings in Kumunita.Web.Tests — null guards and mock nullability …
```

When done, hand back. (A10 then clears the `xUnit1051` warnings in this
same project — do not touch those here.)
