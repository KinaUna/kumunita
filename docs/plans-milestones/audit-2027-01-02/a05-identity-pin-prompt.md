---
id: a05-identity-pin-prompt
title: "A05 — bump the Identity package pin past NU1902/NU1903"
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

> **Abstract:** cold-start prompt for unit A05 — bump
> `Microsoft.AspNetCore.Identity.EntityFrameworkCore` off 10.0.14 to the
> newest 10.0.x so the NU1902/NU1903 vulnerability warnings disappear.
> **Who is it for:** a clean-slate agent with a ~50K-token window.
> **When to read the rest:** you are dispatched A05 only.

# A05 — Identity pin bump

You are picking up unit **A05** of the audit-remediation lane in
`/home/agent/projects/kumunita`, on branch `development`, measured from
`eb1d8b1e`. The contract is
[`plan-audit-remediation.md`](plan-audit-remediation.md) — read its
§Rules first, especially **Decision R5**.

**Read first, in order:**

1. `AGENTS.md` (repo root).
2. `docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md` (§Rules, R5).
3. `src/Kumunita.Core/Kumunita.Core.csproj` (line 23 is the pin). There
   is no `Directory.Packages.props` — versions are per-project, and this
   package is referenced **only** here, so one line moves the whole
   solution (restore propagates it to Web and both test projects).

## Ground truth (verified 2027-01-02)

- `Microsoft.AspNetCore.Identity.EntityFrameworkCore` 10.0.14 warns
  `NU1902` (moderate, `GHSA-47j5-f64q-w7xc`) and the transitive
  `Microsoft.Extensions.Identity.Core` 10.0.14 warns `NU1903` (high,
  `GHSA-fq9x-gv3c-8fxr`) — 6 warning lines per clean build.
- NuGet's flat-container index for the package lists 10.0.15 and
  10.0.16 as the newest 10.0.x at audit time. **Re-check at unit
  start** (`curl -s https://api.nuget.org/v3-flatcontainer/microsoft.aspnetcore.identity.entityframeworkcore/index.json`
  and take the last `10.0.*` entry). Never jump to 11.x — that is a
  framework major, out of this lane's scope.

## What to do

1. Change the single `Version="10.0.14"` to the newest 10.0.x you
   verified. Leave every other package untouched.
2. `dotnet restore Kumunita.slnx` and confirm the `NU1902`/`NU1903`
   warnings are gone from restore + build output. If the high advisory
   persists at the newest 10.0.x (i.e. no patch fixes it), **stop and
   report** — do not suppress the warning with
   `NuGetAuditSuppress`/`NoWarn`; that is a Per decision.

## Exit gate (run exactly this, in order)

```bash
dotnet build Kumunita.slnx -c Debug --no-incremental 2>&1 | grep -E 'warning (NU1902|NU1903)|error' || echo "no NU1902/NU1903, no errors"
dotnet build Kumunita.slnx -c Debug
```

The first command must print the fallback line; the second must report
`Build succeeded`. Also run `python3 tools/society/society-measure.py --check`
and `python3 tools/ux/ux-measure.py --check`; record both exit codes in
the commit message.

## Commit

One commit, only `src/Kumunita.Core/Kumunita.Core.csproj` (plus any
`*.csproj` restore artifacts git tracks — normally none):

```
fix(core): bump Microsoft.AspNetCore.Identity.EntityFrameworkCore to 10.0.16 past GHSA-fq9x-gv3c-8fxr — …
```

Use the version you actually verified. When done, hand back.
