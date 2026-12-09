---
id: i24-prompt
title: "Prompt: IMPROVE-SOCIETY I24 — the weekly printable sheet"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i23-prompt.md
  - src/Kumunita.Web/Controllers/NoticeController.cs
lane: improve-society
updated: 2026-12-08
landed: eb76aa46
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I24** — `GET /print/week?from=`: the coming 7 days of
> community-visible events + current announcements, filtered by
> `CommunityVisibility`, rendered in the **community default language**; no
> storage; tests. **I20–I23 are landed** (`2d639962`, `489ce9c6`,
> `d34006c5`, `186b2eca`): the predicate, the print stylesheet, the notice
> routes, and the notice QR all ship. I24 is the fifth unit of the **print
> group** (E5, D5). Do not widen scope.
> **Who is it for:** the next coding agent (fresh context). **When to read
> the rest:** when starting I24 (S00/S01/I01–I08/I11/I20–I23 landed).

# Fresh-context prompt: IMPROVE-SOCIETY I24

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](../plan-improve-society.md) is merged; **S00/
S01/I01–I08/I11/I20–I23 are landed** (the gates run green; the kiosk pause
ships; the community-visible predicate is extracted; the print stylesheet,
the notice routes, their 404-proof tests, and the notice QR all exist). The
next unit is **I24**:

> **I24** — `GET /print/week?from=`: coming 7 days of community-visible
> events (`ListInRangeAsync`) + current announcements
> (`ListVisibleAsync`), filtered by `CommunityVisibility`, rendered in the
> **community default language**; no storage; tests. **Read first:**
> `src/Kumunita.Core/Events/IEventService.cs` (the `ListInRangeAsync`
> seam), `src/Kumunita.Core/Announcements/IAnnouncementService.cs` (the
> `ListVisibleAsync` seam), `src/Kumunita.Core/Kiosk/CommunityVisibility.cs`,
> `src/Kumunita.Web/Controllers/NoticeController.cs` (the I22/I23 route +
> server-side time-zone idiom to mirror), `src/Kumunita.Core/Localization/L
> ocalizationService.cs` / `LocaleSettings` (the instance default language).
> **Depends:** I20, I21 (both landed). **Done when:** test: private group
> event absent.

Current state you are building on:

- `src/Kumunita.Core/Kiosk/CommunityVisibility.cs` (I20) — the pure
  predicate the weekly sheet must filter with: an event is community-visible
  when it is not deleted, not draft, and its `Audience` passes
  `AudienceIsCommunity` (null/Community/AllResidents flags); an announcement
  is community-wide when `CommunityId is null` and it is not draft. Group
  items carry no `Audience` at all — a group event is excluded by the
  predicate's shape (its `GroupId` is non-empty and its audience is a
  grant-restricted shape; the card's "private group event absent" test is
  the proof).
- `wwwroot/css/site.css` (I21) — the `@media print` block ships; the weekly
  sheet rides it (no chrome, black on white). Reuse it; do not add a second
  stylesheet.
- `src/Kumunita.Web/Controllers/NoticeController.cs` (I22/I23) — the
  notice-route idiom to mirror: the predicate IS the access decision (a
  restricted item never leaks), the date/time is resolved **server-side**
  (the ADR 0019/0020 effective zone + format, never the `kw-dt` client
  path — a printed page must not depend on the browser), and every failure
  shape routes through one helper so no new `return NotFound()` literal lands
  in `Controllers/` (the ux `bare_status` count must stay 710).
- The **community default language** for the sheet: `LocaleSettings`
  (`DefaultLanguageCode`, the instance singleton — read through
  `ILocalizationService.GetDefaultLanguageCodeAsync()`, the seam the
  controllers already inject). The sheet renders the item titles/bodies in
  that language when a user-added translation row exists for it (the ADR
  0029 / 0022 swap the detail views already do); the authored-in text is the
  floor when no row exists. No storage — the page is generated per request.
- New translation keys go to en/de/fr/da (`Localization/Keys/<lang>/`) —
  the loader requires the key's first dot-segment to match a surface file;
  `notice.json` already exists in all four languages (the I23 QR-alt key) —
  extend it or add a `print.json` surface (your choice, noted in the commit
  message).

## Rules

- **One seam, ≤ ~5 files + the translation JSON**: one controller action (a
  new `PrintController` or an action on the existing `NoticeController` —
  your choice, noted), one view, the keys. No new Core service (the
  predicate + the existing read seams are enough); no TS; no baseline change
  (the society gate does not track this unit — do not touch
  `society-baseline.json`).
- The sheet is **read-only and anonymous-safe by the predicate**: it must not
  widen what any viewer may see — every row passes `CommunityVisibility`
  before it renders. A private group event is absent (the card's test).
- The window: `?from=` defaults to today (UTC date floor); the sheet covers
  the coming 7 days of events + the current announcements list. No storage,
  no cache header beyond the page's own shape.
- Do not touch the kiosk state machine, the layout, the stylesheet's screen
  rules, or the notice routes' access logic.

## Gates before you commit

1. `python3 tools/society/society-measure.py --check` → exit 0 (counts
   unchanged: `html_lang_static` 0, `ugc_render_no_lang` 9, `kiosk_no_pause`
   0; `print_stylesheet` true stays true). `python3 tools/ux/ux-measure.py
   --check` → exit 0 (`bare_status` stays 710).
2. The card's "Done when" test: a private group event is absent from the
   sheet (the predicate excludes it); a community-visible event and a
   community-wide announcement are present; the sheet renders in the
   community default language. Mirror the harness idiom of the existing
   controller tests (NSubstitute direct-construction; put the test in a
   context folder — `tests/Kumunita.Web.Tests/Print/` or similar — or the
   `test-files-at-root` devx rule fails).
3. `pwsh tools/check.ps1 -Fast` — pre-existing reds are NOT yours (at I23
   `186b2eca` verify the red set by `git stash -u` + re-run that it is
   identical with and without the change; do not assume the counts). Watch
   the `lane-codes-ratchet` devx rule: a literal like `A4` in a comment
   counts as a lane code — spell paper size as "paper page" in comments.
4. `git diff --name-status HEAD` shows only the files named above + the
   translation JSON. Nothing else.

## Commit

One commit, house style (em dash, lane reference):

    feat(web): weekly printable sheet — 7 days of community-visible events + announcements, community language (IMPROVE-SOCIETY I24)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note the controller choice (new vs. existing)
and the language-resolution shape in the body.

After the commit: stamp this file's front matter with `landed: <hash>` (the
i23-prompt.md precedent) so the next fresh agent can see the unit shipped.