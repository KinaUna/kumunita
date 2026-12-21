---
id: f03-prompt
title: "Prompt: IMPROVE-SOCIETY F03 — posts lanes through the IActingAuthorship seam"
tier: archive
kind: plan
status: proposed
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-fix.md
  - docs/adr/0308-managed-accounts-and-helpers.md
lane: improve-society-fix
updated: 2026-12-16
landed: f982af6c
---

> **Abstract:** copy-ready prompt for a fresh-context agent implementing
> IMPROVE-SOCIETY **F03**, the third unit of the fix round: the posts lanes
> (community posts, community + group replies, group posts) go through the
> shared `IActingAuthorship` seam, the private `ResolveActedById` copies in
> the posts family are deleted, and the stored author pair becomes the FD2
> shape (`AuthorId` = managed, `ActedById` = helper while acting). One
> commit, test-first.
> **Who is it for:** the third coding agent of the fix round.
> **When to read the rest:** when starting F03 — read this whole file, then
> the plan's "Rules for every F unit" section.

# Fresh-context prompt: IMPROVE-SOCIETY F03

You are working in the Kumunita repository (`.NET 10`; Marten + Wolverine;
server-rendered Razor). Start from `development` and **note the commit you
start from** — F02 landed as `ed6f1b2f` (the `IActingAuthorship` seam:
`ResolveAsync` / `IsAuthorAsync`, DI-registered in the Authorization
module), stamped as `b01ca546`. Your baseline is whatever `development` is
at the time you start; say so in the commit body.

