---
id: f12d-prompt
title: "Prompt: IMPROVE-SOCIETY F12d — the inbox shows \"for {name}\" and a Switch-to action on helper-copied rows"
tier: archive
kind: plan
status: proposed
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-fix.md
lane: improve-society-fix
updated: 2026-12-20
landed: 87770180
---

> **Abstract:** copy-ready prompt for a fresh-context agent implementing
> IMPROVE-SOCIETY **F12d** — FD6 decided 2026-12-15: a notification copied
> to a helper's inbox (F12b, landed `4625e0f6`) must say so in the inbox:
> rows with `Notification.OnBehalfOfId` set show "for {name}" (the managed
> account's display name, resolved as in F08) and a "Switch to {name}"
> action posting to `/acting-as/{ownerId}` with a return URL to the item.
> F12d depends on **F12b** (the copy rows exist) and **F08** (the byline
> name-resolution precedent). It is the last unit of the FD6 write/read
> arc; F15 follows in the plan's suggested order.
> **Who is it for:** the next coding agent of the fix round.
> **When to read the rest:** when starting F12d — read this whole file,
> then the plan's "Rules for every F unit" section.

# Fresh-context prompt: IMPROVE-SOCIETY F12d

You are working in the Kumunita repository (`.NET 10`; Marten +
Wolverine; server-rendered Razor). Start from `development` and **note
the commit you start from** — F12c landed as `adac4137` (the
notifications/messages pages read the managed account's inbox while
acting), stamped as `65fb2b62`. Your baseline is whatever `development`
is at the time you start; say so in the commit body.

The plan is
[`plan-improve-society-fix.md`](plan-improve-society-fix.md).
**F01–F06, F08–F12c, F14 are landed (F07 was dropped — FD5).** Your unit
is F12d (plan's units table, F12d row). It depends on **F12b** (landed
`4625e0f6` — the copy rows with `OnBehalfOfId`) and **F08** (landed `0f24d8cb` — the `_Byline` name-resolution precedent).

## What changes (plan F12d row — FD6)

In `Views/Notifications/Index.cshtml`, a row whose `OnBehalfOfId` is set
(the F12b helper-copy row) must be distinguishable from the helper's own
rows: render a "for {name}" label — {name} is the managed account's
display name, never the subject id — and a "Switch to {name}" action
that posts to `/acting-as/{ownerId}` with a return URL to the item
(the existing `ActingAsController.SwitchOn` already honours a local
`returnUrl` by redirecting there after the switch; the switch-on itself
re-validates the live grant, so the action needs no new authorization).
Rows without `OnBehalfOfId` render exactly as today.

Surfaces named in the plan's row:

- `src/Kumunita.Web/Views/Notifications/Index.cshtml` — the row loop
  (~line 76 onward): the "for {name}" label + the Switch-to form, gated
  on `n.OnBehalfOfId` being non-empty. The item link is the stored
  `n.LinkPath` (same-origin relative); the return URL should land the
  helper back on that item after switching.
- The row model — `NotificationsInboxViewModel`
  (`src/Kumunita.Web/Models/NotificationViewModels.cs`): resolve the
  managed account's display name at read time (the controller's
  `todo.assign` enrichment precedent: an id → display-name map, the
  `NotificationsController.Index` pattern) so the view never resolves
  names or re-derives decisions. Fall back gracefully (no label rather
  than a raw subject id) when the profile cannot be read.
- `src/Kumunita.Web/Controllers/NotificationsController.cs` — pass the
  name map through; reuse the existing `userInfo` seam (optional ctor
  param already there). Read-only contract: `IUserInfoService
  .GetProfileAsync` — do not change it.
- `src/Kumunita.Web/Controllers/ActingAsController.cs` — confirm the
  `returnUrl` handling in `SwitchOn`; change it only if the inbox's
  return URL cannot reach the item (do not weaken the local-URL gate).
- `src/Kumunita.Core/Localization/Keys/{en,de,fr,da}/notifications.json`
  — the new "for {name}" / "Switch to {name}" keys, all four languages
  (the closed `KnownTranslationKeys` registry loads these files; the
  parity tests fail on a missing language). No inline `on*` handlers or
  `<script>` (SecGate); server-rendered `kw-l` copy only.

Name resolution follows the F08 precedent: `_ViaHelper` /
`ViaHelperLabel` resolve the display name from the stored id via
`RequestServices` and degrade to nothing when unresolved — copy the
*discipline* (name from the profile, never an id in output), not the
partial; the inbox enrichment is controller-side, not a new partial.

## The test-first rule

