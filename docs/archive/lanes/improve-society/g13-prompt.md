---
id: g13-prompt
title: "Prompt: IMPROVE-SOCIETY round 4 — G13, align the Web write pre-gates with the service editor"
tier: archive
kind: plan
status: done
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-g-remediation.md
  - docs/archive/lanes/improve-society/plan-improve-society-g.md
  - docs/adr/0308-managed-accounts-and-helpers.md
  - docs/philosophy/in-code.md
lane: improve-society
updated: 2026-12-25
---

> **Abstract:** copy-ready prompt for the next clean-slate agent. G12 landed:
> a **render** of an Edit/Delete affordance no longer writes a
> `delegation.edit` Allow row, and `ResolveEditorAsync` is the
> **mutation's** single audit owner. But the **write** pre-gates
> (`PostsController.Edit`, `GroupsController.EditGroupPost`,
> `EventController.EditGet`/`EditPost`/`Delete`, and the reply lanes) still
> compare the raw signed-in actor against `post.AuthorId`, so an in-scope
> helper acting for a managed account is 403/404'd **before** the service can
> authorize the edit. This prompt implements **G13 only** — feed those
> pre-gates the same shared editor resolution, and keep the **service** as
> the authoritative write gate and the **single** audit owner. Later units
> (G14 the reminder, G15 the ratchet, G16 the close) are separate clean-slate
> prompts. **Who is it for:** the agent starting the G13 unit.
> **When to read the rest:** the whole file is short — read it, then the
> "Read first" list.

# IMPROVE-SOCIETY round 4 — G13: write pre-gates must resolve the editor, not the raw actor

You are working in the Kumunita repository (`.NET 10`; Marten + Wolverine;
server-rendered Razor). Start from `development`; **note the commit you start
from** in the commit body (G12 is `f231c1b0`). The governing lens is
[`docs/philosophy/in-code.md`](../../../philosophy/in-code.md): a public contract is
permanent integration cost, a semantic seam needs an integration test, audit
is a feedback loop, and a component's green tests do not prove the workflow.

The plan is
[`plan-improve-society-g-remediation.md`](plan-improve-society-g-remediation.md).
This prompt implements **G13 only** — the write pre-gates and their controller
→ service seam tests. **G14/G15/G16 are out of scope**; do not improvise them.

