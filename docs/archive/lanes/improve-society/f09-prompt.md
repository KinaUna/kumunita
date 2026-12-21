---
id: f09-prompt
title: "Prompt: IMPROVE-SOCIETY F09 — the \"· via\" label on replies, to-do comments, and message threads"
tier: archive
kind: plan
status: proposed
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-fix.md
  - docs/adr/0308-managed-accounts-and-helpers.md
lane: improve-society-fix
updated: 2026-12-17
landed: c27cdbfc
---

> **Abstract:** copy-ready prompt for a fresh-context agent implementing
> IMPROVE-SOCIETY **F09** — the "· via {helper}" label on the remaining
> authored surfaces: post replies (`_PostReply`, `_GroupPostReplies`),
> to-do comments (`_TodoComments`), and message threads (direct + group).
> A small shared `_ViaHelper` partial (the label markup only) is used by
> both `_ViaHelper` callers and `_Byline`; the surface view models carry
> `ActedById` additively. One commit, test-first. F09 depends on F08
> (landed `0f24d8cb`) — the `_Byline` display-name resolution is the
> pattern to follow, do not re-open it.
> **Who is it for:** the next coding agent of the fix round.
> **When to read the rest:** when starting F09 — read this whole file,
> then the plan's "Rules for every F unit" section.

# Fresh-context prompt: IMPROVE-SOCIETY F09

