---
id: f05-prompt
title: "Prompt: IMPROVE-SOCIETY F05 — projects, boards, to-dos, to-do comments through the IActingAuthorship seam"
tier: archive
kind: plan
status: proposed
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-fix.md
  - docs/adr/0308-managed-accounts-and-helpers.md
lane: improve-society-fix
updated: 2026-12-16
landed: 38a44e55
---

> **Abstract:** copy-ready prompt for a fresh-context agent implementing
> IMPROVE-SOCIETY **F05**, the fifth unit of the fix round: the projects /
> boards / to-dos / to-do-comments lanes go through the shared
> `IActingAuthorship` seam, the Projects family's private
> `ResolveActedById` copies are deleted, and the stored author pair becomes
> the FD2 shape (`AuthorId` = managed, `ActedById` = helper while acting).
> One commit, test-first. F05's done-when closes the whole Core grep: after
> F05 + F06 no `ResolveActedById` remains in Core except the no-seam
> fallback helpers.
> **Who is it for:** the fifth coding agent of the fix round.
> **When to read the rest:** when starting F05 — read this whole file, then
> the plan's "Rules for every F unit" section.

# Fresh-context prompt: IMPROVE-SOCIETY F05

You are working in the Kumunita repository (`.NET 10`; Marten + Wolverine;
server-rendered Razor). Start from `development` and **note the commit you
start from** — F04 landed as `326572c3` (the announcements + comments,
events + RSVPs, inventory check-out lanes through the seam), stamped as
`4ffb2771`. Your baseline is whatever `development` is at the time you
start; say so in the commit body.

