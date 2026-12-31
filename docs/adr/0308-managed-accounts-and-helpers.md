---
id: adr-0308
title: "Managed accounts and helpers — an account with no email and no own
 sign-in, acted for through an explicit \"Acting as\" switch over the ADR 0001
 caretaker delegation (plan D1–D4, D8, D9)"
tier: reference
kind: adr
status: accepted
audiences: [developer, agent, community-admin]
related:
  - docs/archive/lanes/improve-society/plan-improve-society.md
  - docs/archive/lanes/improve-society/plan-improve-society-g.md
  - docs/archive/lanes/improve-society/plan-improve-society-g-remediation.md
  - docs/adr/0001-core-stack-and-identity-model.md
  - docs/adr/0028-guardian-controls-account-scope-supervision.md
  - docs/adr/0141-guardian-community-approval-lane.md
supersedes: []
superseded_by: []
updated: 2026-12-26
---

# ADR [0308](0308-managed-accounts-and-helpers.md) — Managed accounts and helpers

Status: Accepted
Date: 2026-12-09

> **Abstract:** records the IMPROVE-SOCIETY scale-A decisions **D1–D4,
> D8, D9** (the plan's Decisions table) as one seam: how a resident without
> their own email takes part — a **managed account** (no password, cannot
> sign in, never mailed) acted for by a named **helper** through a scoped,
> time-boxed, audited `DelegationGrant` (the ADR 0001 caretaker delegation,
> finally wired), flipped by an explicit server-side "Acting as" switch and
> displayed as *"Ingrid Hansen · via Per"*. **Doc only** — it records; it
> changes no code. Read before implementing the helper core (I31–I43).

## Context

All three account-creation seams (sign-up, invitation, guardian child)
require the person's own email (plan E3), so a resident without an address
— or one for whom an address would misrepresent them — cannot take part at
all. The nearest machinery, `DelegationGrant` (scoped, revocable, erased,
exported), exists with **no write seam and no Web surface**, and when active
it is always on and first-grant-only (`AuthorizationService.cs` — plan E4).

Two adjacent ADRs bound the shape: ADR [0001](0001-core-stack-and-identity-model.md)
§B already decided *delegation resolves an effective principal, bounded by
the grant's action scope* (this ADR finally wires that promise); ADR
[0028](0028-guardian-controls-account-scope-supervision.md) established the
guardian lane as **controls over** an account, deliberately the opposite
direction of delegation — a guardian does not act *as* the child. A helper
**is** delegation (invariant C2): the helper acts as the managed person, and
the community must be able to see that.

## Decision

### D1 — the managed account

A managed account is an Identity user with **no password** (cannot sign in —
an explicit guard in the sign-in lane), **never mailed**, owned by a **helper**
acting through a `DelegationGrant`. It is not a role, not a flag on a normal
account's behavior, and not a second identity model: `Profile.IsManaged` (I31)
marks it, and every other surface treats it as a first-class author — it posts,
RSVPs, messages, borrows, with the helper's grant bounding what it may do.
A managed account is an **author** (the ADR 0028 cardinal rule): its audience
choices are absolute, and the helper's standing never overrides them.

### D2 — creation: resident requests + GlobalAdmin approves

A resident requests a managed account for an adult; the requester attests
consent; a GlobalAdmin approves (`ManagedAccountRequest`, I33 — approve
creates the account and the grant in one session; both steps audited; a paper
consent template lives in governance docs). **Rejected:** GlobalAdmin-only
creation (the god part) and any-resident-directly (unchecked impersonation).
For a **child**, the guardian lane applies unchanged — ADR 0028/0038, no
approval needed (I32 reuses the existing guardian link; the guardian is the
helper).

### D3 — the helper grant: fixed preset, narrowable

The helper's standing is a `DelegationGrant` (owner = the managed account,
delegate = the helper) with a **fixed "helper" preset** scope, **narrowable
only** by the approver (`Narrow()` removes; it never adds — I34):

- **Preset:** read, RSVP, post/reply/comment/react, messages, inventory
  check-out.
- **Never** (pinned by test — an action id in this set may never enter the
  preset): **account management, grant changes, export, delete, voting**
  (scale B). A helper cannot manage the account it acts for, cannot change
  its own standing, cannot export or delete its data, and cannot vote on
  community decisions.
- **`To` = +12 months, renewable** (I35 — `CreateGrantAsync` /
  `NarrowGrantAsync` / `RenewGrantAsync` / `RevokeGrantAsync`; revoke keeps
  the row, the `RevokedBy` precedent). Renewal is deliberate, not silent:
  `helper.renewal` notifies 30 days before `To` (I40).

