---
id: g12-prompt
title: "Prompt: IMPROVE-SOCIETY round 4 — G12, separate render resolution from mutation auditing"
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

> **Abstract:** copy-ready prompt for the next clean-slate agent. The
> round-3 G07a–G07g editor seam landed, but a **render** of an
> Edit/Delete affordance still calls the same `ResolveEditorAsync` path a
> mutation uses, so merely opening an item while acting as a managed account
> writes a `delegation.edit` Allow row. This prompt implements **G12 only** —
> give render and Web pre-gates a side-effect-free editor resolution, and keep
> `ResolveEditorAsync` as the **mutation's** single audit owner. Later units
> (G13 the write pre-gates, G14 the reminder, G15 the ratchet) are separate
> clean-slate prompts. **Who is it for:** the agent starting round 4.
> **When to read the rest:** the whole file is short — read it, then the
> "Read first" list.

# IMPROVE-SOCIETY round 4 — G12: render resolution must not audit the edit

You are working in the Kumunita repository (`.NET 10`; Marten + Wolverine;
server-rendered Razor). Start from `development`; **note the commit you start
from** in the commit body. The governing lens is
[`docs/philosophy/in-code.md`](../../../philosophy/in-code.md): a public contract
is permanent integration cost, a semantic seam needs an integration test,
audit is a feedback loop, and a component's green tests do not prove the
workflow.

The plan is
[`plan-improve-society-g-remediation.md`](plan-improve-society-g-remediation.md).
This prompt implements **G12 only** — the seam contract, the Web render
helpers, and the render-path tests. **G13 (aligning the *write* pre-gates to
the service) is a later unit and is out of scope here**; do not improvise it.

> **Decision caveat (D1/D2).** D1 (render vs write resolution) and D2 (who
> owns the mutation's audit commit) are marked "owner confirmation needed" in
> the plan. Proceed on the plan's **proposed defaults** (stated below). If you
> hit a genuine contradiction with a shipped behaviour or an ADR, **stop and
> surface it** — do not silently choose a posture. Record the accepted outcome
> in ADR 0308 when you close, not only here. A `// TODO ❓` is a question for
> the owner.

## The defect (why this unit exists)

The round-3 seam has two methods on `IActingAuthorship`:

- `ResolveEditorAsync(actorId, actionId, targetId)` — resolves the editor
  (actor, or the managed account while acting), **and** when acting in scope
  calls `UserInfoService.AppendEditAuditAsync`, writing one
  `delegation.edit` Allow row.
- `ResolveAsync(actorId, actionId)` — resolves the same pair
  (`(actor, null)` not acting; `(managed, helper)` acting in scope; throws
  out of scope) **without** writing the `delegation.edit` Allow row.

The batch render lanes call the **first** one. Concretely, a controller
render wrapper (e.g. `EventController.ResolveEditorForRenderAsync`) calls
`EditorSubject.ForAsync(User, actionId, targetId)` →
`ResolveEditorAsync` → `AppendEditAuditAsync`. So a **GET** on an event/post
detail while acting writes an Allow `delegation.edit` row even though nothing
was edited. That is the bug. The render path needs the editor value
(managed account while acting) but **not** the audit side effect.

## Read first (only these, plus the plan's G12 + the philosophy file)

- `src/Kumunita.Core/Authorization/IActingAuthorship.cs` and
  `ActingAuthorship.cs` — the seam. `ResolveEditorAsync` is the audit-owner
  path; `ResolveAsync` is the side-effect-free pair resolution. Read both
  bodies and the doc comments.
- `src/Kumunita.Web/Security/EditorSubject.cs` — the **one** Web helper.
  `For(principal)` is the marker-only posture (no grant read, no audit row);
  `ForAsync(principal, actionId, targetId)` is the grant-bearing path that
  calls `ResolveEditorAsync` (and so writes the Allow row). This is the file
  you change.
- The render wrappers that call `ForAsync` — grep
  `ResolveEditorForRenderAsync` and `EditorSubject` / `ForAsync` across
  `src/Kumunita.Web/Controllers/` (posts, group posts, replies, events, and
  the other batch controllers). These are the **render** call sites to
  re-route. Do **not** touch the service mutation call sites — those keep
  `ResolveEditorAsync`.
- `tests/Kumunita.Core.Tests/Authorization/ActingAuthorshipTests.cs` — the
  seam's unit tests and the harness to extend (`BootStoreAsync`,
  `NewSeam(store, actingAsOwnerId: …)`, `CreateGrantAsync` with a narrowed
  `scope:`). Mirror its exact Allow/Deny row assertions.
- The "Round-3 consequences" section of
  [`docs/adr/0308-managed-accounts-and-helpers.md`](../../../adr/0308-managed-accounts-and-helpers.md)
  — GD1/GD2 as decided, and the audit posture.

## The contract to land (G12)