Write the test **first** and watch it fail for the right reason (the
label/action absent), then make it green. This Web.Tests suite has no
Razor render harness — follow the house structural-pin idiom
(`ActingAsSurfaceTests`, `BylinePartialTests`): pin the view source
(comment-stripped) for the `OnBehalfOfId` gate, the "for" / "Switch to"
keys, the antiforgery-covered POST form to `/acting-as/{ownerId}` with
a `returnUrl`, and no subject-id interpolation into the label; pin the
controller's name-map enrichment with the `NotificationsControllerTests`
real-store harness (plant a row with `OnBehalfOfId`, assert the view
model carries the resolved name). The done-when render test asserts
label + action present and **no subject id** rendered.

## Rules (from the plan — they apply to every F unit)

- Start from `development`, note the commit you started from, **one
  commit per unit**.
- **≤ ~5 files plus tests.** Read only the files named here (+ the plan's
  units table row). No scope creep into F15's gate or F16's data-rights
  seam.
- **Cite ADRs in code comments, never unit codes.** The lane-code ratchet
  is `tools/devx/devx-check.ps1` — run it and keep it green. Do not add
  NEW lane-code-shaped tokens in comments (rewrite as "the helper-copy
  row" or cite ADR 0308); existing lane codes in the touched files are
  already counted by the shrink-only floor.
- Marten/Wolverine patterns in training data are often older majors — check
  the actual APIs in the current `.csproj`; follow ADR 0004 (additive
  schema evolution), not memory.
- **Open questions are asked, not decided.** A `// TODO ❓` is a question
  for Per: stop at it and ask.
- Gates: `pwsh tools/check.ps1 -Fast` red set identical to baseline (stash
  and re-run, don't assume — compare violation SETS, not exit codes);
  `python3 tools/society/society-measure.py --check` and
  `python3 tools/ux/ux-measure.py --check` exit 0. If
  `docs/dev/code-map.md` goes stale (devx `code-map` rule), regenerate
  with `pwsh tools/devx/code-map.ps1` and commit it with the unit.

## Files to read first

- `src/Kumunita.Web/Views/Notifications/Index.cshtml` — the row loop;
  where the "for {name}" label + Switch-to form go (gated on
  `OnBehalfOfId`).
- `src/Kumunita.Web/Models/NotificationViewModels.cs` — the inbox view
  model (where the display-name map rides).
- `src/Kumunita.Web/Controllers/NotificationsController.cs` — `Index`
  and its read-time enrichment precedent (`TodoCards`); where the name
  map is built. Note the F12c `ReadSubjectId()` read lane (the helper's
  copy rows show while *not* acting — the label is how a helper notices).
- `src/Kumunita.Core/Notifications/Notification.cs` — `OnBehalfOfId`
  (F12b, additive) and `LinkPath` (the return-URL target).
- `src/Kumunita.Web/Controllers/ActingAsController.cs` — `SwitchOn`'s
  `returnUrl` handling (local-URL gate; redirect after switch).
- `src/Kumunita.Web/Views/Shared/_ViaHelper.cshtml` (+ its model) — the
  F08 name-resolution discipline to mirror.
- `src/Kumunita.Core/Localization/Keys/en/notifications.json` — key
  shape (mirror into de/fr/da).
- The plan's units table row F12d (above) and FD6 (plan line ~58).
- The structural-pin precedent:
  `tests/Kumunita.Web.Tests/UserInfo/ActingAsSurfaceTests.cs`
  (comment-stripped source pins + key parity) and
  `tests/Kumunita.Web.Tests/Notifications/NotificationsControllerTests.cs`
  (real-store controller harness).

## Done when

1. The test is green: a row with `OnBehalfOfId` renders "for {name}"
   (resolved display name) + a Switch-to action posting to
   `/acting-as/{ownerId}` with a return URL to the item; no subject id
   appears; rows without `OnBehalfOfId` are unchanged.
2. New keys exist in all four languages (parity tests green).
3. `pwsh tools/check.ps1 -Fast` red set identical to baseline; both measure
   gates exit 0; `tools/devx/devx-check.ps1` green.

## Commit

    fix(web): the inbox labels helper-copied rows "for {name}" with a Switch-to action (IMPROVE-SOCIETY F12d)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). In the body: the commit you started from,
the surfaces covered, and how the test failed before the fix.

After the commit, stamp this file's front matter `landed: <hash>` and
commit that stamp (the lane's convention). Then consult the plan's
"Suggested order" for the next unit (F15, the `ugc_render_no_lang` gate)
— its prompt is a separate file; do not start it here.
