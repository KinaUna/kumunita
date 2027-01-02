---
id: a10-xunit1051-web-prompt
title: "A10 — pass TestContext.Current.CancellationToken across Kumunita.Web.Tests"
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

> **Abstract:** cold-start prompt for unit A10 — clear the remaining 92
> `xUnit1051` warnings (in `Kumunita.Web.Tests`) by passing
> `TestContext.Current.CancellationToken`. **Who is it for:** a
> clean-slate agent with a ~50K-token window. **When to read the rest:**
> you are dispatched A10 only, after A07 has landed.

# A10 — xUnit1051 in Web tests

You are picking up unit **A10** of the audit-remediation lane in
`/home/agent/projects/kumunita`, on branch `development`, measured from
`eb1d8b1e`. This unit runs **after A07** (the other warnings in this
project). The contract is
[`plan-audit-remediation.md`](plan-audit-remediation.md) — read its
§Rules first.

**Read first, in order:**

1. `AGENTS.md` (repo root).
2. `docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md` (§Rules).
3. One file already done right: grep `TestContext.Current.CancellationToken`
   in `tests/Kumunita.Web.Tests/` and copy its idiom exactly
   (`var ct = TestContext.Current.CancellationToken;` at test top, pass
   `ct`).

## Ground truth — 92 warnings in 13 files (audit build)

| File | Warnings |
|---|---|
| `tests/Kumunita.Web.Tests/Identity/AdminInvitationsControllerTests.cs` | 13 |
| `tests/Kumunita.Web.Tests/Identity/AccountControllerInvitationSignupTests.cs` | 12 |
| `tests/Kumunita.Web.Tests/ReportsMineControllerTests.cs` | 10 |
| `tests/Kumunita.Web.Tests/Identity/DeletionDueHandlerTests.cs` | 8 |
| `tests/Kumunita.Web.Tests/StatusPageGateTests.cs` | 7 |
| `tests/Kumunita.Web.Tests/Authorization/EditorSubjectWriteLaneTests.cs` | 6 |
| `tests/Kumunita.Web.Tests/Identity/AdminControllerDeleteAccountTests.cs` | 4 |
| `tests/Kumunita.Web.Tests/Identity/AccountControllerInviteSurfaceTests.cs` | 4 |
| `tests/Kumunita.Web.Tests/Kiosk/KioskLinkMiddlewareTests.cs` | 4 |
| `tests/Kumunita.Web.Tests/InstanceStatus/AdminStatusControllerTests.cs` | 4 |
| `tests/Kumunita.Web.Tests/Authorization/EditorSubjectTests.cs` | 2 |
| `tests/Kumunita.Web.Tests/Identity/AccountControllerStorageRequestTests.cs` | 2 |
| `tests/Kumunita.Web.Tests/O04MailAlarmInboxTests.cs` | 2 |

Total 92; 144 across both test projects minus A09's 52. Verify with a
fresh build before starting — trust the build, not this table.

## What to do

For each flagged call: introduce `var ct = TestContext.Current.CancellationToken;`
at the top of the test (or reuse an existing local) and pass `ct` as the
`CancellationToken` argument. Do **not** pass `CancellationToken.None`,
add suppressions, or touch any other warning in these files (A07 owns
them — if one is still present, stop and report).

## Exit gate (run exactly this, in order)

```bash
dotnet build tests/Kumunita.Web.Tests/Kumunita.Web.Tests.csproj -c Debug --no-incremental > .tmp/a10-build.txt 2>&1
grep 'xUnit1051' .tmp/a10-build.txt || echo "Web.Tests clean"
dotnet exec tests/Kumunita.Web.Tests/bin/Debug/net10.0/Kumunita.Web.Tests.dll
```

The grep must print `Web.Tests clean`, and the suite must show only the
2 known SecGate reds (A03/A04) — no new failures. Also run
`python3 tools/society/society-measure.py --check` and
`python3 tools/ux/ux-measure.py --check`; record both exit codes in the
commit message.

## Commit

One commit, only the 13 write-list files:

```
test(web): pass TestContext.Current.CancellationToken across Kumunita.Web.Tests — …
```

When done, hand back.
