---
id: a09-xunit1051-core-prompt
title: "A09 — pass TestContext.Current.CancellationToken in the six Core test files"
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

> **Abstract:** cold-start prompt for unit A09 — clear 52 `xUnit1051`
> warnings in six `Kumunita.Core.Tests` files by passing
> `TestContext.Current.CancellationToken` to async calls. **Who is it
> for:** a clean-slate agent with a ~50K-token window. **When to read
> the rest:** you are dispatched A09 only, after A08 has landed.

# A09 — xUnit1051 in Core tests (half 1)

You are picking up unit **A09** of the audit-remediation lane in
`/home/agent/projects/kumunita`, on branch `development`, measured from
`eb1d8b1e`. This unit runs **after A08** (the other files in this
project). The contract is
[`plan-audit-remediation.md`](plan-audit-remediation.md) — read its
§Rules first.

**Read first, in order:**

1. `AGENTS.md` (repo root).
2. `docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md` (§Rules).
3. One file already done right: grep `TestContext.Current.CancellationToken`
   in `tests/Kumunita.Core.Tests/` — e.g. `LS_U04_SeederTests.cs:112`
   uses `var ct = TestContext.Current.CancellationToken;`. Copy that
   idiom exactly.

## Ground truth — 52 warnings in 6 files

`xUnit1051`: "Calls to methods which accept CancellationToken should use
TestContext.Current.CancellationToken to allow test cancellation to be
more responsive."

| File | Warnings |
|---|---|
| `tests/Kumunita.Core.Tests/Authorization/ActingAuthorshipTests.cs` | 23 |
| `tests/Kumunita.Core.Tests/Identity/DeletionSchedulerTests.cs` | 23 |
| `tests/Kumunita.Core.Tests/Identity/InvitationServiceTests.cs` | 5 |
| `tests/Kumunita.Core.Tests/Identity/ResidentInviteSettingTests.cs` | 8 (count from audit; verify with grep) |
| `tests/Kumunita.Core.Tests/Notifications/IdentityServiceStorageRequestTests.cs` | 3 |
| `tests/Kumunita.Core.Tests/Posts/ActedByIdWriteLaneTests.cs` | 4 |

(Four files above are exact from the audit build; the two counts marked
"(count from audit; verify with grep)" — run
`grep -c 'xUnit1051' .tmp/audit-build.txt` per file before starting and
trust the fresh build, not this table.)

## What to do

For each flagged call: introduce `var ct = TestContext.Current.CancellationToken;`
at the top of the test (or reuse an existing local if the test already
has one) and pass `ct` as the `CancellationToken` argument. Do **not**:

- pass `CancellationToken.None` (that silences the analyzer and defeats it);
- add `[SuppressMessage]` or `NoWarn` entries;
- touch any other warning in these files (A08 owns them — if you find
  one still present, stop and report).

## Exit gate (run exactly this, in order)

```bash
dotnet build tests/Kumunita.Core.Tests/Kumunita.Core.Tests.csproj -c Debug --no-incremental > .tmp/a09-build.txt 2>&1
grep 'xUnit1051' .tmp/a09-build.txt | grep -E 'ActingAuthorshipTests|DeletionSchedulerTests|InvitationServiceTests|ResidentInviteSettingTests|IdentityServiceStorageRequestTests|ActedByIdWriteLaneTests' || echo "half 1 clean"
dotnet exec tests/Kumunita.Core.Tests/bin/Debug/net10.0/Kumunita.Core.Tests.dll
```

The grep must print `half 1 clean`, and the suite must show only the
7 known translation reds (A01/A02) — no new failures. Also run
`python3 tools/society/society-measure.py --check` and
`python3 tools/ux/ux-measure.py --check`; record both exit codes in the
commit message.

## Commit

One commit, only the 6 write-list files:

```
test(core): pass TestContext.Current.CancellationToken in six Core test files — …
```

When done, hand back.
