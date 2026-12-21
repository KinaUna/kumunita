---
id: f08-prompt
title: "Prompt: IMPROVE-SOCIETY F08 — _Byline resolves the helper's display name from ActedById (the visible fix)"
tier: archive
kind: plan
status: proposed
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-fix.md
  - docs/adr/0308-managed-accounts-and-helpers.md
lane: improve-society-fix
updated: 2026-12-17
landed: 0f24d8cb
---

> **Abstract:** copy-ready prompt for a fresh-context agent implementing
> IMPROVE-SOCIETY **F08** — the fix round's visible fix: the rendered
> "· via {helper}" label stops showing a raw subject id and shows the
> helper's **display name** ("Ingrid Hansen · via Per"). `_Byline`
> resolves the helper's name from the stored `ActedById` pair;
> `BylineModel` drops `HelperDisplayName`; the seven views drop their
> local `ResolveViaHelperName` copies and the `_bylineHelper` locals.
> One commit, test-first. F08 is the first unit after the write-side
> round (F01–F06, all landed): the pair shape is settled — do not
> re-open it.
> **Who is it for:** the next coding agent of the fix round.
> **When to read the rest:** when starting F08 — read this whole file,
> then the plan's "Rules for every F unit" section.

# Fresh-context prompt: IMPROVE-SOCIETY F08

You are working in the Kumunita repository (`.NET 10`; Marten +
Wolverine; server-rendered Razor). Start from `development` and **note
the commit you start from** — F06 landed as `e061b338` (the messages +
group-messages lanes through the seam; the whole Core grep closed),
stamped as `0bf63691`. Your baseline is whatever `development` is at
the time you start; say so in the commit body.

The plan is [`plan-improve-society-fix.md`](plan-improve-society-fix.md).
**F01–F06 are landed (F07 was dropped — FD5).** Your unit is F08 (plan's
units table, F08 row): the "via" label's visible fix. F09 (the "via"
label on replies / to-do comments / message threads) depends on F08 —
do not start it here.

## What changes (plan FD4 / ADR 0308 D4 as written)

The rendered label today reads "· via {raw subject id}" because every
calling view resolves the helper's display name with a **local copy** of
`ResolveViaHelperName` (7 view files, 8 call sites) and threads it
through `BylineModel.HelperDisplayName`. F08 moves the resolution into
the shared partial and removes the duplicated plumbing:

- **`src/Kumunita.Web/Views/Shared/_Byline.cshtml`** — the partial
  resolves the helper's display name from `Model.ActedById` itself
  (ADR 0308 D4: the display name resolution belongs to the partial). It
  keeps the render contract: the "· via {name}" span appears only when
  `ViaHelperLabel.IsViaHelper(Model.ActedById, Model.SubjectId)`; the
  name falls back to the raw id when no profile row exists (the
  `DisplayName` fallback idiom — never blank, never a crash).
- **`src/Kumunita.Web/Views/Shared/BylineModel.cs`** — drop the
  `HelperDisplayName` positional parameter (the record's trailing
  optional slot; check every call site compiles after the drop).
- **The 7 views** that carry a local `ResolveViaHelperName` copy —
  `Announcement/Detail.cshtml`, `Announcement/Index.cshtml`,
  `Boards/_BoardBylineLinksTags.cshtml`, `Groups/Detail.cshtml` (two
  call sites), `Groups/PostDetail.cshtml`, `Posts/Detail.cshtml`,
  `Posts/Index.cshtml` — drop the local function and the `_bylineHelper`
  local; the `<partial name="_Byline" …>` call sites drop the helper
  name argument. The plan's S3 row says "8 copies"; the actual count is
  7 files / 8 call sites — record what you find in the commit body.
- **`src/Kumunita.Web/Security/ViaHelperLabel.cs`** — keep (the
  partial + any caller still needs the `IsViaHelper` check); update its
  doc comment if it still says the *calling view* resolves the name.
