---
id: f06-prompt
title: "Prompt: IMPROVE-SOCIETY F06 — messages + group messages through the IActingAuthorship seam"
tier: archive
kind: plan
status: proposed
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-fix.md
  - docs/adr/0308-managed-accounts-and-helpers.md
lane: improve-society-fix
updated: 2026-12-17
landed: e061b338
---

> **Abstract:** copy-ready prompt for a fresh-context agent implementing
> IMPROVE-SOCIETY **F06**, the sixth and last unit of the fix round: the
> messages / group-messages lanes go through the shared `IActingAuthorship`
> seam, the Messaging family's private `ResolveActedById` copies are deleted,
> and the stored sender pair becomes the FD2 shape (`SenderId` = managed,
> `ActedById` = helper while acting). One commit, test-first. F06 closes the
> whole Core grep: after F06 **no `ResolveActedById` remains in Core except
> the no-seam `ResolveActedByIdFallback` helpers** — the seam owns the pair
> everywhere.
> **Who is it for:** the sixth coding agent of the fix round.
> **When to read the rest:** when starting F06 — read this whole file, then
> the plan's "Rules for every F unit" section.

# Fresh-context prompt: IMPROVE-SOCIETY F06

You are working in the Kumunita repository (`.NET 10`; Marten + Wolverine;
server-rendered Razor). Start from `development` and **note the commit you
start from** — F05 landed as `38a44e55` (the projects / boards / to-dos /
to-do-comments lanes through the seam), stamped as `0071cb88`. Your baseline
is whatever `development` is at the time you start; say so in the commit body.