The plan is [`plan-improve-society-fix.md`](plan-improve-society-fix.md).
**F01 and F02 are landed.** Your unit is F03 (plan's units table, F03 row):
the posts lanes go through the seam — community posts, community + group
replies, group posts. You delete the posts family's private
`ResolveActedById` copies; the other families' copies stay (F04–F06).

## What changes (plan FD2 / ADR 0308 D4 as written)

While a helper acts for a managed account, the posts lanes must store the
**FD2 pair**: `AuthorId` = the managed account, `ActedById` = the helper.
The existing batch-1 lane tests pin the **inverted** shape
(`AuthorId` = actor/helper, `ActedById` = managed) — that shape is the
verification's finding S2; F03 flips it. The seam's unit test
(`ActingAuthorshipTests`) already pins the correct pair shape — conform to
it.

- **`PostService`** (community-post create, the lane-neutral reply lane, and
  the group-post create method if it has its own copy) and
  **`GroupPostService`**: inject `IActingAuthorship` (optional-constructor
  shape, like the existing `IActingAsContext?` parameter — additive, CS1736
  shape preserved) and replace the write-time pair:
  - the write path calls `ResolveAsync(actorId, <closed action id>, ct)`
    with the action id from `HelperScope.HelperActionId` (constants, never
    free strings — `post` for the post lanes, `reply` for the reply lane);
  - while acting + in scope the stored pair is `(managed, helper)`; while
    acting + **out of scope** the seam throws `UnauthorizedAccessException`
    + writes the refusal audit row — the lane must **not** swallow it;
  - not acting keeps `(actor, null)` — unchanged behaviour.
- **The private `ResolveActedById` copies in the posts family are deleted**
  (F03's grep-clean target is the posts family only; `AnnouncementService*`,
  `EventService`, `EventRsvpGuardianService`, `InventoryService`,
  `MessagingService`, `GroupMessagingService`, `ProjectsStore` stay for
  F04–F06). Grep `ResolveActedById` before and after and record both counts
  in the commit body.
- **Author-only checks** (post-edit / reply-edit lanes, ADR 0014/0016):
  where a posts lane compares the actor against the stored author to decide
  "may this actor edit that?", use `IsAuthorAsync` (it compares against the
  **recorded** author id — read its XML doc for the chosen semantics). Do
  not re-open the pair-shape question here; the seam owns it.
- The lanes' "in scope by the time the lane runs" comments are the
  assumption F02 invalidated — the seam re-checks the live grant per call
  (invariant C-4). Update or remove those comments in the touched lanes.

## The test-first rule (this is the lens of the whole round)

Write the failing tests FIRST, watch them fail against the unfixed lanes,
then land. The plan's F03 row's done-when is: *acting post: `AuthorId` =
managed, `ActedById` = helper; unticked `post` → refused.* Concretely:

1. **Acting post (and group post, and reply):** with a live in-scope grant,
   the stored pair is `AuthorId` = managed, `ActedById` = helper (the FD2
   flip of the existing `ActedByIdWriteLaneTests` assertions).
2. **Unticked action refused:** a narrowed grant without `post` (use
   `UserInfoService.CreateGrantAsync(..., scope: [read])`) makes the
   acting post lane throw `UnauthorizedAccessException`, and the
   `delegation.resolve` / Deny / Delegation refusal row exists.
3. **No marker ⇒ unchanged:** `(actor, null)` on every posts lane (the
   existing no-switch tests must stay green — they pin the no-marker
   posture, which F03 does not change).
4. Extend `tests/Kumunita.Core.Tests/Posts/ActedByIdWriteLaneTests.cs`
   (the pair-shape tests F03 flips) — same harness (fresh scratch Postgres
   DB per test, `ApplyAllConfiguredChangesToDatabaseAsync`).

A model-only or partial-only test does not count as Done.

## Rules (from the plan — they apply to every F unit)

- Start from `development`, note the commit you started from, **one commit per unit**.
- ≤ ~5 files plus tests. Each prompt names the files to read first; read only those.
- **Cite ADR 0308 in code comments, never unit codes.** The lane-code ratchet is `tools/devx/devx-check.ps1` — run it and keep it green. Note: its Select-String is case-insensitive, so lowercase `f6`-shaped tokens in test id literals count too — use letter-suffixed ids (`grant-owner-six` style).
- The repo's Marten/Wolverine patterns in training data are often older majors — check the actual APIs in the current `.csproj`; follow the ADRs, not memory.
- **Open questions are asked, not decided.** A `// TODO ❓` is a question for Per: stop at it and ask. Don't resolve it "per the don't-pause rule".
- Gates: `pwsh tools/check.ps1 -Fast` red set identical to baseline (stash and re-run, don't assume — baseline is web, docs, code); `python3 tools/society/society-measure.py --check` and `python3 tools/ux/ux-measure.py --check` exit 0. If `docs/dev/code-map.md` goes stale (devx `code-map` rule), regenerate with `pwsh tools/devx/code-map.ps1` and commit it with the unit.

## Files to read first

- `src/Kumunita.Core/Authorization/IActingAuthorship.cs` + `ActingAuthorship.cs` — the seam F02 landed (its XML docs own the pair semantics).
- `src/Kumunita.Core/Posts/PostService.cs` — the community-post / reply / group-post write paths (`ResolveActedById` at :675; the `ActedById = ResolveActedById(actorId)` sites at :533, :890).
- `src/Kumunita.Core/Posts/GroupPostService.cs` — `ResolveActedById` at :142, the write site at :384.
- `src/Kumunita.Core/UserInfo/HelperScope.cs` — the closed action-id vocabulary (`post`, `reply`).
- `tests/Kumunita.Core.Tests/Posts/ActedByIdWriteLaneTests.cs` — the pair-shape tests whose assertions F03 flips; `tests/Kumunita.Core.Tests/Authorization/ActingAuthorshipTests.cs` — the seam's contract test (namespace `Kumunita.Core.Tests`, type aliases — do not name a test namespace `Authorization`).
- `docs/adr/0308-managed-accounts-and-helpers.md` — D3 (scope), D4 (the pair), D9 (the marker).
- The plan's "The units" table, F03 row, and "Rules for every F unit".

## Done when

1. The posts lanes store the FD2 pair while acting (`AuthorId` = managed, `ActedById` = helper); the unticked-action refusal test is green; the no-marker tests stay green.
2. The posts family's private `ResolveActedById` copies are deleted (grep: 0 left in `Posts/`; the other families' copies remain for F04–F06).
3. Author-only edit checks in the touched posts lanes go through `IsAuthorAsync`.
4. `pwsh tools/check.ps1 -Fast` red set identical to baseline; both measure gates exit 0; `tools/devx/devx-check.ps1` green.

## Commit

    fix(posts): posts lanes through the IActingAuthorship seam — FD2 pair, scope refusal at the write seam (IMPROVE-SOCIETY F03)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). In the body: the commit you started from,
the `ResolveActedById` counts before/after, the flipped test assertions, and
how the tests failed before the lanes changed.

After the commit, stamp this file's front matter `landed: <hash>` and
commit that stamp (the lane's convention). Then the next unit in the plan's
order is **F04** (announcements + comments, events + RSVPs, inventory) —
its prompt is a separate file; do not start it here.
