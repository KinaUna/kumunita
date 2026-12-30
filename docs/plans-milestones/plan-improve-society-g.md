---
id: plan-improve-society-g
title: "Plan: IMPROVE-SOCIETY round 3 — close the edit, reminder and erasure seams"
tier: living
kind: plan
status: accepted
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-fix.md
  - docs/archive/lanes/improve-society/improve-society-handoff-notes.md
  - docs/adr/0308-managed-accounts-and-helpers.md
lane: improve-society
updated: 2026-12-30
---

> **Abstract:** the third round of IMPROVE-SOCIETY scale A. A second
> independent verification of `development` @ `19b31b0f` found every
> round-1 finding fixed, plus three new seam gaps. (R1) Nobody can edit or
> delete what was posted as a managed person. (R2) Event reminders to a
> managed account go to its `.invalid` address and never reach the helper.
> (R3) An erased helper's raw subject id shows in the "via" label. There
> are also two low items: (R4) nine dead fallbacks keep the old inverted
> rule, and (R5) the known-red list lives outside the repo and has
> mislabelled lane regressions twice. Per decided GD1 on 2026-12-22. The
> units are small and each carries a test that crosses its seam. **Who is it
> for:** whoever picks up a `G` unit, and the cold reader at G99. **When to
> read the rest:** the Rules, then your unit's row and prompt.

# Plan: IMPROVE-SOCIETY round 3

Measured from `development` `19b31b0f` (2026-12-22). The evidence is in
the project doc `claude/improve-society-verification.md`, round 2. Unit ids
continue after G01–G06 of the fix round.

## Decisions

