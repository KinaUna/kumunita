---
id: f04-prompt
title: "Prompt: IMPROVE-SOCIETY F04 — announcements + comments, events + RSVPs, inventory through the IActingAuthorship seam"
tier: archive
kind: plan
status: proposed
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-fix.md
  - docs/adr/0308-managed-accounts-and-helpers.md
lane: improve-society-fix
updated: 2026-12-16
landed: 326572c3
---

> **Abstract:** copy-ready prompt for a fresh-context agent implementing
> IMPROVE-SOCIETY **F04**, the fourth unit of the fix round: the announcements
> + comments, events + RSVPs (incl. the guardian RSVP service), and inventory
> check-out lanes go through the shared `IActingAuthorship` seam, their private
> `ResolveActedById` copies are deleted, and the stored author pair becomes the
> FD2 shape (`AuthorId` = managed, `ActedById` = helper while acting). One
> commit, test-first.
> **Who is it for:** the fourth coding agent of the fix round.
> **When to read the rest:** when starting F04 — read this whole file, then
> the plan's "Rules for every F unit" section.

# Fresh-context prompt: IMPROVE-SOCIETY F04

You are working in the Kumunita repository (`.NET 10`; Marten + Wolverine;
server-rendered Razor). Start from `development` and **note the commit you
start from** — F03 landed as `f982af6c` (the posts lanes through the seam),
stamped as `d469342a`. Your baseline is whatever `development` is at the time
you start; say so in the commit body.