> **Decision caveat (D1/D2).** These were landed in G12 on the plan's
> **proposed defaults** (recorded in code comments with ADR 0308, flagged for
> the owner's confirmation at close). G13 builds on that posture: the
> pre-gate is a **side-effect-free shape gate**; the service owns the audit.
> If you hit a genuine contradiction with a shipped behaviour or an ADR,
> **stop and surface it** — do not silently choose a posture.

## The defect (why this unit exists)

G12 split the two resolutions:

- `IActingAuthorship.ResolveEditorAsync(actorId, actionId, targetId)` —
  resolves the editor **and** writes one `delegation.edit` Allow row (actor =
  helper, effective principal = managed account, target = the item id). This
  is the **mutation's** single audit owner.
- `IActingAuthorship.ResolveAsync(actorId, actionId)` — resolves the pair
  **without** writing the Allow row. `EditorSubject.ForAsync` now routes
  render through this (G12).

The **service** mutation lanes already resolve the editor correctly:
`PostService.UpdatePostAsync`, `GroupPostService.UpdateGroupPostAsync`, and
`EventService`'s edit/delete lanes each call `ResolveEditorAsync`, so while
acting they authorize as the managed account and write exactly one Allow row.

The **controller write pre-gates** do not. They compare the raw signed-in
actor against the item's author **before** the service runs — e.g.
`PostsController.Edit` does `if (post.AuthorId != actor) return Forbid();`
and `GroupsController.EditGroupPost` does
`if (post.AuthorId != actor) return NotFound();`. So an in-scope helper
acting for Ingrid is denied on **her** post by the pre-gate, even though the
service would (correctly) let the managed-account author through. That is the
bug. The pre-gate must resolve the **editor** (managed account while acting
in scope, the actor otherwise) and compare that — while the service stays the
authoritative gate and the **one** audit owner.

## Read first (only these, plus the plan's G13 + the philosophy file)

- `src/Kumunita.Web/Security/EditorSubject.cs` — the **one** Web helper.
  `ForAsync` is now the **side-effect-free** render/pre-gate path (G12). This
  is the resolution the write pre-gates should feed. Read the class doc and
  the `ForAsync` body comment that names ADR 0308 D1/D2.
- The **write** pre-gates to re-route (grep `AuthorId != actor` /
  `AuthorId == ` in the three controllers, on the **GET form** and **POST
  submit** lanes): `PostsController.Edit` (+ the `EditReply` lanes),
  `GroupsController.EditGroupPost` (+ the `EditGroupPostReply` lanes), and
  `EventController.EditGet`/`EditPost`/`Delete`. Note each lane's existing
  403 vs 404 posture and keep it verbatim.
- The **service** mutation call sites (read-only — do **not** change):
  `PostService.UpdatePostAsync`, `GroupPostService.UpdateGroupPostAsync`,
  `EventService`'s edit/delete lanes — each already calls `ResolveEditorAsync`.
- `tests/Kumunita.Web.Tests/Authorization/EditorSubjectTests.cs` and
  `EditorSubjectBatch2Tests.cs` — the harness shape to extend: the
  `EditorFor` / `UserInfoStub(grant)` / `Build*Controller` idiom, and the
  `CanActForAsync`/`AppendEditAuditAsync` substitute pins. Cross the
  **controller → service** seam here, as the batch render tests already do.
- The "Round-3 consequences" section of
  [`docs/adr/0308-managed-accounts-and-helpers.md`](../../../adr/0308-managed-accounts-and-helpers.md)
  — GD1 (the action that created an item covers changing it) and GD2 (the
  editor seam owns the audit; the lane keeps its author comparison inline).

## The contract to land (G13)

One shared resolution, one authoritative gate, exactly one audit owner:

1. **Write pre-gate (side-effect-free shape gate):** each affected
   `GET`/`POST` write pre-gate resolves the **editor** (managed account while
   acting in scope, the actor otherwise) and compares the item's author
   against that editor — not the raw actor. Reuse the **same**
   `EditorSubject` resolution render already uses (G12); do **not** add a new
   public seam method (a public contract is permanent cost). The pre-gate
   stays a fail-closed **shape** gate — it does not make the decision and does
   not write an audit row.
2. **Service stays authoritative + the one audit owner:** the service's
   edit/delete lane keeps calling `ResolveEditorAsync` — the **one** place a
   `delegation.edit` Allow row is written, exactly once per successful change.
   Leave the service mutation call sites **untouched**.
3. **No double audit:** because the pre-gate is side-effect-free, an in-scope
   edit writes exactly one Allow row (the service's), never two. A refused or
   invalid attempt writes no Allow row.
4. **Denial posture preserved per lane:** keep each lane's existing
   403/404 shape (posts → 403; group/event → 404 where that is the lane's
   shape today). Out of scope → the service's
   `UnauthorizedAccessException` refusal (and its
   `delegation.resolve` Deny row) is what the user gets, unchanged.
5. **No widening:** setting the acting marker must not make the helper's
   **own** items editable, nor the managed account's items editable for a
   helper whose grant lacks the action. The pre-gate must not loosen what the
   service would refuse.
6. **Do not copy policy into controllers.** The author/role decision stays
   where it is; the controllers only resolve the editor value and keep their
   shape posture.

## Implement (tests first)

1. **Write the tests first, see them fail, then make them pass** — extend the
   Web Authorization tests to cross the **controller → service** seam on the
   **write** lanes (not just render):
   1. **in-scope acting:** a helper acting for the managed account can **open
      and submit** the edit form for the managed person's post/event, and the
      item changes; exactly **one** `delegation.edit` Allow row (actor =
      helper, effective principal = managed, target = the item).
   2. **delete where the lane allows it:** the same in-scope helper can delete
      the managed person's item through the same lane; one Allow row.
   3. **narrowed-grant refusal:** a helper whose grant lacks the action is
      refused (the lane's 403/404), the item is unchanged, and there is **no**
      `delegation.edit` Allow row (the `delegation.resolve` Deny row is the
      refusal's record).
   4. **not-acting control:** the helper's own item behaves exactly as before;
      no delegation audit is introduced by the acting-marker machinery.
   5. **no widening:** the managed account's item is **not** editable by a
      helper whose grant lacks the action, and the helper's **own** item does
      not become editable merely because the marker is set.
   Reuse the existing harness (`UserInfoStub(grant)`, the `Build*Controller`
   idiom, the real `EditorSubject` + `ActingAuthorship` wiring) and the exact
   `AppendEditAuditAsync`/`CanActForAsync` receive pins already in the file.
2. **Re-route the write pre-gates:** in `PostsController.Edit` (GET + POST)
   and the reply lanes, `GroupsController.EditGroupPost` (GET + POST) and the
   reply lanes, and `EventController.EditGet`/`EditPost`/`Delete`, replace the
   raw-actor author comparison with a comparison against the resolved editor
   (via the shared `EditorSubject` resolution), keeping each lane's 403/404
   shape and immutability rules. The service mutation call sites are
   unchanged.
3. **Verify the seam end-to-end.** Run the new write-lane tests, the existing
   render tests (`EditorSubject*Tests`), and the focused Core seam tests. An
   in-scope acting helper edits/deletes through the UI with exactly one Allow
   row; a refused edit leaves the item unchanged with no Allow row.

## Scope guard

- **In:** the three controllers' **write** pre-gates (posts, group posts +
  replies, events), the Web Authorization tests for those write lanes, and
  `EditorSubject` **only if** reusing it reveals a real gap (prefer reusing
  the existing `ForAsync` as-is).
- **Out (do not do in this unit):** G14 (the reminder tick/Mailpit proof),
  G15 (ratchet/known-red/render-HTML debt), G16 (close docs/cold read).
- **Out (do not improvise):** the service `ResolveEditorAsync` mutation call
  sites, rebaselining any code-ratchet ceiling, `WhatsNew`/`Milestones` close
  flips, and any `// TODO ❓` the owner must answer (D1–D5 remain flagged for
  confirmation at close).

## Done when

- An in-scope helper can **open and submit** the edit form and **delete** the
  managed person's post/event through the UI; exactly **one** `delegation.edit`
  Allow row per successful change (actor = helper, effective principal =
  managed, target = the item).
- A narrowed-grant attempt is refused with the lane's 403/404, the item
  unchanged, and **no** Allow row (the `delegation.resolve` Deny row preserved).
- The helper's own items and the managed account's out-of-scope items are not
  made editable by the acting marker.
- The new write-lane seam tests pass; no test asserts a render or a pre-gate
  writes an Allow row; the focused Core seam + Web render tests still pass.
- `dotnet build Kumunita.slnx -c Debug` succeeds; `pwsh tools/check.ps1 -Fast`
  introduces **no new** red relative to the starting commit (carried reds are
  pre-existing — record their first-red, don't hide them).
- The D1/D2 outcomes you relied on remain stated in a code comment with the
  ADR number and flagged for the owner's confirmation at close (ADR 0308).

No step in this prompt authorizes a silent rebaseline, a skipped known red,
or a shipped claim before G16's integrated cold read.
