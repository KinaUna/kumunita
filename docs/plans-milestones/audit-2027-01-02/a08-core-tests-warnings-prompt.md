---
id: a08-core-tests-warnings-prompt
title: "A08 — clear compiler and xUnit analyzer warnings from Kumunita.Core.Tests (non-1051)"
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

> **Abstract:** cold-start prompt for unit A08 — fix the non-`xUnit1051`
> warnings in `tests/Kumunita.Core.Tests`: nullability and the
> `xUnit2012`/`xUnit2013` assertion-style rules. **Who is it for:** a
> clean-slate agent with a ~50K-token window. **When to read the rest:**
> you are dispatched A08 only.

# A08 — Core test warnings (excluding xUnit1051)

You are picking up unit **A08** of the audit-remediation lane in
`/home/agent/projects/kumunita`, on branch `development`, measured from
`eb1d8b1e`. The contract is
[`plan-audit-remediation.md`](plan-audit-remediation.md) — read its
§Rules first. `xUnit1051` (missing `TestContext.Current.CancellationToken`)
is **A09's** job — leave those sites alone even when you are in the file.

**Read first, in order:**

1. `AGENTS.md` (repo root).
2. `docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md` (§Rules).
3. Each warning site below.

## Ground truth — the 21 warnings

| Warning | Site | Fix |
|---|---|---|
| `CS8602` | `tests/Kumunita.Core.Tests/Identity/DeletionSchedulerTests.cs:449` | Real null guard or `Assert.NotNull` — never `!`. |
| `CS8604` ×2 | `tests/Kumunita.Core.Tests/Identity/ManagedAccountUpgradeLaneTests.cs:378,398` | Possibly null `DbContextOptions` passed to `AppDbContext`. Guard the options value. |
| `xUnit2012` ×9 | `tests/Kumunita.Core.Tests/InstanceStatus/ConfigWarningsPolicyTests.cs:63,76,91,105,118,133,146,161,174` | `Assert.True/False(collection.Contains(x))` → `Assert.Contains(x, collection)` / `Assert.DoesNotContain(x, collection)`. Pure assertion-style change; do not alter what is asserted. |
| `xUnit2012` ×5 | `tests/Kumunita.Core.Tests/InstanceStatus/InstanceStatusServiceTests.cs:316–319` + 1 more (find by grep for `Assert.True(...Contains`) | Same conversion. |
| `xUnit2013` | `tests/Kumunita.Core.Tests/Identity/InvitationServiceTests.cs:277` | `Assert.Equal(1, collection.Count)` → `Assert.Single(collection)` (or the count-appropriate form). |
| `xUnit2013` | `tests/Kumunita.Core.Tests/Kiosk/KioskLinkServiceTests.cs` (grep `Assert.Equal(` with `.Count`) | Same conversion. |
| `xUnit2013` | `tests/Kumunita.Core.Tests/UserInfo/ActingAsGrantResolutionTests.cs` (same grep) | Same conversion. |

Rules: no `!`, no `#pragma warning disable`, no `NoWarn`. The
`xUnit2012/2013` conversions must preserve the exact assertion semantics
— if a site asserts `Count == 0`, use `Assert.Empty`, not `Assert.DoesNotContain`.

## Exit gate (run exactly this, in order)

```bash
dotnet build Kumunita.slnx -c Debug --no-incremental > .tmp/a08-build.txt 2>&1
grep -E 'warning (CS8602|CS8604|xUnit2012|xUnit2013)' .tmp/a08-build.txt | grep '/tests/Kumunita.Core.Tests/' || echo "non-1051 clean"
dotnet exec tests/Kumunita.Core.Tests/bin/Debug/net10.0/Kumunita.Core.Tests.dll
```

The grep must print `non-1051 clean`, and the suite must show only the
7 known translation reds (A01/A02) — no new failures. Also run
`python3 tools/society/society-measure.py --check` and
`python3 tools/ux/ux-measure.py --check`; record both exit codes in the
commit message.

## Commit

One commit, only the 7 write-list files:

```
test(core): clear the non-1051 warnings in Kumunita.Core.Tests — null guards and assertion style …
```

When done, hand back. (A09 then clears `xUnit1051` in this same project.)
