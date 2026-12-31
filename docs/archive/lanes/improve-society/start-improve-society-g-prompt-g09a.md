---
id: start-improve-society-g-prompt-g09a
title: "Prompt: IMPROVE-SOCIETY round 3 — next unit (G09a)"
tier: archive
kind: plan
status: done
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-g.md
  - docs/adr/0308-managed-accounts-and-helpers.md
lane: improve-society
updated: 2026-12-23
---

> **Abstract:** copy-ready prompt for the next clean-slate agent. Start after
> G08 (`d44a32e6`); implement **G09a only** — the "via" label (GD4): when
> the helper's profile is missing, `_ViaHelper` renders **no label** instead
> of falling back to the raw subject id. Stop after G09a.

# Start prompt — IMPROVE-SOCIETY round 3, next unit (G09a)

Start from `development` at `2dc2e2e8` (the prompt-docs commit on top of the
G08 close `d44a32e6`) and record that commit in the commit body. The round
is measured from `19b31b0f`. G07a–G08 are done: the seam (`6fc1b809`),
posts/replies (`a4cc5bea`), group posts (`344224bb`), events +
announcements (`7494ec65`), projects family (`73fc9c97`), Web batch 1
(`773c7e82`), Web batch 2 (`31a7d873`), event reminders to helpers
(`d44a32e6`). The pattern is established — do not re-derive it.

Read the plan's **GD4, the G09a row, and Rules**, then only these files:

- `docs/archive/lanes/improve-society/plan-improve-society-g.md` — the plan row + rules.
- `src/Kumunita.Web/Views/Shared/_ViaHelper.cshtml` — the fallback to
  remove: the name is initialised to the raw `Model.ActedById` and only
  replaced when a profile resolves; the header comment states "The raw
  subject id is the fallback when no profile row exists — never blank,
  never a crash."
- `src/Kumunita.Web/Views/Shared/ViaHelperLabelModel.cs` and
  `src/Kumunita.Web/Security/ViaHelperLabel.cs` — the input pair and the
  `IsViaHelper` gate (unchanged: the gate decides *whether* a helper
  acted; G09a changes only what happens when the name cannot be resolved).
- `tests/Kumunita.Web.Tests/Byline/ViaHelperLabelPartialTests.cs` — the
  house idiom: **structural source pins**, because the Web suite has no
  Razor render harness. Add the G09a pin in that shape; do not invent a
  render harness. `BylinePartialTests.cs` is the same idiom if needed.

## The unit (G09a — no id in the "via" label)

1. In `_ViaHelper.cshtml`, drop the raw-id fallback: when
   `GetProfileAsync(ActedById)` returns no profile (or a blank
   `DisplayName`), the partial renders **nothing** — no "· via …" span at
   all. A resolved display name renders exactly as today.
2. The `IsViaHelper` gate and every call site stay untouched; a resolved
   name is byte-identical markup to today.
3. Update the stale comments that state the fallback: the header comment
   in `_ViaHelper.cshtml`, the model doc in `ViaHelperLabelModel.cs`
   ("the raw subject id as the fallback"), and any comment in the partial
   repeating it. State the new contract: **no profile means no label**.
4. Do not touch anything else — G09b (erasure pseudonymizing `ActedById`)
   and later units are not this unit. Do not touch `ViaHelperLabel`'s gate
   or the `ActedById` write lanes.

## Tests — write first, see them failing

Structural pins in `ViaHelperLabelPartialTests` (the house idiom):

- `_ViaHelper.cshtml` no longer initialises the name from the raw
  `Model.ActedById` / never renders the raw id: no unconditional
  `var _viaHelperName = Model.ActedById;` and no `else` branch rendering
  it; the name is set only from a resolved `DisplayName`.
- The gate + resolved-name path are unchanged (`ViaHelperLabel.IsViaHelper`,
  `GetProfileAsync`, `via-helper` markup still pinned by the existing tests,
  which must stay green).

## Rules

- One commit, ≤ ~5 files plus tests; gates unchanged
  (`pwsh tools/check.ps1 -Fast`) — the web/docs/code/devx failures are
  pre-existing; prove any *new* red pre-existing on `2dc2e2e8`
  (baseline-worktree trick: `git worktree add /tmp/... 2dc2e2e8`, run the
  same gate, diff) and record its first-red commit. The code gate's
  controller line-count growth is a known, pre-existing shape — report,
  don't rebaseline.
- A `// TODO ❓` is asked, not decided.
- Web tests:
  `dotnet exec tests/Kumunita.Web.Tests/bin/Debug/net10.0/Kumunita.Web.Tests.dll -class "Kumunita.Web.Tests.ViaHelperLabelPartialTests"`
  (flat namespace; structural pins — no Postgres needed).

**Commit message:** `fix(web): G09a — the "via" label renders nothing when the helper has no profile (GD4)`

## Stop and report

Report the changed files, test results, gate results, commit hash, and
open questions. **Do not start G09b or any later unit.**
