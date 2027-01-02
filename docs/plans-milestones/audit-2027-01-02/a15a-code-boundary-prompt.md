---
id: a15a-code-boundary-prompt
title: "A15a — fix the code-gate boundary violations and grown edges (no baseline edits)"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md
  - docs/adr/0006-module-boundary-contracts.md
  - docs/philosophy/in-code.md
lane: audit-2027-01-02
updated: 2027-01-02
---

> **Abstract:** cold-start prompt for unit A15a — fix the code-gate
> boundary violations by moving the reference behind a boundary
> contract, not by editing the baseline. **Who is it for:** a
> clean-slate agent with a ~50K-token window. **When to read the
> rest:** you are dispatched A15a only, after A14a/A14b have landed.

# A15a — boundary fixes

You are picking up unit **A15a** of the audit-remediation lane in
`/home/agent/projects/kumunita`, on branch `development`, measured from
`eb1d8b1e`. This unit runs **after A14a and A14b**. The contract is
[`plan-audit-remediation.md`](plan-audit-remediation.md) — read its
§Rules and **Decision R2** first.

**Read first, in order:**

1. `AGENTS.md` (repo root).
2. `docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md` (§Rules, R2).
3. `docs/adr/0006-module-boundary-contracts.md` — the cross-context
   contract rules. This is the authority for *how* a boundary is fixed.
4. `tools/code/CodeMetrics/Program.cs` — the boundary-measurement code
   (grep `ViolationEdges` / `boundary`) so you know exactly what counts
   as an edge: a `Core/<From>` file referencing a type from `Core/<To>`.
5. `docs/philosophy/in-code.md` (§the ratchet, the split, the comment).

## Ground truth — boundary violations and grown edges at `eb1d8b1e`

NEW boundary violations (a `Core/<From>` file referencing a `Core/<To>`
type where the baseline lists no such edge):

```
Announcements->UserInfo:HelperActionId (2 files)   Announcements->UserInfo:HelperScope (2)
Announcements->Posts:Post (1)                      Authorization->UserInfo:DelegationGrant (1)
Events->UserInfo:HelperActionId (2)                Events->UserInfo:HelperScope (2)
Events->Posts:Post (1)                             Identity->UserInfo:ManagedAccountRequest (1)
InstanceStatus->Identity:HealthOptions (2)         InstanceStatus->Identity:SampleDataOptions (2)
InstanceStatus->Identity:SeedAdminOptions (2)      InstanceStatus->Identity:User (2)
InstanceStatus->Notifications:MailAlarmsService (1) InstanceStatus->Notifications:SuppressedAddress (1)
InstanceStatus->Identity:Roles (1)                 Inventory->UserInfo:HelperActionId (1)
Inventory->UserInfo:HelperScope (1)                Kiosk->Authorization:Audience (1)
Moderation->Posts:PostService (2)                  Posts->UserInfo:HelperActionId (2)
Posts->UserInfo:HelperScope (2)                    UserInfo->Inventory:InventoryCheckout (1)
UserInfo->Messaging:Message (1)                    UserInfo->Posts:Post (1)
Web->Identity:Invitation (1)                       Web->InstanceStatus:InstanceStatusOptions (1)
Web->UserInfo:DelegationGrant (1)                  Web->Authorization:NoActingAsContext (1)
Web->UserInfo:HelperRenewalService (1)
```

Grown edges (count above the baseline max — same fix, smaller): 
`Identity->Authorization:AccessAudit` (4>3), `Projects->Posts:Post` (4>3),
`Projects->UserInfo:HelperActionId` (5>4), `Projects->UserInfo:HelperScope` (5>4),
`UserInfo->Authorization:AccessAudit` (8>7),
`Web->Announcements:AnnouncementTranslation` (2>1), `Web->ErrorReports:ErrorReport` (4>3),
`Web->Events:EventTranslation` (2>1), `Web->Identity:ClaimShaping` (2>1),
`Web->Identity:ClaimTypes` (13>12), `Web->Identity:Roles` (44>39),
`Web->Identity:User` (88>85), `Web->Inventory:InventoryCheckout` (3>2),
`Web->Kiosk:KioskLink` (5>4), `Web->Messaging:Message` (26>25),
`Web->Posts:Post` (17>11), `Web->Usage:StorageLimits` (5>3),
`Web->UserInfo:HelperScope` (10>1), `Web->UserInfo:HelperActionId` (10>1).

Also: `controller on Marten without an allowlist entry:
src/Kumunita.Web/Controllers/ModerationController.cs` — this one is an
**allowlist** entry, not a boundary fix (A15b handles the allowlist
reason text; if the controller genuinely needs the store, add the entry
with a real reason in A15b — do not invent one here).

## What to do

For each NEW violation and each grown edge, find the referencing files
(grep the symbol in the `From` folder) and fix by one of ADR 0006's
sanctioned moves:

1. The reference is a **primitive** (id string, enum, DTO) → move the
   type to the owning context's public contract surface, or pass the
   primitive through the existing service seam.
2. The reference is a **helper marker** (`HelperActionId`/`HelperScope`
   — the bulk of the list) → check whether the marker belongs in the
   shared `Identity` seam (where the acting-as contract lives) rather
   than `UserInfo`; if so, move it once and every edge collapses.
3. The reference is a **service** (`Moderation->Posts:PostService`) →
   inject the existing service interface through the module's
   `DependencyInjection.cs`, not the concrete type.
4. The reference is a **read** (`InstanceStatus->Identity:User`,
   `InstanceStatus->Notifications:*`) → go through the existing
   service/query seam; `InstanceStatus` is read-only by ADR 0306.

If a violation cannot be fixed by a sanctioned move without a design
decision, **stop and report it by name** — do not add it to the baseline
here. A15b only re-baselines what is left, with an ADR.

## Exit gate (run exactly this, in order)

```bash
dotnet build Kumunita.slnx -c Debug
dotnet exec tests/Kumunita.Core.Tests/bin/Debug/net10.0/Kumunita.Core.Tests.dll
dotnet exec tests/Kumunita.Web.Tests/bin/Debug/net10.0/Kumunita.Web.Tests.dll
pwsh -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/code/code-check.ps1 > .tmp/a15a-code.txt 2>&1; grep -E 'boundary|NEW boundary|ModerationController' .tmp/a15a-code.txt || echo "boundary violations gone"
```

The grep must print `boundary violations gone` and both suites must
show only their known reds. Also run
`python3 tools/society/society-measure.py --check` and
`python3 tools/ux/ux-measure.py --check`; record both exit codes in the
commit message. **Do not edit `tools/code/code-baseline.json` or
`tools/code/CodeMetrics/Program.cs`.**

## Commit

One commit, only the `src/**` files you changed:

```
refactor(core): move boundary-crossing references behind ADR 0006 contracts — …
```

When done, hand back. (A15b then does the one `--tighten` + allowlist.)
