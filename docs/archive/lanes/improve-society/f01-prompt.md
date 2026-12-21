---
id: f01-prompt
title: "Prompt: IMPROVE-SOCIETY F01 — no marker ⇒ no grant"
tier: archive
kind: plan
status: proposed
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-fix.md
  - docs/adr/0308-managed-accounts-and-helpers.md
lane: improve-society-fix
updated: 2026-12-16
landed: 3abdf2f8
---

> **Abstract:** copy-ready prompt for a fresh-context agent implementing
> IMPROVE-SOCIETY **F01**, the first unit of the fix round: the always-on
> grant fallback in `AuthorizationService.ResolveActiveGrantAsync` is
> removed, so a helper or guardian who has **not** switched into acting-as
> keeps their own standing (ADR 0308 D9 as written). One commit, one
> test-first: the plan's integration test that fails on the unfixed code.
> **Who is it for:** the first coding agent of the fix round.
> **When to read the rest:** when starting F01 — read this whole file,
> then the plan's "Rules for every F unit" section.

# Fresh-context prompt: IMPROVE-SOCIETY F01

You are working in the Kumunita repository (`.NET 10`; Marten + Wolverine;
server-rendered Razor). Start from `development` and **note the commit you
start from** — the plan is measured from `5b19ea6f`; if `development` has
moved, your baseline may differ and you say so in the commit body.

The plan is [`plan-improve-society-fix.md`](plan-improve-society-fix.md).
An independent verification found the lane's central linkage broken at
several seams: the acting-as switch still falls back to an always-on grant,
the author pair is stored inverted, scope narrowing is never enforced. Your
unit is the first fix: **no acting-as marker ⇒ no grant**.

## The finding you are fixing (S1)

`AuthorizationService.ResolveActiveGrantAsync` (`src/Kumunita.Core/Authorization/AuthorizationService.cs`, around :596-612) resolves a grant in two forms:

- with a marker (`actingAs?.ActingAsOwnerId` set — the user switched into acting-as), the named-owner form: `GetActiveGrantForOwnerAsync(actorId, ownerId)` — correct;
- **without a marker, it falls back to `userInfoService.GetActiveGrantAsync(actorId)`** — the "always-on read": a helper's or guardian's *own* active grant is applied to every request they make, even though they never switched. That is the bug: **a grant should only take effect while the acting-as marker says so** (ADR 0308 D9 as written; the plan's FD1 — "The pre-lane always-on read is removed, not kept as a fallback").

The plan flags this as S1 and states it plainly: *the verifying session had no .NET SDK, so **S1 is a strong reading of the code that F01's first test must confirm** before the fix lands.* Confirm it with the failing test below; if the code at `5b19ea6f` somehow does not have the fallback, stop and report instead of inventing work.

## The unit

- `ResolveActiveGrantAsync` returns **null** when there is no acting-as marker. Delete the always-on fallback branch.
- While acting (marker set), the named-owner form stays exactly as it is.
- Update the affected tests to set a marker where they relied on the fallback: `G10_DelegateWithoutReadDenied` (`tests/Kumunita.Core.Tests/Posts/GroupPostServiceTests.cs:~372`), `GE10_DelegateWithoutReadDenied` (`tests/Kumunita.Core.Tests/Authorization/GroupEventServiceTests.cs:~339`), and `ActingAsGrantResolutionTests` #8–9 (`tests/Kumunita.Core.Tests/UserInfo/ActingAsGrantResolutionTests.cs`) **if** the plan's reading holds — check what those tests actually assert before changing them. Note: the plan names the *file* `ActingAsGrantResolutionTests`; verify the test identities there before editing.
- `GetActiveGrantAsync` (`IUserInfoService.cs:37`, `UserInfoService.cs:117`): **keep it for the menu only, or delete it if unused.** Grep for callers after your change. If no read path calls it any more, prefer deleting it (and its tests' assumptions) over leaving a dead always-on form behind — but if the switch menu or anything else genuinely still uses it, keep it with a comment saying what may call it. Record which you chose in the commit body.
- After your change there must be **no read path that grants standing without the marker**. Verify by grep, not by reading alone: the fallback's removal should make any such path visibly fail.

## The test-first rule (this is the lens of the whole round)

**Each unit's test crosses the seam it fixes.** Write the test FIRST and watch it fail on the unfixed code:

1. Write the plan's integration test: **a guardian adds a no-email child (a grant is created), then the guardian reads a post in their *own* restricted group and their own draft — both must be allowed.** On the unfixed code the fallback gives the guardian the child's grant standing, which should break (or at least change) the read decision — observe the failure and record how it fails in the commit body; that observation is your confirmation of S1.
2. Then fix `ResolveActiveGrantAsync`, update the tests the plan names, and get everything green.

A model-only or partial-only test does not count as Done.

## Rules (from the plan — they apply to every F unit)

- Start from `development`, note the commit you started from, **one commit per unit**.
- ≤ ~5 files plus tests. Each prompt names the files to read first; read only those.
- **Cite ADR 0308 in code comments, never unit codes.** The lane-code ratchet is `tools/devx/devx-check.ps1` — run it and keep it green.
- The repo's Marten/Wolverine patterns in training data are often older majors — check the actual APIs in the current `.csproj`; follow the ADRs, not memory.
- **Open questions are asked, not decided.** A `// TODO ❓` is a question for Per: stop at it and ask. Don't resolve it "per the don't-pause rule".
- Gates: `pwsh tools/check.ps1 -Fast` red set identical to baseline (stash and re-run, don't assume); `python3 tools/society/society-measure.py --check` and `python3 tools/ux/ux-measure.py --check` exit 0.

## Files to read first

- `src/Kumunita.Core/Authorization/AuthorizationService.cs` — :160-190 (`DecideGroupAsync`), :590-612 (`ResolveActiveGrantAsync`), and the `ActorContext` construction around :578-609.
- `tests/Kumunita.Core.Tests/UserInfo/ActingAsGrantResolutionTests.cs` — :200-270 (tests #8–9).
- `docs/adr/0308-managed-accounts-and-helpers.md` — D9 (the acting-as marker is a data-protected cookie, never an identity claim).
- The plan's "The units" table, F01 row, and "Rules for every F unit".

## Done when

1. The integration test (guardian keeps their own standing; own-group read and own-draft read both allowed) is **green**, and you observed it red before the fix.
2. No read path calls the always-on form: `GetActiveGrantAsync` is either deleted or kept-with-comment-for-the-menu; `ResolveActiveGrantAsync` has no no-marker fallback.
3. `G10_DelegateWithoutReadDenied`, `GE10_DelegateWithoutReadDenied`, and any updated `ActingAsGrantResolutionTests` cases set a marker where needed and are green.
4. `pwsh tools/check.ps1 -Fast` red set identical to baseline; both measure gates exit 0.

## Commit

    fix(authorization): no acting-as marker ⇒ no grant — the always-on fallback removed (IMPROVE-SOCIETY F01)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). In the body: the commit you started from,
the S1 confirmation (how the new test failed before the fix), which tests
you updated, and your `GetActiveGrantAsync` keep/delete decision.

After the commit, stamp this file's front matter `landed: <hash>` and
commit that stamp (the lane's convention). Then the next unit in the
plan's order is **F02** (`IActingAuthorship` seam) — its prompt is a
separate file; do not start it here.