**Rejected:** full impersonation (the helper disappears); an
action-by-action picker (an inclusion failure itself — the preset *is* the
accessibility decision).

### D4 — the display contract: *"· via {helper}"*

Other residents must always see both identities. Authored content carries
***"Ingrid Hansen · via Per"***; RSVPs carry a marker. This is a **render
contract, not a storage decision**: the write lanes store `ActedById`
(additive, plan D4 / I41) alongside the author id while a helper acts, and
one `_Byline` partial renders "· via {helper}" when `ActedById` ≠ author
(I47). Both identities land in the audit log on every acted action.
**Rejected:** owner-only (hidden ventriloquism); helper-only (the person
disappears).

**Precondition — additive `ActedById`:** the follow-on lane's precondition
is that `ActedById` exists on the domain documents (I41–I43, batches: posts/
replies/group posts/group replies; announcement + to-do comments, event
RSVPs, inventory check-outs; messages). This ADR records the requirement;
it does not implement it. I47 stopped at exactly this dependency (finding
commit `cbabe2b3`) and resumes when the batches land.

### D8 — upgrade in place

When a managed person later gets their own sign-in: an email is attached
(`AttachEmailAsync`, I48) → the standard verification runs → the account
becomes standard **with the same id and history**. On verification
`IsManaged=false` and **every grant owned by the account is revoked
(audited)**. Past "· via" labels stay — they are history, not a defect.
**Rejected:** a fresh account (history lost); the helper keeping the grant
(no review prompt).

### D9 — the "Acting as" switch

The helper switches identity **explicitly**: `POST /acting-as/{ownerId}` /
`POST /acting-as/clear`. The marker is **server-side — a data-protected
cookie, never an Identity claim** (the thin-token invariant, ADR 0001 §B:
no relational data in the token), validated against an active grant every
request (stale → cleared), with an audit row per switch
(`IActingAsContext`, scoped, default: none). **No switch ⇒ the helper is
themself** — the managed account's own surface renders with the helper's
own standing otherwise. One helper may serve several people (the named-owner
form of the grant query; the pre-existing always-on first-grant-only
behavior is replaced, not extended). **Rejected:** always on (the helper
loses own standing); a per-composer "post as" picker.

## Consequences

- Residents without an email take part; the community sees *who acts for
  whom* on every surface (D4).
- The delegation machinery finally has a write seam and a Web surface
  (plan E4 closed); the always-on first-grant-only grant resolution is
  replaced by the explicit switch.
- E11 (`ActorContext` carrying the owner's id but the delegate's group/
  community sets) is resolved by the D9 form: acting resolves to the named
  owner's effective principal within the grant scope; I36 carries the SEC
  confirmation step.
- The additive `ActedById` requirement (I41–I43) is the unblock for I47;
  nothing in this ADR may be implemented before the helper core lands.
- Out of scope here, unchanged by this ADR: the guardian lane's direction
  (controls *over*, not *as*) stays as ADR 0028 decided; scale B (governance
  voting) is untouched except for the "Never: vote" pin.

### Fix-round consequences (2026-12-21, recorded at F17)

The fix round verified the scale-A close and repaired the seams it found.
The decisions below state what the code now does; they restate D4/D9 as
written, they do not revise them.

- **The always-on read is removed (D9 as written).** `ResolveActiveGrantAsync`
  returns null without an acting-as marker: a grant takes effect only while
  the switch is on. The pre-lane fallback — first live grant for the actor,
  marker or not — is deleted, not kept as a fallback; the integration test
  that pins this is a guardian reading their own restricted group and their
  own draft unswitched.
- **One authorship seam (D4/D9 enforcement).** Every write lane resolves its
  author pair through the single Core seam `IActingAuthorship`
  (`ResolveAsync` / `IsAuthorAsync`), which checks the live grant's scope
  via `CanActForAsync` and audits a refusal; out-of-scope throws
  `UnauthorizedAccessException` at the write seam. The eight private
  `ResolveActedById` copies are deleted. While acting the pair is stored as
  D4 always wrote it: `AuthorId` = the managed account, `ActedById` = the
  helper. The byline resolves the helper's display name itself (`_Byline` /
  `_ViaHelper`, from `ActedById`) — no per-view name lookups, no raw subject
  id in a rendered label.
- **No migration for the inverted rows (FD5).** "Acting as" was never used
  on a deployed `development` build, so the I41–I43 inverted rows are left
  as they are; there is nothing to migrate.