You are working in the Kumunita repository (`.NET 10`; Marten +
Wolverine; server-rendered Razor). Start from `development` and **note
the commit you start from** — F08 landed as `0f24d8cb` (the visible fix:
`_Byline` resolves the helper's display name from `ActedById`; the seven
views' local `ResolveViaHelperName` copies are gone), stamped as
`c87a05a5`. Your baseline is whatever `development` is at the time you
start; say so in the commit body.

The plan is [`plan-improve-society-fix.md`](plan-improve-society-fix.md).
**F01–F06 + F08 are landed (F07 was dropped — FD5).** Your unit is F09
(plan's units table, F09 row): the "via" label on replies, to-do comments,
and message threads.

## What changes (plan F09 row / ADR 0308 D4)

The write side already stores the pair (`ActedById` on replies, group
replies, to-do comments, messages — F03–F06); the render side of these
surfaces shows neither identity yet. F09 renders "· via {helper}" where
the pair records a helper:

- **A small shared label partial** (`Views/Shared/_ViaHelper.cshtml` or
  equivalent — your call, keep it tiny): the "· via {name}" span markup,
  resolving the helper's display name from `ActedById` exactly as
  `_Byline` now does (ADR 0308 D4 / F08: the partial owns the
  `GetProfileAsync` read; the raw subject id is the fallback when no
  profile row exists — never blank, never a crash). `_Byline` reuses it
  so the label shape lives in ONE place.
- **The surface views** — post replies
  (`Views/Shared/_PostReply.cshtml`, `Views/Groups/_GroupPostReplies.cshtml`),
  to-do comments (`Views/Todos/_TodoComments.cshtml`), message threads
  (`Views/Messages/Index.cshtml`, `Views/Messages/Thread.cshtml`) —
  carry the label where the row's `ActedById` records a helper. Check
  each surface's shape first: the reply rows are deliberately different
  from the feed-card header (the `BylinePartialTests` doc comment records
  why); do NOT force them through `_Byline`'s header variant — the
  extraction-invisible rule applies to the label, not the stack.
- **The view models** behind those surfaces carry `ActedById` additively
  (trailing positional / nullable string — the `BylineModel.ActedById`
  idiom); the controllers thread it from the stored doc pair. No new
  resolution logic in views: `ViaHelperLabel.IsViaHelper` is the gate,
  the partial resolves the name.
- **Localization**: the label's "{via}" half rides the existing
  `events.via_label` key pattern if a key is needed (check `events.json`
  en/de/fr/da first — F08's pin `ViaLabelKey_ExistsInAllLanguages`
  shows the idiom); prefer reusing whatever key the `_Byline` label uses
  over adding a new one.

## The test-first rule

Write the failing tests FIRST, watch them fail against the unfixed
surfaces, then land. The house idiom is **structural source pins**
(`BylinePartialTests.cs`'s doc comment) — follow it; if the plan's
"render test per surface family (reply, comment, message)" cannot be
honoured by that idiom, pin what the idiom can pin and say so in the
commit body (do not invent a TestServer harness in this unit). One pin
per surface family minimum.

## Rules (from the plan — they apply to every F unit)

- Start from `development`, note the commit you started from, **one
  commit per unit**.
- Read only the files named here (+ the plan's units table row). The
  unit's shape is: one new tiny partial + edits to the surface views +
  their view models/controllers + the test file.
- **Cite ADR 0308 in code comments, never unit codes.** The lane-code
  ratchet is `tools/devx/devx-check.ps1` — run it and keep it green.
  Note: its Select-String is case-insensitive, so lowercase `f9`-shaped
  tokens in test id literals count too — use letter-suffixed ids
  (`grant-helper-nine` style) or no id at all.
- The repo's Marten/Wolverine patterns in training data are often older
  majors — check the actual APIs in the current `.csproj`; follow the
  ADRs, not memory.
- **Open questions are asked, not decided.** A `// TODO ❓` is a
  question for Per: stop at it and ask. Don't resolve it "per the
  don't-pause rule".
- Gates: `pwsh tools/check.ps1 -Fast` red set identical to baseline
  (stash and re-run, don't assume — compare violation SETS, not exit
  codes); `python3 tools/society/society-measure.py --check` and
  `python3 tools/ux/ux-measure.py --check` exit 0. If
  `docs/dev/code-map.md` goes stale (devx `code-map` rule), regenerate
  with `pwsh tools/devx/code-map.ps1` and commit it with the unit. If a
  new cross-module boundary edge appears in `tools/code/code-check.ps1`
  output, add the baseline entry with an `adr:` reason — the F06 commit
  (`e061b338`) is the precedent.

## Files to read first

- `src/Kumunita.Web/Views/Shared/_Byline.cshtml` — the F08 resolution
  pattern to mirror (injected `IUserInfoService`, `GetProfileAsync`
  read, raw-id fallback).
- `src/Kumunita.Web/Security/ViaHelperLabel.cs` — the gate.
- `tests/Kumunita.Web.Tests/Byline/BylinePartialTests.cs` — the
  structural-pin idiom; its doc comment records why the reply-row
  surfaces keep their own render.
- The surface views: `Views/Shared/_PostReply.cshtml`,
  `Views/Groups/_GroupPostReplies.cshtml`, `Views/Todos/_TodoComments.cshtml`,
  `Views/Messages/Index.cshtml`, `Views/Messages/Thread.cshtml` — and
  their view models (grep `ActedById` under `src/Kumunita.Web/Models/`
  to see which already carry it; the feed/detail models do — the reply
  and message models likely do not yet).
- `docs/adr/0308-managed-accounts-and-helpers.md` — D4 (the pair + the
  display contract).
- The plan's "The units" table, F09 row, and "Rules for every F unit".

## Done when

1. The "· via {name}" label renders on replies, to-do comments, and
   message threads when the row's `ActedById` records a helper — the
   name resolved (fallback: the raw id), no raw subject id in the label;
   the F09 pins are green, one per surface family.
2. The label markup lives in one shared partial (`_Byline` reuses it);
   no per-view resolution copies (grep: no `GetProfileAsync` display-name
   read outside the shared partial(s)).
3. `pwsh tools/check.ps1 -Fast` red set identical to baseline; both
   measure gates exit 0; `tools/devx/devx-check.ps1` green.

## Commit

    fix(web): the "· via {helper}" label on replies, to-do comments, and message threads (IMPROVE-SOCIETY F09)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). In the body: the commit you started from,
the surfaces covered per family, the flipped/added test pins, and how the
tests failed before the views changed.

After the commit, stamp this file's front matter `landed: <hash>` and
commit that stamp (the lane's convention). Then consult the plan's
"Suggested order" for the next unit (F10, then F11, F12a, F14) — its
prompt is a separate file; do not start it here.
