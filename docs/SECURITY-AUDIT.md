---
id: security-audit
title: "Security audit program"
tier: reference
kind: security
status: current
audiences: [developer, platform-maintainer, community-admin, agent]
related:
  - docs/security/audit-checklists.md
  - docs/security/audit-annual-trigger.md
  - docs/security/audit-log.md
  - docs/SECURITY.md
  - docs/ops/hardening-checklist.md
  - docs/adr/0002-deployment-topology.md
  - docs/adr/0003-roles-and-moderator-scoping.md
  updated: 2026-12-13
---

> **Abstract:** the audit program — *how often the controls actually hold is
> verified, who runs each check, and where each run is recorded.* Rules,
> cadence, and the four checklists (C/D/P/R), the annual & trigger audits,
> and the audit log, split into one file each. **Who is it for:** the
> developer (C), the GlobalAdmin (P), the operator (D + R). **When to read the
> rest:** at the cadence listed below; after an incident; when a change ships
> a new boundary or data class.

Security and privacy are the product's top priority. The *what, whom, and why*
live in [the security model](SECURITY.md) (threat model, data classes, control
map) and the hardening state lives in [the hardening checklist](ops/hardening-checklist.md).
This document is the missing third piece: **how often we verify the controls
actually hold, who runs each check, and where the result is recorded.**

A control that is only *decided* is a promise. A control that is *verified on
a schedule and the verification is recorded* is a control. Every checklist
below is written so one person can run it start-to-finish without a meeting.

The program is split into one file per concern (this is the hub; each file is
self-contained and links back to the others):

| Concern | File |
|---------|------|
| **Rules + cadence** (this hub) | [`SECURITY-AUDIT.md`](SECURITY-AUDIT.md) (you are here) |
| **Checklists C / D / P / R** — code, deployment, platform-admin, recurring review | [`audit-checklists.md`](security/audit-checklists.md) |
| **Annual & trigger-based audits** (A-1…A-3 + the trigger table) | [`audit-annual-trigger.md`](security/audit-annual-trigger.md) |
| **The audit log** — the append-only record of every run + the SEC remediation lane's per-finding rows | [`audit-log.md`](security/audit-log.md) |

## 1. Rules

1. **Audits are cheap by design.** Dozens to hundreds of users, one instance per
   neighborhood ([ADR 0002](adr/0002-deployment-topology.md)): checklists, not a security framework. If a check
   takes a day, split it or drop it.
2. **A failed check is a defect.** A security or privacy issue found at any
   point stops feature work until resolved or explicitly accepted in writing
   ([why-first](security/why-first.md)). Record the finding in [the audit log](security/audit-log.md) and track it as a lane.