- **Data rights run through a GlobalAdmin, on request (D3 kept).** A helper
  (or guardian) may *request* a managed person's export or deletion in the
  app (`ManagedDataRequest`); only a GlobalAdmin completes it, with one audit
  row per step. A helper never exports or deletes. The consent record
  survives its requester pseudonymised — `RequesterId` becomes the erasure
  tombstone, attestation, dates and approving admin kept under audit
  retention, and the row is erased only with the managed account itself.
- **"% reviewed" is shown as a fraction, not only a percent.** The
  whole-number percent over the full `en` universe (~2,946 keys) still
  reads `0 %` after a handful of community fixes, so the admin languages
  page also renders the reviewed count ("{a} of {b} reviewed"). The count
  and the percent share the same reviewed definition (not on
  `_unreviewed.json`, or a stored text differing from the bundled
  baseline); `ReviewedPercent`'s integer semantics are unchanged. Chosen
  over a one-decimal display because the fraction is the observable the
  translator journey actually needs.

### Round-3 consequences (2026-12-22, recorded at G07a)

Round 2's verification found the scale-A close intact, plus a seam gap:
**nobody could edit or delete what was posted as the managed person** (R1).
The decisions below state what the code now does; they extend D3/D4/D9,
they do not revise them.

- **GD1 — a helper may edit and delete what was written as the managed
  person (decided by Per, 2026-12-22).** Within the grant's scope, the
  action that created an item covers changing it: `post` covers posts,
  events, announcements, projects, boards and to-dos; `reply` covers
  replies; `comment` covers comments; `rsvp` covers RSVPs. Every acting
  edit or delete writes an audit row with both ids. **Unticking the action
  removes the right to change items with it** — a grant narrowed to, e.g.,
  `read` alone refuses the next acting edit of a post (invariant C-4: the
  live grant is re-resolved per call, so the removal takes effect on the
  very next call, no cache). `HelperScope.Never`'s `delete` (account data)
  is unrelated and unchanged.
- **GD2 — the editor resolves through the shared seam
  (proposed, follows GD1 + the decision-free-read gate's contract).** The
  seam gains `IActingAuthorship.ResolveEditorAsync(actorId, actionId,
  targetId)`: not acting it returns the actor (no audit row — nothing
  delegated happened); acting and in scope it returns the **managed
  account** and writes one **Allow** row (`delegation.edit`, actor = the
  helper, effective principal = the managed account, target = the item id);
  acting and out of scope it throws, leaving the
  `delegation.resolve` Deny row `CanActForAsync` already wrote as the only
  row (no double-log). The seam's old `IsAuthorAsync` is **deleted**.

### Round-4 consequences (2026-12-26, G16 close)

Round 3's G99 cold read held the close: the Web write pre-gates compared the
**raw actor** (F-A) and the reminder tick dead-lettered (F-B). Round 4
(G12–G15) repaired both; the G16 re-cold-read confirmed them on a running
instance. These restate D1/D2/GD1/GD2; they do not revise them.

- **The editor seam is the single write gate (GD1/GD2, complete).** Every Web
  edit/delete pre-gate resolves the editor via `ResolveEditorAsync` and
  compares the author to **that editor**, not the raw actor (a side-effect-free
  403 shape gate); the service's mutation stays the one `delegation.edit`
  Allow-row owner, so a render or a refused edit writes none.
- **The reminder tick fires (D4, F-B closed).** `INotificationEmitter` is
  service-location-opt-in'd; the scheduled tick runs, stages one reminder per
  active helper keyed `:for:{helperId}`, mails no `.invalid` recipient,
  idempotent on re-run (G14).
- **Verification debt closed (D1/D2, no silent rebaseline).** The fast loop's
  red is the known/annotated set; the no-id / no-`via`-label contract is
  pinned by rendered-HTML tests (G15); one flaky acting-seam core test is
  surfaced + named at close.
- **G19 close (2026-12-30).** G19 finished the round-4 record: the two ratchet exceptions G15 held are **retired** (G18 split `SendRemindersAsync` 151/41 → 30/9 and scrubbed the lane-code drift 12240 → 12222; both baselines resume shrink-only); the remediation plan's D1–D5 rows are accepted outcomes; the acting-seam flake (first-red `8cb7e890`) was re-investigated — **0 failures in 5 isolated + 9 full-suite runs** at `c2437775` — held as an unreproduced historical flake (owner: the improve-society acting-seam lane).