The plan is [`plan-improve-society-fix.md`](plan-improve-society-fix.md).
**F01–F04 are landed.** Your unit is F05 (plan's units table, F05 row):
projects, boards, to-dos, to-do comments. You delete the Projects family's
private `ResolveActedById` copies; Messaging / GroupMessaging stay (F06).

## What changes (plan FD2 / ADR 0308 D4 as written)

While a helper acts for a managed account, these lanes must store the **FD2
pair**: `AuthorId` = the managed account, `ActedById` = the helper. The
shape is already pinned by the F03-flipped `ActedByIdWriteLaneTests`, the
F04-flipped `ActedByIdWriteLaneTestsBatch2`, and the seam's
`ActingAuthorshipTests` — conform to them.

- **The Projects cluster** — `ProjectsStore` (the abstract base: its
  protected `ResolveActedById` at :84 + its constructor), `ProjectService`
  (the create write sites at :218 and :419), `BoardService` (:361),
  `TodoService` (:478), `TodoCommentService` (:95). The base class is the
  interesting one: the private copies live there **once** (`protected
  ResolveActedById`), so F05's grep-clean target is `ProjectsStore`'s copy
  plus every call site. Replace with the F03/F04 shape:
  - inject `IActingAuthorship` (optional-constructor shape, like the existing
    `IActingAsContext?` parameter — additive, CS1736 shape preserved) on
    `ProjectsStore` and forward it from each concrete service's constructor;
  - the write paths call `ResolveAsync(actorId, <closed action id>, ct)`
    with the action id from `HelperScope.HelperActionId` (constants, never
    free strings — authoring actions take `post`, the to-do comment lane
    takes `comment`);
  - while acting + in scope the stored pair is `(managed, helper)`; while
    acting + **out of scope** the seam throws `UnauthorizedAccessException`
    + writes the refusal audit row — the lane must **not** swallow it;
  - not acting keeps `(actor, null)` — unchanged behaviour. Keep the
    no-seam `ResolveActedByIdFallback` shape the F03/F04 lanes use, so the
    legacy positional test constructions keep compiling and behaving.
- **The private `ResolveActedById` copies in the Projects family are
  deleted** (F05's grep-clean target: `Projects/`). Grep `ResolveActedById`
  before and after and record both counts in the commit body. After F05 the
  only remaining copies are `MessagingService` / `GroupMessagingService`
  (F06) — plus the `ResolveActedByIdFallback` no-seam helpers, which stay
  (they are not the deleted anti-pattern).
- **Author-only checks** where a lane compares the actor against the stored
  author to decide "may this actor edit/delete that?" use `IsAuthorAsync`
  (it compares against the **recorded** author id — read its XML doc). Do
  not re-open the pair-shape question here; the seam owns it.
- The lanes' "in scope by the time the lane runs" comments are the assumption
  F02 invalidated — the seam re-checks the live grant per call (invariant
  C-4). Update or remove those comments in the touched lanes (the
  `ProjectsStore.ResolveActedById` XML doc carries it).
- **DI:** the Projects registration passes the live scoped `IActingAuthorship`
  (the F03/F04 `DependencyInjection.cs` shape).

## The test-first rule (this is the lens of the whole round)

Write the failing tests FIRST, watch them fail against the unfixed lanes,
then land. The plan's F05 row's done-when is: *same; no `ResolveActedById`
left in Core (grep)*. Concretely:

1. **Acting to-do comment / todo / board / project write:** with a live
   in-scope grant, the stored pair is `AuthorId` = managed, `ActedById` =
   helper. `ActedByIdWriteLaneTestsBatch2` already carries an
   `CreateTodoCommentAsync_WhileActing_StoresBothIds` test pinning the
   **inverted** shape (`AuthorId` = actor/helper) — flip it to the FD2
   shape and add the matching unticked-action refusal test (the F04
   refusal tests are the template).
2. **Unticked action refused:** a narrowed grant lacking the action (use
   `UserInfoService.CreateGrantAsync(..., scope: [read])`) makes the acting
   lane throw `UnauthorizedAccessException`, and the `delegation.resolve` /
   Deny / Delegation refusal row exists.
3. **No marker ⇒ unchanged:** `(actor, null)` on every lane (the existing
   no-switch tests must stay green — they pin the no-marker posture, which
   F05 does not change).
4. Extend / flip the Projects-family pair tests in the same harness (fresh
   scratch Postgres DB per test, `ApplyAllConfiguredChangesToDatabaseAsync`).
   Do not name a test namespace `Authorization` (the CS0234 shadow trap —
   the `ActingAuthorshipTests` file documents it).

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
- `src/Kumunita.Core/Projects/ProjectsStore.cs` (the base class: the
  protected `ResolveActedById` at :84 + the constructor) + the four concrete
  services' write sites: `ProjectService.cs` (:218, :419), `BoardService.cs`
  (:361), `TodoService.cs` (:478), `TodoCommentService.cs` (:95).
- `src/Kumunita.Core/Projects/DependencyInjection.cs` — the registration
  shape to extend.
- `src/Kumunita.Core/UserInfo/HelperScope.cs` — the closed action-id
  vocabulary (`post`, `comment`, `rsvp`, `inventory.checkout`).
- The F03/F04 landed shape as the template — `src/Kumunita.Core/Posts/PostService.cs`
  (the `ResolveAuthorPairAsync` / `IsAuthorAsync` / `ResolveActedByIdFallback`
  trio) and `src/Kumunita.Core/Announcements/AnnouncementService.cs`.
- `tests/Kumunita.Core.Tests/Posts/ActedByIdWriteLaneTestsBatch2.cs` — the
  pair-shape tests F05 flips (the to-do comment one);
  `tests/Kumunita.Core.Tests/Authorization/ActingAuthorshipTests.cs` — the
  seam's contract test (do not name a test namespace `Authorization`).
- `docs/adr/0308-managed-accounts-and-helpers.md` — D3 (scope), D4 (the
  pair), D9 (the marker).
- The plan's "The units" table, F05 row, and "Rules for every F unit".

## Done when

1. The projects / boards / to-dos / to-do-comments lanes store the FD2 pair
   while acting (`AuthorId` = managed, `ActedById` = helper); the
   unticked-action refusal tests are green; the no-marker tests stay green.
2. The Projects family's private `ResolveActedById` copies are deleted
   (grep: 0 `ResolveActedById` left in `Projects/` except the no-seam
   `ResolveActedByIdFallback` helpers; Messaging / GroupMessaging's copies
   remain for F06).
3. Author-only checks in the touched lanes go through `IsAuthorAsync`.
4. `pwsh tools/check.ps1 -Fast` red set identical to baseline; both measure
   gates exit 0; `tools/devx/devx-check.ps1` green.

## Commit

    fix(projects): lanes through the IActingAuthorship seam — FD2 pair, scope refusal at the write seam (IMPROVE-SOCIETY F05)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). In the body: the commit you started from,
the `ResolveActedById` counts before/after, the flipped test assertions,
and how the tests failed before the lanes changed.

After the commit, stamp this file's front matter `landed: <hash>` and commit
that stamp (the lane's convention). Then the next unit in the plan's order is
**F06** (messages + group messages — `MessagingService`,
`GroupMessagingService`, `ActedByIdWriteLaneTestsBatch3.cs`) — its prompt is
a separate file; do not start it here.