- **`tests/Kumunita.Web.Tests/Byline/BylinePartialTests.cs`** — the
  structural pins: add the F08 pins (the partial resolves the name from
  `ActedById`; no view carries `ResolveViaHelperName` or
  `HelperDisplayName`). The suite's house idiom is **structural source
  pins, not a running server** — read the file's doc comment first and
  follow it; if the plan's "render test … asserting 'Ingrid Hansen ·
  via Per'" cannot be honoured by that idiom, pin what the idiom can
  pin and say so in the commit body (do not invent a TestServer harness
  in this unit).

## The test-first rule

Write the failing tests FIRST (the F08 pins in
`BylinePartialTests.cs`), watch them fail against the unfixed views,
then land. A model-only or partial-only test does not count as Done.

## Rules (from the plan — they apply to every F unit)

- Start from `development`, note the commit you started from, **one
  commit per unit**.
- ≤ ~5 files plus tests — this unit is mostly deletions across the 7
  views + the partial + the model + the test file; that is the unit's
  shape. Read only the files named here (+ the plan's units table row).
- **Cite ADR 0308 in code comments, never unit codes.** The lane-code
  ratchet is `tools/devx/devx-check.ps1` — run it and keep it green.
  Note: its Select-String is case-insensitive, so lowercase `f8`-shaped
  tokens in test id literals count too — use letter-suffixed ids
  (`grant-owner-eight` style) or no id at all.
- The repo's Marten/Wolverine patterns in training data are often older
  majors — check the actual APIs in the current `.csproj`; follow the
  ADRs, not memory.
- **Open questions are asked, not decided.** A `// TODO ❓` is a
  question for Per: stop at it and ask. Don't resolve it "per the
  don't-pause rule".
- Gates: `pwsh tools/check.ps1 -Fast` red set identical to baseline
  (stash and re-run, don't assume — the baseline red set is web, docs,
  code, and the code step is LARGE at baseline: compare violation SETS,
  not exit codes); `python3 tools/society/society-measure.py --check`
  and `python3 tools/ux/ux-measure.py --check` exit 0. If
  `docs/dev/code-map.md` goes stale (devx `code-map` rule), regenerate
  with `pwsh tools/devx/code-map.ps1` and commit it with the unit. If a
  new cross-module boundary edge appears in `tools/code/code-check.ps1`
  output, add the baseline entry with an `adr:` reason — the F06 commit
  (`e061b338`) is the precedent.

## Files to read first

- `src/Kumunita.Web/Views/Shared/_Byline.cshtml` +
  `src/Kumunita.Web/Views/Shared/BylineModel.cs` +
  `src/Kumunita.Web/Security/ViaHelperLabel.cs` — the trio F08 changes.
- `tests/Kumunita.Web.Tests/Byline/BylinePartialTests.cs` — the
  structural-pin idiom the new tests follow.
- The 7 views carrying `ResolveViaHelperName` (grep it — the list above
  is the starting point; verify with `grep -rn ResolveViaHelperName
  src/Kumunita.Web`).
- `docs/adr/0308-managed-accounts-and-helpers.md` — D4 (the pair + the
  display contract).
- The plan's "The units" table, F08 row, and "Rules for every F unit".

## Done when

1. The rendered "· via" label shows the helper's **display name**
   (fallback: the raw id when no profile row), resolved by `_Byline`
   from `ActedById` — no raw subject id in the label; the F08 pins are
   green.
2. No copy left (grep): `ResolveViaHelperName` and `HelperDisplayName`
   have 0 occurrences under `src/` (the plan's S3 grep target).
3. `pwsh tools/check.ps1 -Fast` red set identical to baseline; both
   measure gates exit 0; `tools/devx/devx-check.ps1` green.

## Commit

    fix(web): _Byline resolves the helper's display name from ActedById — the "· via" label no longer shows a raw subject id (IMPROVE-SOCIETY F08)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). In the body: the commit you started from,
the `ResolveViaHelperName` / `HelperDisplayName` counts before/after,
the flipped test assertions, and how the tests failed before the views
changed.

After the commit, stamp this file's front matter `landed: <hash>` and
commit that stamp (the lane's convention). Then consult the plan's
"Suggested order" for the next unit (F09, then F10/F11/F12a/F14) — its
prompt is a separate file; do not start it here.
