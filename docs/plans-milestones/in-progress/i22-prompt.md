---
id: i22-prompt
title: "Prompt: IMPROVE-SOCIETY I22 — the printable notice pages"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i21-prompt.md
  - src/Kumunita.Core/Kiosk/CommunityVisibility.cs
lane: improve-society
updated: 2026-12-08
landed: d34006c5
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I22** — `GET /events/{id}/notice` +
> `GET /announcements/{id}/notice`: one A4 page (title, date/time in the
> community time zone, place, short body), 404 unless the item is
> community-visible, plus a "Print notice" action on both detail pages.
> **I20 + I21 are landed** (`2d639962`, `489ce9c6`): the pure
> `CommunityVisibility` predicate exists and the print stylesheet ships
> (`print_stylesheet` true). I22 is the third unit of the **print group**
> (E5, D5). Do not widen scope.
> **Who is it for:** the next coding agent (fresh context). **When to read
> the rest:** when starting I22 (S00/S01/I01–I08/I11/I20/I21 landed).

# Fresh-context prompt: IMPROVE-SOCIETY I22

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](../plan-improve-society.md) is merged; **S00/
S01/I01–I08/I11/I20/I21 are landed** (the society/ux gates exist and run
green; the kiosk pause ships; the community-visible predicate is extracted;
the print stylesheet ships). The next unit is **I22**:

> **I22** — `GET /events/{id}/notice` +
> `GET /announcements/{id}/notice`: one A4 page (title, date/time in the
> community time zone, place, short body); 404 unless `CommunityVisibility`;
> "Print notice" action on both detail pages; keys. **Read first:**
> `Views/Event/Detail.cshtml`, `Views/Announcement/Detail.cshtml`,
> `src/Kumunita.Core/Kiosk/CommunityVisibility.cs`, the two detail
> controllers (`EventController.cs:916`, `AnnouncementController.cs:316`).
> **Depends:** I20, I21 (both landed). **Done when:** restricted item →
> 404 (test).

Current state you are building on:

- `src/Kumunita.Core/Kiosk/CommunityVisibility.cs` (I20) — the pure
  predicate the notice routes must filter with: an event is community-visible
  when it is not deleted, not draft, and its `Audience` passes
  `AudienceIsCommunity` (null/Community/AllResidents flags); an
  announcement is community-wide when `CommunityId is null` and it is not
  draft. The card's "404 unless `CommunityVisibility`" means exactly this —
  a grant-restricted audience, a draft, or a community-targeted announcement
  returns a plain 404 for the notice route (never the item's own 403 split).
- `wwwroot/css/site.css` (I21) — the `@media print` block ships; the notice
  pages ride it (one A4 page: no chrome, black on white). Reuse it; do not
  add a second stylesheet.
- New routes on the existing controllers (`EventController`,
  `AnnouncementController`) — mirror the route style of the `.ics` feeds
  (`[HttpGet("/events/{id}.ics")]`): attribute routes, no controller
  split. New views: one notice view per surface (or one shared view — your
  choice, note it in the commit message).
- New translation keys go to en/de/fr/da (`Localization/Keys/<lang>/`) —
  the loader requires the key's first dot-segment to match a surface file;
  check which surface file the detail views use and extend it (de/fr/da
  machine-written is fine — the unreviewed list takes them after I15–I18).
- The community time zone for the date/time rendering: check
  `docs/adr/0019-timezone-platform-default-and-resident-override.md` and
  the existing date-format idiom (`kw-dt` custom elements in the detail
  views) — the notice page is print-first, so decide whether `kw-dt` works
  on paper or the page renders the resolved time server-side. Note the
  choice in the commit message.

## Rules

- **One seam, ≤ ~5 files + the translation JSON**: the two controllers'
  notice actions, one notice view (or two — your choice, noted), the
  "Print notice" link/button on both detail views, the keys. No new Core
  service (the predicate + the existing read seams are enough); no TS; no
  baseline change (the society gate does not track this unit — do not touch
  `society-baseline.json`).
- The notice route is **read-only and anonymous-safe by the predicate**:
  it must not widen what any viewer may see — the predicate IS the access
  decision (the same one the kiosk-link filter makes). A restricted item
  → 404, never a leak, never a 403 tell (the M35-5 no-leak idiom).
- Do not touch the kiosk state machine, the layout, or the stylesheet's
  screen rules.

## Gates before you commit

1. `python3 tools/society/society-measure.py --check` → exit 0 (counts
   unchanged: `html_lang_static` 0, `ugc_render_no_lang` 9, `kiosk_no_pause`
   0; `print_stylesheet` true stays true). `python3 tools/ux/ux-measure.py
   --check` → exit 0.
2. The 404 test (the card's "Done when"): a grant-restricted event and a
   community-targeted announcement each → 404 on their notice route; a
   community-visible event → 200, one A4 page. Mirror the harness idiom of
   the existing controller tests (NSubstitute direct-construction; check
   `tests/Kumunita.Web.Tests/` first).
3. `pwsh tools/check.ps1 -Fast` — pre-existing reds are NOT yours (at I21
   `489ce9c6` verify the red set by `git stash -u` + re-run that it is
   identical with and without the change; do not assume the counts).
4. `git diff --name-status HEAD` shows only the files named above + the
   translation JSON. Nothing else.

## Commit

One commit, house style (em dash, lane reference):

    feat(web): printable notice pages for events + announcements — 404 unless community-visible (IMPROVE-SOCIETY I22)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note the 404 proof and the time-zone /
`kw-dt` rendering choice in the body.