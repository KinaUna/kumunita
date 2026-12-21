---
id: archive-redirects
title: "Archive redirects"
tier: archive
kind: guide
status: current
audiences: [developer, agent, platform-maintainer]
lane: improve-docs
updated: 2026-11-02
---

> **Abstract:** the old path -> new path map for every lane folder moved out of
> `docs/plans-milestones/done/` into `docs/archive/lanes/` by `D02` of the
> IMPROVE-DOCS lane (2026-11-02). If a doc, comment or bookmark still points at
> `plans-milestones/done/<lane>/…`, its new home is `archive/lanes/<lane>/…`.
> **Who is it for:** anyone following an old path.
> **When to read the rest:** when a `plans-milestones/done/` link 404s.

# Archive redirects (D02, 2026-11-02)

The move was a `git mv` of every lane folder, so `git log --follow` still
shows the original history for every moved file. The rows below are the path
map; each lane folder moves as a unit, so every file in `<lane>/` follows the
folder (no per-file rows are needed).

| Old path (former `plans-milestones/done/`) | New path |
|---|---|
| docs/plans-milestones/improve-docs/… | [docs/archive/lanes/improve-docs/…](lanes/improve-docs/) |
| docs/plans-milestones/plan-code-hygiene.md (+ the `u00`–`u14` unit prompts) · `in-progress/code-hygiene-handoff-notes.md` | [docs/archive/lanes/code-hygiene/…](lanes/code-hygiene/) (U14 close, shipped 2026-11-09: the plan register + the 16 `u*-prompt.md` briefs + the handoff notes; the design doc stays living in `docs/design/code-hygiene-design.md`) |
| docs/plans-milestones/done/esc/… | [docs/archive/lanes/esc/…](lanes/esc/) |
| docs/plans-milestones/done/ev-dwm/… | [docs/archive/lanes/ev-dwm/…](lanes/ev-dwm/) |
| docs/plans-milestones/done/events-calendar/… | [docs/archive/lanes/events-calendar/…](lanes/events-calendar/) |
| docs/plans-milestones/done/file-attachments/… | [docs/archive/lanes/file-attachments/…](lanes/file-attachments/) |
| docs/plans-milestones/done/group-events/… | [docs/archive/lanes/group-events/…](lanes/group-events/) |
| docs/plans-milestones/done/group-posts/… | [docs/archive/lanes/group-posts/…](lanes/group-posts/) |
| docs/plans-milestones/done/guardian-assignment/… | [docs/archive/lanes/guardian-assignment/…](lanes/guardian-assignment/) |
| docs/plans-milestones/done/guardian-assignment-second-audit-row/… | [docs/archive/lanes/guardian-assignment-second-audit-row/…](lanes/guardian-assignment-second-audit-row/) |
| docs/plans-milestones/done/guardian-controls/… | [docs/archive/lanes/guardian-controls/…](lanes/guardian-controls/) |
| docs/plans-milestones/done/improve/… | [docs/archive/lanes/improve/…](lanes/improve/) |
| docs/plans-milestones/plan-improve-code.md (+ the c00–c13 prompts + handoff-notes.md) · `plan-improve-code-2.md` / `plan-improve-code-3.md` (+ the c2-00–c2-08 / c3-00–c3-08 prompts) · `improve-code-2-handoff-notes.md` / `improve-code-3-handoff-notes.md` | [docs/archive/lanes/improve-code/…](lanes/improve-code/) (all three rounds: `plan-improve-code.md` + `c00`–`c13` (round 1) · `plan-improve-code-2.md` + `c2-00`–`c2-08` (round 2) · `plan-improve-code-3.md` + `c3-00`–`c3-08` (round 3, shipped 2026-11-06) + the three handoff notes) |
| docs/plans-milestones/plan-improve-sec.md (+ the `is00`–`is45` unit prompts, incl. the `is17a`/`is27b`/`is34a`/`is34b`/`is38b`/`is38c` lettered splits) · `in-progress/improve-sec-handoff-notes.md` | [docs/archive/lanes/improve-sec/…](lanes/improve-sec/) (IS45 close, shipped 2026-11-09: the plan register + the 47 `is*-prompt.md` briefs + the handoff notes; the design doc stays living in `docs/design/improve-sec-design.md`) |
| docs/plans-milestones/plan-improve-society.md (+ the `s00`/`s01`/`i01`–`i59` unit prompts — the top-level `i01`–`i07` + the `in-progress/` `i08`–`i59`) · `in-progress/improve-society-handoff-notes.md` | [docs/archive/lanes/improve-society/…](lanes/improve-society/) (I59 close, shipped 2026-12-15: the plan register + the 36 unit-prompt briefs + the handoff note; the lane has no design doc — scales B–D stay open in the register) |
| docs/plans-milestones/plan-improve-society-fix.md (+ the `f01`–`f03` top-level prompts + the `in-progress/` `f04`–`f17` / `f99` prompts) | [docs/archive/lanes/improve-society/…](lanes/improve-society/) (G06 close, 2026-12-21: the fix-round register + its 22 `f*-prompt.md` briefs; held at F99, closed by G06 — the G06 re-cold-read is appended to the handoff note) |
| docs/plans-milestones/done/inline-editor/… | [docs/archive/lanes/inline-editor/…](lanes/inline-editor/) |
| docs/plans-milestones/done/ip/… | [docs/archive/lanes/ip/…](lanes/ip/) |
| docs/plans-milestones/done/languages-seeded/… | [docs/archive/lanes/languages-seeded/…](lanes/languages-seeded/) |
| docs/plans-milestones/done/m1/… | [docs/archive/lanes/m1/…](lanes/m1/) |
| docs/plans-milestones/done/m10/… | [docs/archive/lanes/m10/…](lanes/m10/) |
| docs/plans-milestones/done/m11/… | [docs/archive/lanes/m11/…](lanes/m11/) |
| docs/plans-milestones/done/m12/… | [docs/archive/lanes/m12/…](lanes/m12/) |
| docs/plans-milestones/done/m13/… | [docs/archive/lanes/m13/…](lanes/m13/) |
| docs/plans-milestones/done/m14/… | [docs/archive/lanes/m14/…](lanes/m14/) |
| docs/plans-milestones/done/m15/… | [docs/archive/lanes/m15/…](lanes/m15/) |
| docs/plans-milestones/done/m16/… | [docs/archive/lanes/m16/…](lanes/m16/) |
| docs/plans-milestones/done/m17/… | [docs/archive/lanes/m17/…](lanes/m17/) |
| docs/plans-milestones/done/m18/… | [docs/archive/lanes/m18/…](lanes/m18/) |
| docs/plans-milestones/done/m19/… | [docs/archive/lanes/m19/…](lanes/m19/) |
| docs/plans-milestones/done/m2/… | [docs/archive/lanes/m2/…](lanes/m2/) |
| docs/plans-milestones/done/m20/… | [docs/archive/lanes/m20/…](lanes/m20/) |
| docs/plans-milestones/done/m21/… | [docs/archive/lanes/m21/…](lanes/m21/) |
| docs/plans-milestones/done/m22/… | [docs/archive/lanes/m22/…](lanes/m22/) |
| docs/plans-milestones/done/m23/… | [docs/archive/lanes/m23/…](lanes/m23/) |
| docs/plans-milestones/done/m24/… | [docs/archive/lanes/m24/…](lanes/m24/) |
| docs/plans-milestones/done/m25/… | [docs/archive/lanes/m25/…](lanes/m25/) |
| docs/plans-milestones/done/m26/… | [docs/archive/lanes/m26/…](lanes/m26/) |
| docs/plans-milestones/done/m27/… | [docs/archive/lanes/m27/…](lanes/m27/) |
| docs/plans-milestones/done/m28/… | [docs/archive/lanes/m28/…](lanes/m28/) |
| docs/plans-milestones/done/m29/… | [docs/archive/lanes/m29/…](lanes/m29/) |
| docs/plans-milestones/done/m3/… | [docs/archive/lanes/m3/…](lanes/m3/) |
| docs/plans-milestones/done/m30/… | [docs/archive/lanes/m30/…](lanes/m30/) |
| docs/plans-milestones/done/m31/… | [docs/archive/lanes/m31/…](lanes/m31/) |
| docs/plans-milestones/done/m32/… | [docs/archive/lanes/m32/…](lanes/m32/) |
| docs/plans-milestones/done/m33/… | [docs/archive/lanes/m33/…](lanes/m33/) |
| docs/plans-milestones/done/m34/… | [docs/archive/lanes/m34/…](lanes/m34/) |
| docs/plans-milestones/done/m35/… | [docs/archive/lanes/m35/…](lanes/m35/) |
| docs/plans-milestones/done/m36/… | [docs/archive/lanes/m36/…](lanes/m36/) |
| docs/plans-milestones/done/m37/… | [docs/archive/lanes/m37/…](lanes/m37/) |
| docs/plans-milestones/done/m3b/… | [docs/archive/lanes/m3b/…](lanes/m3b/) |
| docs/plans-milestones/done/m4/… | [docs/archive/lanes/m4/…](lanes/m4/) |
| docs/plans-milestones/done/m7/… | [docs/archive/lanes/m7/…](lanes/m7/) |
| docs/plans-milestones/done/m8/… | [docs/archive/lanes/m8/…](lanes/m8/) |
| docs/plans-milestones/done/m9/… | [docs/archive/lanes/m9/…](lanes/m9/) |
| docs/plans-milestones/done/media/… | [docs/archive/lanes/media/…](lanes/media/) |
| docs/plans-milestones/done/multilingual/… | [docs/archive/lanes/multilingual/…](lanes/multilingual/) |
| docs/plans-milestones/done/multilingual-ui/… | [docs/archive/lanes/multilingual-ui/…](lanes/multilingual-ui/) |
| docs/plans-milestones/done/notifications/… | [docs/archive/lanes/notifications/…](lanes/notifications/) |
| docs/plans-milestones/done/pages/… | [docs/archive/lanes/pages/…](lanes/pages/) |
| docs/plans-milestones/done/pl/… | [docs/archive/lanes/pl/…](lanes/pl/) |
| docs/plans-milestones/done/prod-hardening/… | [docs/archive/lanes/prod-hardening/…](lanes/prod-hardening/) |
| docs/plans-milestones/done/projects/… | [docs/archive/lanes/projects/…](lanes/projects/) |
| docs/plans-milestones/done/report-targets/… | [docs/archive/lanes/report-targets/…](lanes/report-targets/) |
| docs/plans-milestones/done/rich-content/… | [docs/archive/lanes/rich-content/…](lanes/rich-content/) |
| docs/plans-milestones/done/rich-editor/… | [docs/archive/lanes/rich-editor/…](lanes/rich-editor/) |
| docs/plans-milestones/done/sec/… | [docs/archive/lanes/sec/…](lanes/sec/) |
| docs/plans-milestones/done/sessions/… | [docs/archive/lanes/sessions/…](lanes/sessions/) |
| docs/plans-milestones/done/site/… | [docs/archive/lanes/site/…](lanes/site/) |
| docs/plans-milestones/done/system-pages/… | [docs/archive/lanes/system-pages/…](lanes/system-pages/) |
| docs/plans-milestones/done/tags/… | [docs/archive/lanes/tags/…](lanes/tags/) |
| docs/plans-milestones/done/tbd/… | [docs/archive/lanes/tbd/…](lanes/tbd/) |
| docs/plans-milestones/done/translation-display/… | [docs/archive/lanes/translation-display/…](lanes/translation-display/) |
| docs/plans-milestones/done/user-guides/… | [docs/archive/lanes/user-guides/…](lanes/user-guides/) |
| docs/plans-milestones/done/wysiwyg/… | [docs/archive/lanes/wysiwyg/…](lanes/wysiwyg/) |
| docs/plans-milestones/in-progress/plan-improve-devx.md + dx\*-prompt.md + improve-devx-handoff-notes.md | [docs/archive/lanes/improve-devx/…](lanes/improve-devx/) |

Notes:

- The improve lane's audit harness lives at 	ools/docs/ (moved out of the
  lane folder by D00); the lane's register, audit ledger and handoff note
  followed the folder to `docs/archive/lanes/improve/`.
- `docs/plans-milestones/improve-docs/` (the IMPROVE-DOCS lane register) **moved**
  to `docs/archive/lanes/improve-docs/` at the lane's close (2026-11-02).
- `docs/archive/lanes/improve-docs/baseline-report.txt` is the D00 baseline
  snapshot of the pre-move tree; its `plans-milestones/done/…` rows are the
  correct historical record and are intentionally left untouched (a frozen
  residual, not a broken link).