3. **Two eyes where it matters.** The platform-admin audit ([checklist P](security/audit-checklists.md#checklist-p-platform-admin)) is run by a
   GlobalAdmin under the two-admin standing practice ([ADR 0003](adr/0003-roles-and-moderator-scoping.md)) — one admin
   runs it, the other can see it happened in the audit log and this table.
4. **Record every run.** Every completed audit appends one row to [the audit log](security/audit-log.md) and
   updates the `Last run` date of the section it belongs to. An unrecorded
   audit did not happen.
5. **No PII in these logs.** Findings reference checklist IDs (C-3, D-1, …)
   and a one-line summary — never account names, emails, or content. The
   platform's own `AccessAudit` log remains the authoritative record of *who
   accessed what*; this program records *what we checked*.

## 2. Cadence

| Cadence        | Audit                                | Who                | Checklist        |
|----------------|--------------------------------------|--------------------|------------------|
| Per PR         | Code (short form) — security surfaces only | author + reviewer | [C short](security/audit-checklists.md#checklist-c-code) (C-1…C-6) |
| Per release    | Code (full) + deployment             | dev + operator     | [C full](security/audit-checklists.md#checklist-c-code) (C-7…C-11) + [D](security/audit-checklists.md#checklist-d-deployment) |
| Monthly        | Platform-admin review                | GlobalAdmin        | [P](security/audit-checklists.md#checklist-p-platform-admin) |
| Quarterly      | Recurring review + restore drill     | GlobalAdmin + operator | [R](security/audit-checklists.md#checklist-r-recurring-review) |
| Annual / trigger | Deep audits ([A](security/audit-annual-trigger.md)) | dev + operator     | [annual & trigger](security/audit-annual-trigger.md) |

"Per release" means every deployment to a neighborhood instance
([upgrade](ops/upgrade.md)).
A release that skips C-full + D is not done — same bar as a feature that
ships without its guide ([`CONVENTIONS.md`](guides/CONVENTIONS.md) consistency loop).

## 3. Cluster reviews — the SEC review of the managed-account lane cluster (IMPROVE-SOCIETY I51, 2026-12-13)

The IMPROVE-SEC review of the managed-account lane cluster **I31–I50**
([ADR 0308](adr/0308-managed-accounts-and-helpers.md) D1–D4, D8, D9), read
against ADR 0308 + ADR [0298](adr/0298-data-classes-in-code.md) +
[SECURITY.md](SECURITY.md). **Done when:** every finding is fixed in-lane,
recorded as a known-red, or filed as a follow-up unit.

### Verdict per review lens

| Lens | Verdict | Evidence |
|------|---------|----------|
| **Audit-by-default** — every write lane carries its audit row | **HOLDS** | `managed-account.request` / `.approve` / `.decline` each land one `AccessAudit` row in the same Marten commit (`ManagedAccountService.cs`); `managed-account.create` rides `IdentityService.RegisterManagedAccountAsync`; `managed-account.upgrade` rides `AttachEmailAsync`; the verify-completion flip + every owned-grant revocation are audited (`CompleteManagedUpgradeIfNeededAsync`); every grant verb (`delegation.grant` / `.narrow` / `.renew` / `.revoke` / `.switch-on` / `.switch-clear` / `.resolve` (Deny)) appends its row (`UserInfoService.cs`, `ActingAsController.cs`). No write lane is silent. |
| **Thin token, fat authorization** — no relational data in the Identity token | **HOLDS** | The acting-as marker is a data-protected cookie (`ActingAsCookie` — `HttpOnly`, `SameSite=Lax`), never a claim; `ActingAsMiddleware` re-validates it against a live grant every request (stale → cleared, fail-closed on an unprotectable value); `AuthorizationService.ResolveActiveGrantAsync` resolves standing per request from the live rows (invariant C-4). `Profile.IsManaged` is never shaped into a claim. |
| **Audience-bearing reads** — decided in-method or `// SEC-READ:` | **HOLDS** | The guardian lane's G·1 posture holds: the child pages read ids/names only (membership rows, pending invitations, `IsManaged` flag) — never the child's posts or profile body (`GuardianController.cs`). The cluster added no unmarked reads of an audience-bearing type (the `DecisionFreeReadGateTests` gate stays green). |
| **PII in log templates** — never a PII placeholder | **HOLDS** | The upgrade / attach lanes log `LogRedact.EmailDomain(email)`, never the address (`IdentityService.AttachEmailAsync`); the synthetic managed address is an id-shaped token, not PII. The `LogTemplatePiiGateTests` source gate stays green. |
| **`[DataClass]` / erasure / export** — I50 coverage | **HOLDS** | `ManagedAccountRequest` carries `[DataClass(AuditModeration, Erasure.Delete, ExportScope.Never)]`, is in exactly one eraser (`ResidentAccountRowsEraser.HandledTypes`, block 16) and out of the export scope by construction (`ExportScope.Never` — the request-row posture). The SecGate `DataClassCoverageTests` pins agree; the erasure execution is pinned by `DeleteAccountRowsTests.DeleteAccount_ManagedAccountRequest_Removed`. |

### Findings

| # | Finding | Posture |
|---|---------|---------|
| F1 | The managed-account sign-in guard refuses via `Profile.IsManaged` read per sign-in attempt; the synthetic `managed+{id}@kumunita.invalid` address satisfies `RequireUniqueEmail` without weakening it (the in-code rationale at `IdentityService.cs` is the settled decision — recorded, not re-opened). | **verified — no action** |
| F2 | The acting-as cookie is validated against a live grant every request; a revoked grant refuses on the very next call; the middleware never trusts the cookie as standing. | **verified — no action** |
| F3 | The `HelperScope` preset ∩ Never = ∅ is test-pinned (`HelperScopeTests`); `Narrow` removes only, so a Never id can never enter a grant's scope by construction. | **verified — no action** |
| F4 | E11 (plan-improve-society.md): the in-scope delegated `ActorContext` carries the owner's id but the delegate's group/community sets. **Re-read 2026-12-21 against the fix round (ADR 0308 D9 as written):** the original "confirmed as designed" rested on an acting-as resolution that still fell back to an always-on first-grant read — that fallback is removed (`ResolveActiveGrantAsync` returns null without a marker; F01). The designed shape stands and is now what the code does: no switch ⇒ the helper is themself; a switch resolves the named owner's grant per request from live rows, in-scope `read` gives the owner's standing, out-of-scope the delegate acts as themself with a `Via Delegation` audit row. The group/community sets stay the *actor's own* — the helper is a real signed-in resident whose own memberships bound what they can do while acting; the owner's id is recorded on the audit row (`EffectivePrincipalId`) and in the write lanes as `AuthorId` (D4), never substituted into the actor's membership sets. | **confirmed — E11 dismissed with rationale; re-read against FD1** |
| F5 | The audit chain identity → grant → action → record is complete: every acted write lane stores `ActedById` alongside the author id (I41–I43), and both identities land on the audit rows (`AccessAudit.ActorId` / `.EffectivePrincipalId`). **Re-read 2026-12-21 against the fix round:** the "storage half landed" half of the original posture did not hold — I41–I43 stored the pair **inverted** (`AuthorId` = helper, `ActedById` = managed account) and `CanActForAsync` had no caller, so scope was never enforced at the write seam. F02–F06 route every write lane through the single `IActingAuthorship` seam: `AuthorId` = the managed account, `ActedById` = the helper (ADR 0308 D4 as written), out-of-scope throws and audits a refusal. The D4 render contract is landed too: `_Byline` / `_ViaHelper` resolve the helper's display name themselves (F08/F09). | **verified — re-read against FD2; pair and scope enforced at the write seam** |

No finding required an in-lane fix; no known-red was added (the two pre-existing
M2 agreement reds in `Kumunita.Web.Tests` — `DataClassCoverageTests` gates 1 and
2 — remain the IS-lane successor's scope, untouched by this review).
