---
id: f02-prompt
title: "Prompt: IMPROVE-SOCIETY F02 — the IActingAuthorship seam"
tier: archive
kind: plan
status: proposed
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-fix.md
  - docs/adr/0308-managed-accounts-and-helpers.md
lane: improve-society-fix
updated: 2026-12-16
landed: ed6f1b2f
---

> **Abstract:** copy-ready prompt for a fresh-context agent implementing
> IMPROVE-SOCIETY **F02**, the second unit of the fix round: the one
> shared Core seam `IActingAuthorship` that resolves the acting-as author
> pair `(AuthorId, ActedById)` and enforces the live grant's scope via
> `CanActForAsync`. It replaces the eight private `ResolveActedById`
> copies — the seam F02 builds, F03–F06 use. One commit, test-first.
> **Who is it for:** the second coding agent of the fix round.
> **When to read the rest:** when starting F02 — read this whole file,
> then the plan's "Rules for every F unit" section.

# Fresh-context prompt: IMPROVE-SOCIETY F02

You are working in the Kumunita repository (`.NET 10`; Marten + Wolverine;
server-rendered Razor). Start from `development` and **note the commit you
start from** — the plan is measured from `5b19ea6f`; F01 landed as
`3abdf2f8` (the always-on grant fallback removed, no marker ⇒ no grant), so
`development` has moved. Your baseline is whatever `development` is at the
time you start; say so in the commit body.

The plan is [`plan-improve-society-fix.md`](plan-improve-society-fix.md).
The fix round closes the scale-A seams where the lane's parts meet:
identity → grant → acting-as → authorization → author pair → byline →
inbox. **F01 is landed.** Your unit is F02: the one shared Core seam
`IActingAuthorship` (plan FD3) that resolves the acting-as author pair and
enforces the live grant's scope. F02 builds the seam; **F03–F06 use it** —
you do not touch the lanes.

## What the seam is (plan FD3)

One Core seam `IActingAuthorship` resolves the pair, checks the live
grant's scope via `CanActForAsync`, and audits a refusal. It replaces the
**eight private `ResolveActedById` copies** currently scattered across Core
(the copies are the verification's finding S2: the pair is stored inverted
against ADR 0308 D4 — `AuthorId` = helper, `ActedById` = managed).

The pair contract is **FD2 / ADR 0308 D4 as written**: while acting,
`AuthorId` = the managed account, `ActedById` = the helper. Not acting gives
`(actor, null)`. The existing private copies already store this pair shape
(they read `ActedById` = the acting-as owner); what they are missing is the
**scope check** — they trust the Web layer's authorization gate instead of
checking the live grant at the write seam. Your seam must not.

## The unit

- **Build `IActingAuthorship` in Core** (suggested home: `Authorization/`,
  next to `IActingAsContext.cs`; register it in the owning context's
  `DependencyInjection.cs`). Surface, per the plan's F02 row:
  - `ResolveAsync(actorId, actionId, ct)` → `(AuthorId, ActedById)`:
    - **not acting** (no marker, or the marker equals the actor): `(actor, null)`;
    - **acting and in scope**: `(managedAccount, helper)` — the managed
      account is the author, the helper is recorded as having acted;
    - **acting and out of scope**: throws `UnauthorizedAccessException`.
      `CanActForAsync` writes the refusal audit row — verify that posture
      in `UserInfoService.CanActForAsync` (`:176`), don't re-implement it.
  - `IsAuthorAsync(docAuthorId, actorId)` — the author-only-edit check
    (the post-edit / reply-edit lanes, ADR 0014/0016). Decide whether it
    compares against the resolved `AuthorId` or the actor, and record the
    choice in the commit body.
- **The eight private `ResolveActedById` copies stay for now** — F03–F06
  replace them lane by lane. Grep them to enumerate (currently:
  `PostService`, `GroupPostService`, `AnnouncementService`,
  `AnnouncementService.Comments`, `EventService`, `EventRsvpGuardianService`,
  `InventoryService`, `MessagingService`, `GroupMessagingService`, plus the
  Projects family — the count in the plan is 8 files; report the real count
  in the commit body if it differs).
- **Scope check semantics**: while acting, the write seam must call
  `CanActForAsync(helper, managed, actionId)` with the **closed helper
  action id** from `HelperScope` (`HelperScope.cs` — constants, not free
  strings). An unticked action (e.g. a narrowed grant without `post`) must
  refuse with `UnauthorizedAccessException` + the audit row. The lane's
  existing "in scope by the time the lane runs" comments are exactly the
  assumption F02 invalidates — your seam re-checks the live grant per call
  (invariant C-4).