One shared resolution posture for **read/affordance** paths, and one for
**mutations**, with exactly one audit owner:

1. **Render / Web pre-gate (side-effect-free):** resolve the editor
   (managed account while acting in scope, the actor otherwise; throw
   `UnauthorizedAccessException` out of scope) **without** writing a
   `delegation.edit` Allow row. Preserve the live-grant check and the refusal
   posture. The smallest way to get this is to route the render through the
   existing scope-enforcing `ResolveAsync` (editor = `pair.AuthorId`) — that
   method already does exactly this and writes no Allow row. Prefer
   **reusing `ResolveAsync`** over adding a new public method (a public
   contract is permanent cost); if reusing it makes the two methods
   indistinguishably named and error-prone, add one explicit
   `ResolveEditorForRenderAsync(actorId, actionId, ct)` that delegates to the
   same scope check and returns the editor. Either way, record the choice in
   a code comment with the ADR number.
2. **Mutation (audit owner):** the service's edit/delete lane keeps calling
   `ResolveEditorAsync` — the **one** place a `delegation.edit` Allow row is
   written, exactly once per successful change, with actor = helper,
   effective principal = managed account, target = the item id.
3. **Denial:** acting out of scope → throw; the only row is the
   `delegation.resolve` Deny row `CanActForAsync` already writes. No
   `delegation.edit` Allow row on a refused edit or a render.
4. **Do not copy policy into controllers.** The decision (author comparison,
   roles) stays where it is; the controllers only supply the editor value and
   keep each lane's existing 403/404 posture.

## Implement (tests first)

1. **Write the tests first, see them fail, then make them pass** — extend
   `ActingAuthorshipTests.cs` (Core) so the seam pins the contract:
   1. not acting → render path returns the actor, **no** audit row of any
      kind.
   2. acting, in scope → render path returns the managed account and writes
      **no** `delegation.edit` Allow row.
   3. acting, out of scope → render path throws; exactly one
      `delegation.resolve` Deny row and **no** `delegation.edit` row.
   4. **render-without-audit:** the render path and the mutation path resolve
      to the same editor value for the same input; only the mutation path
      writes the Allow row.
   5. **no duplicate audit:** a side-effect-free resolution followed by the
      mutation's `ResolveEditorAsync` in one change yields **exactly one**
      Allow row (actor = helper, effective principal = managed, target = the
      item id) — i.e. the render/pre-gate contributed zero.
   Use the file's existing harness shape (fresh scratch Postgres per test,
   real `UserInfoService`, `CreateGrantAsync` with a narrowed `scope:`) and
   the exact `AccessAudit` row assertions already in this file.
2. **Re-route the render path:** change `EditorSubject` so its
   render/affordance shape resolves the editor **without** the audit side
   effect (per contract item 1), and update the controller render wrappers
   (`ResolveEditorForRenderAsync` and the `ForAsync` render call sites) to
   use it. Leave `EditorSubject.For`'s marker-only shape as-is or fold it in —
   whichever keeps one source. The service mutation call sites are unchanged.
3. **Verify the render no longer writes the row.** Run the new seam tests and
   the existing seam + web tests. A read of a detail/list page while acting
   must produce zero `delegation.edit` rows.

## Scope guard

- **In:** `IActingAuthorship`/`ActingAuthorship` (contract/doc only if
  reusing `ResolveAsync`), `EditorSubject`, the **render** wrappers, and the
  Core seam tests.
- **Out (do not do in this unit):** G13's *write* pre-gate re-alignment
  (`PostsController.Edit`, `GroupsController.EditGroupPost`,
  `EventController.EditGet`/`EditPost`/`Delete` submit paths), G14, G15, G16.
  Leave the service `ResolveEditorAsync` mutation call sites untouched.
- **Out (do not improvise):** rebaselining any code-ratchet ceiling, adding
  unrelated inventory delegation, or a `WhatsNew`/`Milestones` close flip —
  those belong to later units and G16.

## Done when

- Rendering and the Web pre-gate resolution **cannot** emit a
  `delegation.edit` row; a read while acting produces zero such rows.
- A real successful mutation still emits **exactly one** Allow row with
  actor = helper, effective principal = managed account, target = the item;
  denial paths emit no Allow row (the `delegation.resolve` Deny row is
  preserved).
- The five seam tests above pass and pin the contract; no test asserts a
  render writes an Allow row.
- `dotnet build Kumunita.slnx -c Debug` succeeds; the focused seam tests pass;
  `pwsh tools/check.ps1 -Fast` introduces **no new** red relative to the
  starting commit (carried reds are pre-existing — record their first-red,
  don't hide them).
- The D1/D2 outcomes you relied on are stated in a code comment with the ADR
  number and flagged for the owner's confirmation at close (ADR 0308).

No step in this prompt authorizes a silent rebaseline, a skipped known red,
or a shipped claim before G16's integrated cold read.