The plan is [`plan-improve-society-fix.md`](plan-improve-society-fix.md).
**F01–F05 are landed.** Your unit is F06 (plan's units table, F06 row):
messages + group messages. You delete the Messaging family's private
`ResolveActedById` copies — the **last** ones in Core.

## What changes (plan FD2 / ADR 0308 D4 as written)

While a helper acts for a managed account, these lanes must store the **FD2
pair**: `SenderId` = the managed account, `ActedById` = the helper. The shape
is already pinned by the F03–F05 flipped `ActedByIdWriteLaneTests*` suites and
the seam's `ActingAuthorshipTests` — conform to them.

- **The Messaging cluster** — `MessagingService` (the private
  `ResolveActedById` at :473 + its constructor + the send-lane write site at
  :359) and `GroupMessagingService` (the private `ResolveActedById` at :648 +
  its constructor + the send-lane write site at :513). Replace with the
  F03/F04/F05 shape:
  - inject `IActingAuthorship` (optional-constructor shape, like the existing
    `IActingAsContext?` parameter — additive, CS1736 shape preserved) on each
    service;
  - the send write paths call `ResolveAsync(actorId, <closed action id>, ct)`
    with the action id from `HelperScope.HelperActionId` (constants, never
    free strings — the message lane takes `message`);
  - while acting + in scope the stored pair is `(managed, helper)` — i.e.
    `SenderId` = the managed account, `ActedById` = the helper; while acting +
    **out of scope** the seam throws `UnauthorizedAccessException` + writes
    the refusal audit row — the lane must **not** swallow it;
  - not acting keeps `(actor, null)` — unchanged behaviour. Keep the
    no-seam `ResolveActedByIdFallback` shape the F03–F05 lanes use, so the
    legacy positional test constructions keep compiling and behaving.
- **The private `ResolveActedById` copies are deleted** (F06's grep-clean
  target: the whole of `src/Kumunita.Core/`). Grep `ResolveActedById` before
  and after and record both counts in the commit body. After F06 the only
  remaining occurrences are the `ResolveActedByIdFallback` no-seam helpers
  (they are not the deleted anti-pattern) and doc-comment mentions of the
  deleted copies.
- **Thread participation follows `SenderId`** (plan F06 row: "a reply to a
  message sent 'as Ingrid' lands in Ingrid's thread") — the send lane's
  participant check reads the conversation's participant ids; with the FD2
  pair the *sender* of an acted message is the managed account, so verify the
  lane's participation / thread reads key off the stored `SenderId`, not the
  acting-as marker, and update any comment that assumes otherwise. Do not
  re-open the pair-shape question; the seam owns it.
- The lanes' "in scope by the time the lane runs" comments are the assumption
  F02 invalidated — the seam re-checks the live grant per call (invariant
  C-4). Update or remove those comments in the touched lanes.
- **DI:** the Messaging / GroupMessaging registrations pass the live scoped
  `IActingAuthorship` (the F05 `Projects/DependencyInjection.cs` shape).

## The test-first rule (this is the lens of the whole round)

Write the failing tests FIRST, watch them fail against the unfixed lanes,
then land. The plan's F06 row's done-when is: *same as F05; the whole Core
grep closes*. Concretely:

1. **Acting message send (1:1 + group):** with a live in-scope grant, the
   stored pair is `SenderId` = managed, `ActedById` = helper.
   `ActedByIdWriteLaneTestsBatch3` already carries the two acting tests
   pinning the **inverted** shape (`SenderId` = actor/helper,
   `ActedById` = managed) — flip them to the FD2 shape and add the matching
   unticked-action refusal tests (the F04/F05 refusal tests are the
   template).
2. **Unticked action refused:** a narrowed grant lacking the action (use
   `UserInfoService.CreateGrantAsync(..., scope: [read])`) makes the acting
   send lane throw `UnauthorizedAccessException`, and the
   `delegation.resolve` / Deny / Delegation refusal row exists.
3. **No marker ⇒ unchanged:** `(actor, null)` on every lane (the existing
   no-switch tests must stay green — they pin the no-marker posture, which
   F06 does not change).
4. Extend / flip the Batch3 pair tests in the same harness (fresh scratch
   Postgres DB per test, `ApplyAllConfiguredChangesToDatabaseAsync`).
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
  Select-String is case-insensitive, so lowercase `f6`-shaped tokens in test
  id literals count too — use letter-suffixed ids (`grant-owner-six` style).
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
  `pwsh tools/devx/code-map.ps1` and commit it with the unit. If a new
  cross-module boundary edge appears in `tools/code/code-check.ps1` output
  (e.g. Messaging→UserInfo:HelperActionId), add the baseline entry with an
  `adr:` reason — the F05 commit is the precedent.

## Files to read first

- `src/Kumunita.Core/Authorization/IActingAuthorship.cs` + `ActingAuthorship.cs`
  — the seam F02 landed (its XML docs own the pair semantics).
- `src/Kumunita.Core/Messaging/MessagingService.cs` (the private
  `ResolveActedById` at :473 + the send-lane write site at :359) and
  `src/Kumunita.Core/GroupMessaging/GroupMessagingService.cs` (the private
  `ResolveActedById` at :648 + the send-lane write site at :513).
- `src/Kumunita.Core/Messaging/DependencyInjection.cs` + the GroupMessaging
  registration — the registration shape to extend.
- `src/Kumunita.Core/UserInfo/HelperScope.cs` — the closed action-id
  vocabulary (`message` is the batch-3 action id).
- The F05 landed shape as the template — `src/Kumunita.Core/Projects/ProjectsStore.cs`
  (the `ResolveAuthorPairAsync` / `IsAuthorAsync` / `ResolveActedByIdFallback`
  trio on the abstract base) and `src/Kumunita.Core/Projects/TodoCommentService.cs`.
- `tests/Kumunita.Core.Tests/Messaging/ActedByIdWriteLaneTestsBatch3.cs` —
  the pair-shape tests F06 flips;
  `tests/Kumunita.Core.Tests/Projects/ActedByIdWriteLaneTestsProjects.cs` —
  the F05-flipped Projects suite (the refusal-test template).
- `docs/adr/0308-managed-accounts-and-helpers.md` — D3 (scope), D4 (the
  pair), D9 (the marker).
- The plan's "The units" table, F06 row, and "Rules for every F unit".

## Done when

1. The messages / group-messages lanes store the FD2 pair while acting
   (`SenderId` = managed, `ActedById` = helper); the unticked-action refusal
   tests are green; the no-marker tests stay green.
2. The Messaging family's private `ResolveActedById` copies are deleted
   (grep: 0 `ResolveActedById` definitions left in `src/Kumunita.Core/`
   except the no-seam `ResolveActedByIdFallback` helpers — the whole Core
   grep closes).
3. Thread participation reads key off the stored `SenderId` (the plan's F06
   row), comments carrying the invalidated "in scope by the time the lane
   runs" assumption are updated.
4. `pwsh tools/check.ps1 -Fast` red set identical to baseline; both measure
   gates exit 0; `tools/devx/devx-check.ps1` green.

## Commit

    fix(messaging): lanes through the IActingAuthorship seam — FD2 pair, scope refusal at the write seam (IMPROVE-SOCIETY F06)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). In the body: the commit you started from,
the `ResolveActedById` counts before/after, the flipped test assertions,
and how the tests failed before the lanes changed.

After the commit, stamp this file's front matter `landed: <hash>` and commit
that stamp (the lane's convention). Then consult the plan's "Suggested order"
for the next unit (the plan lists F09 onward) — its prompt is a separate
file; do not start it here.