## The test-first rule (this is the lens of the whole round)

**Each unit's test crosses the seam it fixes.** F02's unit table says:
*tests: 3 resolve paths + refusal audit row + edit check.* Write them FIRST
and watch them fail against the unfixed code (the seam does not exist yet —
the tests should fail to compile/run, then pass once the seam lands):

1. **Resolve path 1 — not acting**: no marker ⇒ `(actor, null)`.
2. **Resolve path 2 — acting, in scope**: marker set, grant live and in
   scope ⇒ `(managed, helper)` — note this is the pair the plan's FD2
   fixes (the verification found the lanes store it inverted; your seam's
   unit test pins the correct shape now, so F03–F06 have something to
   conform to).
3. **Resolve path 3 — acting, out of scope**: marker set, grant's scope
   lacks the action ⇒ `UnauthorizedAccessException` **and** the refusal
   audit row exists (`CanActForAsync`'s posture — verify what row shape it
   writes and assert that).
4. **Edit check**: `IsAuthorAsync` true for the author, false for a
   stranger.

A model-only or partial-only test does not count as Done.

## Rules (from the plan — they apply to every F unit)

- Start from `development`, note the commit you started from, **one commit per unit**.
- ≤ ~5 files plus tests. Each prompt names the files to read first; read only those.
- **Cite ADR 0308 in code comments, never unit codes.** The lane-code ratchet is `tools/devx/devx-check.ps1` — run it and keep it green.
- The repo's Marten/Wolverine patterns in training data are often older majors — check the actual APIs in the current `.csproj`; follow the ADRs, not memory.
- **Open questions are asked, not decided.** A `// TODO ❓` is a question for Per: stop at it and ask. Don't resolve it "per the don't-pause rule".
- Gates: `pwsh tools/check.ps1 -Fast` red set identical to baseline (stash and re-run, don't assume); `python3 tools/society/society-measure.py --check` and `python3 tools/ux/ux-measure.py --check` exit 0.

## Files to read first

- `src/Kumunita.Core/Authorization/IActingAsContext.cs` — the marker seam F02 reads.
- `src/Kumunita.Core/UserInfo/IUserInfoService.cs` — `CanActForAsync` (:110), `GetActiveGrantForOwnerAsync` (:61).
- `src/Kumunita.Core/UserInfo/UserInfoService.cs` — `CanActForAsync` implementation (:176) — its refusal-audit posture.
- `src/Kumunita.Core/UserInfo/HelperScope.cs` — the closed action-id vocabulary; the scope check takes its ids from here.
- One private copy as the shape reference: `src/Kumunita.Core/Posts/GroupPostService.cs:142` (`ResolveActedById`) — the pair it already records, and the scope check it does *not*.
- `tests/Kumunita.Core.Tests/Posts/ActedByIdWriteLaneTests.cs` — the pair-shape tests F03 will extend; F02's unit tests live beside them (e.g. `tests/Kumunita.Core.Tests/Authorization/`).
- `docs/adr/0308-managed-accounts-and-helpers.md` — D3 (scope, Never set), D4 (the pair + "· via" display), D9 (the marker).
- The plan's "The units" table, F02 row, and "Rules for every F unit".

## Done when

1. `IActingAuthorship` exists in Core, DI-registered, with the four tests above **green** (written first, observed failing against code without the seam).
2. The resolve paths pin the FD2 pair: acting ⇒ `(managed, helper)`; not acting ⇒ `(actor, null)`; out of scope ⇒ refusal + audit row.
3. No lane uses it yet (that is F03–F06) — but the seam compiles, is registered, and its unit tests pass.
4. `pwsh tools/check.ps1 -Fast` red set identical to baseline; both measure gates exit 0; `tools/devx/devx-check.ps1` green.

## Commit

    fix(authorization): the IActingAuthorship seam — one resolve + scope check replacing the private copies (IMPROVE-SOCIETY F02)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). In the body: the commit you started from,
the real count of `ResolveActedById` copies you found, the
`IsAuthorAsync` semantics you chose, and how the tests failed before the
seam existed.

After the commit, stamp this file's front matter `landed: <hash>` and
commit that stamp (the lane's convention). Then the next unit in the
plan's order is **F03** (posts lanes through the seam) — its prompt is a
separate file; do not start it here.