The plan is [`plan-improve-society-fix.md`](plan-improve-society-fix.md).
**F01–F03 are landed.** Your unit is F04 (plan's units table, F04 row):
announcements + comments, events + RSVPs (incl. the guardian RSVP service),
inventory check-out. You delete these families' private `ResolveActedById`
copies; the Projects family's copies stay (F05) and Messaging /
GroupMessaging stay (F06).

## What changes (plan FD2 / ADR 0308 D4 as written)

While a helper acts for a managed account, these lanes must store the **FD2
pair**: `AuthorId` = the managed account, `ActedById` = the helper. The
existing batch-2 lane tests pin the **inverted** shape (`AuthorId` =
actor/helper, `ActedById` = managed) — that shape is the verification's
finding S2; F04 flips it. The seam's unit test (`ActingAuthorshipTests`) and
the F03-flipped `ActedByIdWriteLaneTests` already pin the correct pair shape —
conform to it.

- **`AnnouncementService`** (the announcement create lane at :336) and
  **`AnnouncementService.Comments.cs`** (the comment create lane at :166, the
  private `ResolveActedById` at :212): inject `IActingAuthorship`
  (optional-constructor shape, like the existing `IActingAsContext?` parameter
  — additive, CS1736 shape preserved) and replace the write-time pair:
  - the write path calls `ResolveAsync(actorId, <closed action id>, ct)` with
    the action id from `HelperScope.HelperActionId` (constants, never free
    strings — the announcement create lane is a post-shaped authoring action;
    the comment lane uses `comment`);
  - while acting + in scope the stored pair is `(managed, helper)`; while
    acting + **out of scope** the seam throws `UnauthorizedAccessException` +
    writes the refusal audit row — the lane must **not** swallow it;
  - not acting keeps `(actor, null)` — unchanged behaviour.
- **`EventService`** (the RSVP write site at :682, the private
  `ResolveActedById` at :1363) and **`EventRsvpGuardianService`** (the
  `RsvpAsync` write site at :214, the private `ResolveActedById` at :303):
  same shape — inject `IActingAuthorship`, resolve the pair through the seam
  with the `rsvp` action id (`HelperScope.HelperActionId.Rsvp`). Note: the
  `RsvpAsync` self-lane lives on `EventRsvpGuardianService`, **not** in
  `EventService` (the C3-00 split moved it) — the i42-prompt's "EventService
  RsvpAsync lane" pointer was stale; do not be misled by it.
- **`InventoryService`** (the `CheckOutAsync` write site at :425, the private
  `ResolveActedById` at :532): same shape — inject `IActingAuthorship`,
  resolve with the `inventory.checkout` action id
  (`HelperScope.HelperActionId.InventoryCheckout`).
- **The private `ResolveActedById` copies in these three families are
  deleted** (F04's grep-clean target: `Announcements/`, `Events/`,
  `Inventory/`). Grep `ResolveActedById` before and after and record both
  counts in the commit body. The `ProjectsStore` / Projects-family copies stay
  for F05; `MessagingService` / `GroupMessagingService` stay for F06.
- **Author-only checks** where a lane compares the actor against the stored
  author to decide "may this actor edit/delete that?" use `IsAuthorAsync` (it
  compares against the **recorded** author id — read its XML doc). Do not
  re-open the pair-shape question here; the seam owns it.
- The lanes' "in scope by the time the lane runs" comments are the assumption
  F02 invalidated — the seam re-checks the live grant per call (invariant
  C-4). Update or remove those comments in the touched lanes.

## The test-first rule (this is the lens of the whole round)

Write the failing tests FIRST, watch them fail against the unfixed lanes, then
land. The plan's F04 row's done-when is: *same pair + scope assertions per
lane.* Concretely:

1. **Acting announcement comment / RSVP / inventory check-out:** with a live
   in-scope grant, the stored pair is `AuthorId` = managed, `ActedById` =
   helper (the FD2 flip of the existing `ActedByIdWriteLaneTestsBatch2`
   assertions).
2. **Unticked action refused:** a narrowed grant lacking the action (use
   `UserInfoService.CreateGrantAsync(..., scope: [read])`) makes the acting
   lane throw `UnauthorizedAccessException`, and the `delegation.resolve` /
   Deny / Delegation refusal row exists.
3. **No marker ⇒ unchanged:** `(actor, null)` on every lane (the existing
   no-switch tests must stay green — they pin the no-marker posture, which F04
   does not change).
4. Extend `tests/Kumunita.Core.Tests/Posts/ActedByIdWriteLaneTestsBatch2.cs`
   (the pair-shape tests F04 flips) — same harness (fresh scratch Postgres DB
   per test, `ApplyAllConfiguredChangesToDatabaseAsync`).

A model-only or partial-only test does not count as Done.

## Rules (from the plan — they apply to every F unit)

- Start from `development`, note the commit you started from, **one commit per
  unit**.
- ≤ ~5 files plus tests. Each prompt names the files to read first; read only
  those.
- **Cite ADR 0308 in code comments, never unit codes.** The lane-code ratchet
  is `tools/devx/devx-check.ps1` — run it and keep it green. Note: its
  Select-String is case-insensitive, so lowercase `f6`-shaped tokens in test id
  literals count too — use letter-suffixed ids (`grant-owner-six` style).
- The repo's Marten/Wolverine patterns in training data are often older majors
  — check the actual APIs in the current `.csproj`; follow the ADRs, not
  memory.
- **Open questions are asked, not decided.** A `// TODO ❓` is a question for
  Per: stop at it and ask. Don't resolve it "per the don't-pause rule".
- Gates: `pwsh tools/check.ps1 -Fast` red set identical to baseline (stash and
  re-run, don't assume — baseline is web, docs, code);
  `python3 tools/society/society-measure.py --check` and
  `python3 tools/ux/ux-measure.py --check` exit 0. If `docs/dev/code-map.md`
  goes stale (devx `code-map` rule), regenerate with
  `pwsh tools/devx/code-map.ps1` and commit it with the unit.

## Files to read first

- `src/Kumunita.Core/Authorization/IActingAuthorship.cs` + `ActingAuthorship.cs`
  — the seam F02 landed (its XML docs own the pair semantics).
- `src/Kumunita.Core/Announcements/AnnouncementService.cs` (the create lane at
  :336) + `AnnouncementService.Comments.cs` (the comment create lane at :166,
  the private `ResolveActedById` at :212).
- `src/Kumunita.Core/Events/EventService.cs` (`ResolveActedById` at :1363) +
  `EventRsvpGuardianService.cs` (the `RsvpAsync` write site at :214, the
  private `ResolveActedById` at :303).
- `src/Kumunita.Core/Inventory/InventoryService.cs` (the `CheckOutAsync` write
  site at :425, the private `ResolveActedById` at :532).
- `src/Kumunita.Core/UserInfo/HelperScope.cs` — the closed action-id vocabulary
  (`post`, `comment`, `rsvp`, `inventory.checkout`).
- `tests/Kumunita.Core.Tests/Posts/ActedByIdWriteLaneTestsBatch2.cs` — the
  pair-shape tests whose assertions F04 flips;
  `tests/Kumunita.Core.Tests/Authorization/ActingAuthorshipTests.cs` — the
  seam's contract test (namespace `Kumunita.Core.Tests`, type aliases — do not
  name a test namespace `Authorization`).
- `docs/adr/0308-managed-accounts-and-helpers.md` — D3 (scope), D4 (the pair),
  D9 (the marker).
- The plan's "The units" table, F04 row, and "Rules for every F unit".

## Done when

1. The announcements + comments, events + RSVPs, and inventory check-out lanes
   store the FD2 pair while acting (`AuthorId` = managed, `ActedById` =
   helper); the unticked-action refusal test is green; the no-marker tests stay
   green.
2. These families' private `ResolveActedById` copies are deleted (grep: 0 left
   in `Announcements/`, `Events/`, `Inventory/`; the Projects + Messaging
   families' copies remain for F05–F06).
3. Author-only checks in the touched lanes go through `IsAuthorAsync`.
4. `pwsh tools/check.ps1 -Fast` red set identical to baseline; both measure
   gates exit 0; `tools/devx/devx-check.ps1` green.

## Commit

    fix(events,announcements,inventory): lanes through the IActingAuthorship seam — FD2 pair, scope refusal at the write seam (IMPROVE-SOCIETY F04)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). In the body: the commit you started from, the
`ResolveActedById` counts before/after, the flipped test assertions, and how
the tests failed before the lanes changed.

After the commit, stamp this file's front matter `landed: <hash>` and commit
that stamp (the lane's convention). Then the next unit in the plan's order is
**F05** (projects, boards, to-dos, to-do comments — `ProjectsStore`,
`ProjectService`, `BoardService`, `TodoService`, `TodoCommentService`) — its
prompt is a separate file; do not start it here.
