---
id: finish-improve-society-fix-prompt
title: "Prompt: IMPROVE-SOCIETY fix round — finish the held close (F99 defects + archive)"
tier: living
kind: plan
status: proposed
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-fix.md
  - docs/archive/lanes/improve-society/improve-society-handoff-notes.md
  - docs/adr/0308-managed-accounts-and-helpers.md
lane: improve-society-fix
updated: 2026-12-21
landed: ca9b3fbe
---

> **Abstract:** copy-ready prompt to finish the IMPROVE-SOCIETY fix
> round. Every F unit landed, but the F99 cold read (`288bceb6`,
> started from `development` `f929142c`) held the close: 5 journeys
> pass, 1 passes with a caveat, 2 fail. This prompt fixes the five
> defects the cold read found, re-runs the journeys that failed,
> archives the fix-round plan and its 20 unit prompts into
> `docs/archive/lanes/improve-society/`, and closes the lane.
> **Who is it for:** whoever picks up the finish round, and the cold
> reader at the end. **When to read the rest:** before starting unit
> G01 — read this whole file, then the F99 verdict section of the
> handoff note, then the plan's "Rules for every F unit" section.

# Finish the IMPROVE-SOCIETY fix round

You are working in the Kumunita repository (`.NET 10`; Marten +
Wolverine; server-rendered Razor). Start from `development` and
**note the commit you start from** — F99 landed as `288bceb6` (stamp
`b82a4bdd`). Your baseline is whatever `development` is at the time
you start; say so in the commit bodies.

The plan is
[`plan-improve-society-fix.md`](plan-improve-society-fix.md). All
units are landed and stamped (F01–F06, F08–F16c, F13, F17, F99;
F07 dropped — FD5). The plan's Definition of Done is met except
item 8: **F99 held the close.** The F99 verdict is appended to the
handoff note (`docs/archive/lanes/improve-society/improve-society-handoff-notes.md`,
"## The F99 cold read"). This round exists to close that gap — no new
features, no scope beyond the five defects below. If a fix needs a
code change the defect list does not cover, stop and ask; do not
improvise a new unit.

## The defects (from the F99 cold read — evidence is the handoff)

| # | Defect | Fixed by |
|---|---|---|
| D1 | Admin queue Approve / Decline / data-request forms post to `/admin/managed-accounts/...` but the controller routes them under `/managed-accounts/admin/managed-accounts/...` — every approval from the UI returns **405** | G01 |
| D2 | RSVP *update* branch (`EventRsvpGuardianService`) mutates an existing row in place without resolving the acting pair — a helper RSVPing for a managed account on an event the helper already RSVPed to writes the helper's row, not the managed account's | G02 |
| D3 | No Web surface calls `CreateManagedChildAsync` — the Guardian index only offers the email-required `AddChild` form, so a no-email child cannot be created from the UI (the upgrade / attach-email lane exists but is unreachable) | G03 |
| D4 | `NarrowGrantAsync` / `RevokeGrantAsync` exist in Core but have no Web caller — the Active helpers table is read-only; scope narrowing is approve-time only | G04 |
| D5 | `% reviewed` is an integer percent over 2946 keys, so fixing 10 strings still reads `0 %` — the translator journey's "passes when" is not observable | G05 |

## The units

One commit per unit, in order. Each prompt names the files to read
first — read only those, plus the F99 verdict section of the handoff
note and the plan's Rules section.

### G01 — Fix the admin queue form actions (D1)

`AdminManagedAccounts.cshtml` posts four forms to the wrong base
path. Fix all four (`approve`, `decline`, `data-requests/{id}/export`,
`data-requests/{id}/delete`) to the controller's real routes.
**Test that crosses the seam:** a render or integration test that
submits the approve form *as rendered* (not a hand-built POST to the
correct URL) and asserts the account + grant land. Do not change the
controller routes — the tests already pin them.

### G02 — Resolve the acting pair on the RSVP update branch (D2)

In `EventRsvpGuardianService.RsvpAsync`, the `else` branch (existing
row) must resolve the pair through `IActingAuthorship` and move the
row to the resolved author when acting — a helper's row is not the
managed account's. Preserve the last-write-wins upsert and the
guardian-notification behaviour. **Test that crosses the seam:** a
lane test where the helper already has a row for the event, acts for
the managed account, and the stored row ends up `UserId` = managed,
`ActedById` = helper (and the helper's old row is not left as the
managed account's RSVP).

### G03 — Guardian "add a child without email" (D3)

Wire the existing `IManagedAccountService.CreateManagedChildAsync`
into the Guardian index: a second add-a-child form (name + consent
only, no email field), POST to a new `GuardianController` action that
delegates to the seam. The form, its keys (en/de/fr/da), and the
success flash follow the existing `AddChild` form's shape. The
existing email-required form stays. **Test that crosses the seam:**
an end-to-end test — guardian adds a no-email child, the account +
grant (guardian as delegate) + `GuardianLink` land, and the guardian
can switch on for the child. The pre-existing attach-email
(`{childId}/upgrade`) lane must still work against the new account
type — verify it in the test, do not rework it.

### G04 — Narrow and revoke a live grant in the admin queue (D4)

The Active helpers table gets, per row: a scope editor (the same
removes-only checkbox shape as the approve form, calling
`IUserInfoService.NarrowGrantAsync`) and a Revoke action
(`RevokeGrantAsync`), both GlobalAdmin-gated and audited by the
existing seams. Narrowing is removes-only (`HelperScope.Narrow`); a
narrowed-out action must refuse on the next attempt with the
`delegation.resolve` audit row (the F99 cold read already verified
the enforcement half — do not re-litigate it). **Test that crosses
the seam:** integration test — admin unticks `message` on a live
grant, the next message attempt as the managed account is refused
with an audit row, while `post` still works.

### G05 — Make `% reviewed` observable at 10 fixes (D5)

Decide and implement one of these, cheapest first, and record the
choice in ADR 0308's consequences (or the commit body if it is a
pure display change):