| # | Decision | Status |
|---|---|---|
| GD1 | A helper acting as the managed person may **edit and delete** what was written as that person, **within the grant's scope**. The action that created the item covers changing it: `post` covers posts, events, announcements, projects, boards and to-dos; `reply` covers replies; `comment` covers comments; `rsvp` covers RSVPs. Every acting edit or delete writes an audit row with both ids. Unticking the action removes the right to change items with it. `HelperScope.Never`'s `delete` (account data) is unrelated and unchanged | **decided by Per, 2026-12-22** |
| GD2 | Edit and delete lanes resolve the **editor** through the existing seam, via a new `IActingAuthorship.ResolveEditorAsync(actorId, actionId, targetId)`. Not acting, it returns the actor. Acting and in scope, it returns the managed account and writes an **Allow** audit row (`delegation.edit`, actor = helper, effective principal = managed, target = the item). Acting and out of scope, it throws, with the refusal row `CanActForAsync` already writes. Each lane keeps its author-only comparison **inline** (`string.Equals(doc.AuthorId, editor, Ordinal)`), so the decision-free-read gate still sees the decision in the method body | **delivered** (round 3, G07a; ADR 0308 round-3 consequences) |
| GD3 | A managed account's **event reminders go to its active helpers** instead of the `.invalid` address, labelled "for {name}", the FD6 copy shape. The managed recipient itself is never mailed | **delivered** (round 3, G08; ADR 0308 round-4 consequences — the tick fires) |
| GD4 | Erasure **pseudonymizes `ActedById`** wherever it names the erased subject, in a field-level pass beside `PseudonymizeAuditRowsAsync` and outside the per-row `HandledTypes` registry. A reflection test pins that every `ActedById` property in Core is covered. The "via" label **never falls back to an id**: no profile means no label (the F08 card) | **delivered** (round 3, G09a/G09b; rendered-HTML tests pin it) |
| GD5 | When an admin is erased, the **approver fields** on the consent and data-request records (`ManagedAccountRequest`'s approving admin, `ManagedDataRequest.DecidedById`) are **kept** as audit retention, consistent with FD7. Only the requester is pseudonymized (F16a); G09b's pass covers `ActedById` only | **decided by Per, 2026-12-22** |

## Rules for every G unit (one place — prompts link here)

The fix round's rules apply unchanged
([`plan-improve-society-fix.md`](../../archive/lanes/improve-society/plan-improve-society-fix.md#rules-for-every-f-unit-one-place--prompts-link-here)):

- one commit
- ≤ ~5 files plus tests
- a test that **crosses the seam** it fixes, written first and seen failing
- gates unchanged
- a `// TODO ❓` is asked, not decided

One addition: **"pre-existing" must be proved.** Before calling a red
pre-existing, run it on `19b31b0f` (or G11's ledger commit) and record the
commit where it first went red. A red that first appears inside this lane
is a regression of this lane.

## The units

| # | Unit | Read first | Depends | Done when |
|---|---|---|---|---|
| G07a | **Editor seam + ADR** (GD1, GD2): `ResolveEditorAsync` on `IActingAuthorship`/`ActingAuthorship` with the Allow audit row; ADR 0308 amended with GD1/GD2; `IsAuthorAsync` deleted or redefined to call it (no plain-identity copy left) | `Authorization/ActingAuthorship.cs`, `IActingAuthorship.cs`; `UserInfoService.cs` `CanActForAsync` (~200-270); `ActingAuthorshipTests.cs`; ADR 0308 | — | tests: not acting → actor; acting in scope → managed + Allow row; acting out of scope → throws + Deny row |
| G07b | Posts and replies edit/delete (`PostService`): every author-only check on posts and replies resolves the editor (`post` / `reply`), with the comparison inline | `Posts/PostService.cs` (author-only sites ~404-450, 818-860, ~967); `ActedByIdWriteLaneTests.cs` | G07a | acting helper edits and deletes Ingrid's post and reply; unticked `post` → refused; decision-free-read gate green |
| G07c | Group posts and replies edit/delete (`GroupPostService`, including the line `19b31b0f` inlined) | `Posts/GroupPostService.cs` (~560-600 and the delete lane) | G07a | same assertions; gate green |
| G07d | Events and announcements edit/cancel/delete (`EventService` ×5 `IsAuthorAsync` sites, `EventService.Group.cs`, `AnnouncementService` incl. `.Comments.cs`) | those files; `EventStandingPolicy.cs` | G07a | acting edit of an event and an announcement created as Ingrid; comment edit (`comment`) |
| G07e | Projects family edit/delete (`ProjectsStore.IsAuthorAsync` callers: projects, boards, to-dos, `TodoCommentService`) | `Projects/ProjectsStore.cs:100-135`; `TodoCommentService.cs` | G07a | acting edit/delete per type; no `IsAuthorAsync` left (grep) |
| G07f | **Web: show Edit/Delete while acting.** The standing policies (`*StandingPolicy`) are pure and fed by controllers; feed them the **editor** from one Web helper (`EditorSubject(User, IActingAsContext)`), never a per-controller copy. Batch 1: posts, group posts, replies | `Posts*Controller.cs`, `GroupPosts*Controller.cs` (find via `grep -rln StandingPolicy src/Kumunita.Web/Controllers`) | G07b, G07c | render test: acting as Ingrid, her post shows Edit/Delete; the helper's own post doesn't (and vice versa when not acting) |
| G07g | Web batch 2: events, announcements, projects family | those controllers | G07d, G07e, G07f | same render assertions |
| G08 | **Event reminders reach the helper** (GD3): `EventReminderService` skips `Profile.IsManaged` recipients and stages one reminder per active helper (`GetActiveHelpersAsync`), labelled "for {name}"; the no-double-send key carries `:for:{helperId}` | `Events/EventReminderService.cs` (~120-230); `NotificationService.cs` (F12a/F12b shape); `UserInfoService` `GetActiveHelpersAsync` | — | test: an event Ingrid RSVPed Going (via helper) → reminder to the helper, none to `.invalid`; re-run stages nothing new |
| G09a | **No id in the "via" label** (GD4): `_ViaHelper` renders no label when the helper's profile is missing (no subject-id fallback); header comment updated | `Views/Shared/_ViaHelper.cshtml`; `ViaHelperLabelModel.cs`; byline render tests | — | render test: `ActedById` with no profile → no "via" text and no id in the HTML |
| G09b | **Erasure pseudonymizes `ActedById`** (GD4): a field-level pass in `DeleteAccountAsync` beside `PseudonymizeAuditRowsAsync` rewrites `ActedById == erased` to the erasure tombstone on every doc type that carries it, plus a reflection test that fails if a new Core type gains `ActedById` without being covered. The approver fields on the consent and data-request records are **not** touched (GD5) | `Identity/IdentityService.AccountOps.cs` (~300-380); `grep -rln "ActedById" src/Kumunita.Core --include=*.cs` | G09a | test: erase a helper → Ingrid's post keeps its text, `ActedById` = tombstone, no label |
| G10 | **Delete the nine fallbacks** (R4): make `IActingAuthorship` a required constructor argument in the nine services; delete each `ResolveActedByIdFallback` and the "seam is null" branches; update test constructions (split by service family if > ~5 files) | `grep -rn ResolveActedByIdFallback src` | G07b–G07e | grep finds none; tests green |
| G11 | **Known reds in the repo** (R5): move the known-red list from agent memory into `tools/known-reds.json`, each entry with test id, first-red commit and owner lane; `tools/check.ps1` prints any red **not** in the ledger as "new"; seed it by running the reds on `19b31b0f` | `tools/check.ps1`; the handoff's "Known reds" section | — | a deliberately broken test shows as "new"; the ledger has a first-red commit for every entry |
| G99 | **Cold read** on a running instance: helper edits and deletes Ingrid's post and event (audited); narrowed `post` → edit refused; Ingrid's event reminder reaches the helper's mailbox (Mailpit), none to `.invalid`; erase the helper → her posts keep their text, no label, no id in the HTML; a short re-walk of the fix round's eight journeys | the handoff note's F99/G06 sections | all | handoff appended; held close if anything fails |

Suggested order: G07a → G07b → G07c → G07f (visible end to end) → G07d, G07e → G07g → G08 → G09a → G09b → G10 → G11 → G99. G08, G09a and G11 are independent and can run any time.

## Definition of Done

**Status: delivered** — the round-3 units shipped through the round-4
remediation ([`plan-improve-society-g-remediation.md`](plan-improve-society-g-remediation.md)),
which supersedes this plan's open items; the G16 re-cold-read proved the
integrated workflows on a running instance. The DoD below is the delivered
contract, kept as the historical record of what round 3 set out to close:

1. A helper acting as a managed person can edit and delete what was written as them, within scope, with an audit row per change. Out of scope is refused. Edit/Delete show in the UI while acting (render tests).
2. No author-only check compares the raw actor where an editor applies (grep: no `IsAuthorAsync`, no `ResolveActedByIdFallback`).
3. A managed account's event reminder reaches its helpers and nothing is staged to `.invalid` (test plus the G99 Mailpit check).
4. An erased helper leaves no id behind: `ActedById` is tombstoned, and the label shows nothing.
5. Known reds live in the repo with first-red commits, and `check.ps1` flags new reds.
6. `society-measure.py --check` and `ux-measure.py --check` exit 0; the G99 cold read passes or the close is honestly held.