---
id: f99-prompt
title: "Prompt: IMPROVE-SOCIETY F99 — cold read"
tier: archive
kind: plan
status: done
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-fix.md
  - docs/archive/lanes/improve-society/plan-improve-society.md
  - docs/archive/lanes/improve-society/improve-society-handoff-notes.md
  - docs/adr/0308-managed-accounts-and-helpers.md
lane: improve-society-fix
updated: 2026-12-21
landed: 288bceb6
---

> **Abstract:** copy-ready prompt for a fresh-context agent doing
> IMPROVE-SOCIETY **F99** — the cold read: walk the original plan's six
> journeys plus the two fix-round journeys on a running instance, judge
> them honestly, and append the verdict to the handoff note. No new
> features; a failure holds the close, it does not get fixed quietly.
> **Who is it for:** the last agent of the fix round. **When to read the
> rest:** when starting F99 — read this whole file, then the plan's
> "Rules for every F unit" section.

# Fresh-context prompt: IMPROVE-SOCIETY F99

You are working in the Kumunita repository (`.NET 10`; Marten +
Wolverine; server-rendered Razor). Start from `development` and
**note the commit you start from** — F17 landed as `ae768c8c` (stamp
`5672f99a`). Your baseline is whatever `development` is at the time you
start; say so in the commit body.

The plan is
[`plan-improve-society-fix.md`](plan-improve-society-fix.md).
**F01–F06, F08–F16c, F13 and F17 are landed (F07 was dropped — FD5).**
Your unit is F99 (plan's units table, F99 row). This is a **cold read**,
not a build: fresh eyes on a running instance, the journeys as written.
Do not fix failures in place — record them and hold the close honestly.

## The journeys

Run each on a live instance (`docker compose up` / `dotnet run`,
`docs/dev/live-server-debugging.md` if the server misbehaves). A journey
passes only if its "passes when" holds in the browser, not just in a
test. The first six are the original plan's
(`docs/archive/lanes/improve-society/plan-improve-society.md` § Journeys):

1. **Daughter → mother.** Requests a managed account → admin approves →
   acts as mother → RSVPs and posts → switches back. Passes when: post
   shows "· via {helper}"; her own feed is hers when not acting; audit
   shows both ids.
2. **Guardian → child.** Adds a 7-year-old with no email → acts for the
   child → attaches an email → child verifies. Passes when: same id,
   history kept, grant revoked.
3. **Screen-reader user (de).** Opens a German page with a French post.
   Passes when: `html lang="de"`, post `lang="fr"`.
4. **Volunteer.** Prints the weekly sheet for the noticeboard. Passes
   when: community-visible items only, community language, real headings.
5. **Community translator.** Opens "Needs review", fixes 10 strings.
   Passes when: `% reviewed` rises.
6. **Kiosk viewer.** Pauses the wall display with Space. Passes when:
   cycling stops, content still refreshes.

Plus the two fix-round journeys:

7. **A neighbor replies to Ingrid.** A neighbor replies to a post or
   message from a managed account. Passes when: the helper's inbox gets a
   "for {name}" copy, the helper switches from there and answers **as
   Ingrid**, and the reply lands in Ingrid's thread.
8. **Admin unticks `message`.** An admin narrows a helper's grant by
   removing `message`. Passes when: the next message attempt is refused
   with an audit row, while `post` still works.

## Rules (from the plan — they apply to every F unit)

- Start from `development`, note the commit you started from. One
  commit (the handoff append). If a journey needs a code fix, stop and
  say so — that is a new unit, not an F99 patch.
- Cite ADRs, never unit codes, in prose where the ADR states it. Run
  `pwsh tools/devx/devx-check.ps1` and keep it green.
- **Open questions are asked, not decided.** A `// TODO ❓` is a question
  for Per: stop at it and ask. Don't resolve it "per the don't-pause
  rule".
- Gates: `pwsh tools/check.ps1 -Fast` red set identical to baseline
  (stash and re-run, compare violation SETS, not exit codes);
  `python3 tools/society/society-measure.py --check` and
  `python3 tools/ux/ux-measure.py --check` exit 0.

## Done when

All eight journeys are attempted on a running instance, each recorded
pass/fail with what you actually saw, and the handoff note
(`docs/archive/lanes/improve-society/improve-society-handoff-notes.md`)
has the F99 verdict appended — the close claimed only if every journey
passes, honestly held otherwise. Baseline gates still hold.

## Commit

    docs(handoff): F99 cold read — eight journeys on a running instance (IMPROVE-SOCIETY F99)

Write the message to a file and commit with `git commit -F`. In the
body: the commit you started from, the per-journey verdicts, and the
gates result. After the commit, stamp this file's front matter
`landed: <hash>` and commit that stamp (the lane's convention). This is
the last unit of the fix round — no next unit follows.