1. **Display one decimal place** where the percent renders
   (`Languages/Index.cshtml` — `0.3 %` after 10 fixes). No Core
   change; the integer computation stays.
2. **Add a "reviewed count"** next to the percent (`1,240 of 2,946
   reviewed`) — a small view-model addition, no computation change.

Do not change `ReviewedPercent`'s integer semantics or the
`_unreviewed.json` / override definition of "reviewed". **Test that
crosses the seam:** a render test of `/admin/languages` showing the
fraction after a handful of community overrides, and the F99
translator journey re-run in G06 must see the value move.

### G06 — Re-cold-read the two failed journeys + G07 archive

Re-run **journey 2 (guardian → child)** and **journey 8 (admin
unticks `message`)** on a live instance, end to end, exactly as
written in the F99 prompt (the `docs/archive/lanes/improve-society/f99-prompt.md`
journeys section). Also re-run journey 1's admin-approval leg (G01)
and journey 5's "fixes 10 strings → % reviewed rises" (G05). Record
each pass/fail with what was actually seen, appended to the handoff
note as "## The G06 re-cold-read". **The close is claimed only if
all four legs pass** — any failure holds it again, honestly.

Then archive the fix round (the IMPROVE-SOCIETY I59 / IMPROVE-DOCX
close precedent):

1. `git mv` `docs/archive/lanes/improve-society/plan-improve-society-fix.md`,
   `docs/plans-milestones/f01-prompt.md`,
   `docs/plans-milestones/f02-prompt.md`,
   `docs/plans-milestones/f03-prompt.md`, and all 19 prompts in
   `docs/archive/lanes/improve-society/f*-prompt.md` into
   `docs/archive/lanes/improve-society/`. Remove the now-empty
   `docs/archive/lanes/improve-society/` directory. (`f99-prompt.md`
   is one of the 19 — the F99 prompt is archive history, not a
   living doc.)
2. Fix the links that break: every moved prompt links to the plan as
   `plan-improve-society-fix.md` (top-level prompts) or
   `../plan-improve-society-fix.md` (in-progress prompts), and the
   `related:` front matter uses `docs/plans-milestones/...` paths —
   rewrite them to the archived location (e.g.
   `docs/archive/lanes/improve-society/plan-improve-society-fix.md`)
   and drop the now-redundant `../` prefix. The plan's own body
   references the F99 prompt by path — fix that too. The docs gate
   (broken relative links, orphan reachability) must stay no worse
   than baseline.
3. Update `docs/archive/README.md`'s `improve-society` row to name
   the fix-round register + its 22 prompts, and add a
   `docs/archive/REDIRECTS.md` row for the old paths
   (`docs/archive/lanes/improve-society/plan-improve-society-fix.md` and
   `docs/plans-milestones/(in-progress/)f*-prompt.md`), following
   the existing rows' shape. Update
   `docs/plans-milestones/README.md`'s "Current in-progress lane"
   section to record the fix round's close (held at F99, closed by
   G06) — do not delete the section.
4. Flip `plan-improve-society-fix.md`'s front matter
   `status: proposed` → `status: done` (and the F99 prompt's if it
   is still `proposed`) and bump its `updated:` date. The handoff
   note's abstract already describes the fix round as closed —
   leave it, or correct it only if G06's verdict contradicts it.
5. Stamp this file's front matter `landed: <G06 commit hash>` and
   commit that stamp. This is the last unit of the fix round — no
   next unit follows.

## Rules (from the plan — they apply to every G unit)

- Start from `development`, note the commit you started from, one
  commit per unit.
- **≤ ~5 files plus tests** per unit. Each unit above names the
  files to read first; read only those.
- **A test that crosses the seam** (the lens of the fix round).
  Write it first and watch it fail on the unfixed code.
- **Cite ADR 0308 in code comments, never unit codes.** The
  lane-code ratchet is `pwsh tools/devx/devx-check.ps1`.
- **Gates:** `pwsh tools/check.ps1 -Fast` red set identical to
  baseline (stash and re-run, compare violation SETS, not exit
  codes); `python3 tools/society/society-measure.py --check` and
  `python3 tools/ux/ux-measure.py --check` exit 0.
- **Open questions are asked, not decided.** A `// TODO ❓` is a
  question for Per: stop at it and ask. Don't resolve it "per the
  don't-pause rule".
- **Commit message:** `fix(<area>): <what> (IMPROVE-SOCIETY G<NN>)`,
  written to a file and committed with `git commit -F`. After the
  commit, stamp the prompt's front matter `landed: <hash>` — this
  prompt's own stamp is G06's archive commit (see G06 step 5).

## Done when

1. All four defect legs are fixed with seam-crossing tests.
2. The G06 re-cold-read passes all four legs on a running instance,
   recorded in the handoff note.
3. `docs/plans-milestones/` holds no fix-round files; the plan and
   its 22 prompts live in `docs/archive/lanes/improve-society/`,
   links and registers updated, gates no worse than baseline.
4. This prompt is stamped `landed:`.
