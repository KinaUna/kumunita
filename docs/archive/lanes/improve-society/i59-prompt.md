---
id: i59-prompt
title: "Prompt: IMPROVE-SOCIETY I59 — the lane close-flip (scale A)"
tier: archive
kind: plan
status: done
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society.md
  - docs/archive/lanes/improve-society/i58-prompt.md
  - docs/archive/lanes/improve-society/i57-prompt.md
lane: improve-society
updated: 2026-12-15
landed: db07ba9f
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I59** — the lane close-flip for scale A. I58
> (the de/fr/da guide re-sync) landed at `72347954`; the plan's E8
> table has **no unit after I58**, so the remaining Definition-of-Done
> items close the lane. **Done when:** the DoD's five items are green
> and the close-flip convention's members are stamped. **Who is it
> for:** the next coding agent (fresh context). **When to read the
> rest:** when starting I59 — read the plan's Definition of Done
> section and the close-flip convention notes first.

# Fresh-context prompt: IMPROVE-SOCIETY I59

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](plan-improve-society.md) is merged;
I55 landed at `99fdb013`, I56 at `0ffc19cb`, I57 at `4d5e4b00`, I58
(the de/fr/da guide re-sync) at `72347954`. The E8 table's last row
is **I58** — there is no plan card after it. The remaining scale-A
work is the **Definition of Done** itself, which I59 executes:

> 1. `society-measure.py --check` green; counts at or below:
>    `html_lang_static` 0, `ugc_render_no_lang` ≤ justified survivors,
>    `email_bound_account_paths` ≤ 3 **with** `managed_account_path`
>    true, `kiosk_no_pause` 0, `guide_long_sentences_en` ≤ 5.
> 2. `expect` gains `skip_link`, `print_stylesheet`, `rtl_dir_support`,
>    `delegation_surface`.
> 3. ADR 0308 merged; I36/I51 SEC notes recorded; E11 confirmed or
>    dismissed.
> 4. `ux-measure.py --check`, `dotnet build`, unit + integration
>    tests, translation parity green.
> 5. Handoff note with before → after and anything held, honestly.

## Current state (measured at `72347954`, do not assume — verify)

- **DoD item 1 is already green**: `html_lang_static` 0,
  `ugc_render_no_lang` 9, `email_bound_account_paths` 3,
  `kiosk_no_pause` 0, `guide_long_sentences_en` 0 — society-measure
  exits 0. The baseline JSON still carries the S00 counts (1 / 21 / 1 /
  89) because counts ratchet down without re-baselining; consider
  refreshing them with a note as part of the close (the file's
  `generated_from` is the ledger of every flip — keep it honest).
- **DoD item 2 is already green**: `expect` carries `skip_link`,
  `print_stylesheet`, `rtl_dir_support`, `managed_account_path` — and
  the measure also emits a `delegation_surface` truth value (currently
  measured true via `IUserInfoService.cs` seam check) that is NOT in
  the baseline `expect` block. Verify and, if true, add it so the gate
  pins it.
- **DoD item 3**: check whether `docs/adr/0308-*.md` exists; if not,
  write it per [`docs/DOCS-CONVENTIONS.md`](../../../DOCS-CONVENTIONS.md)
  (numbered after the current highest ADR). I36/I51 SEC notes: check
  `docs/SECURITY-AUDIT.md` / the SEC lane's records. E11: find it in
  the plan's Evidence table and confirm or dismiss it in the handoff.
- **The lane close-flip convention** (see the repo memory note
  `lanes-close-flip-convention.md` and the IMPROVE-SEC/DX37
  precedents) has 6+ members: README named-lane row, `WhatsNew.cs`
  head entry, `docs/STATUS.md` shipped note, `docs/ARCHITECTURE.md`
  durable-fact line, `docs/adr/README.md` index, `WhatsNewTests.cs`
  head-pin (the 9-row positional cascade!), plus the archive members
  (`docs/archive/README.md` index row, `docs/archive/REDIRECTS.md`).
  `MilestonesTests.cs` stays byte-identical for a named lane.
- **The archive move**: the lane's plan register + unit prompt briefs
  move to `docs/archive/lanes/improve-society/`. Broken-link baseline:
  archiving breaks the plan's internal links and the
  `plans-milestones/README.md` pointer — re-point and verify the net
  broken-link count returns to baseline.
- **DoD item 4** is mostly green already (`ux-measure.py --check`
  exits 0); run `pwsh tools/check.ps1` (the full loop, not `-Fast`)
  for the build/tests/translation-parity verdict.

## Rules

- Follow the close-flip convention exactly — the `WhatsNewTests`
  head-pin is the easy one to miss (9 positional assertions fail).
- No code change beyond the close-flip members (no new features;
  `WhatsNewTests.cs`/`MilestonesTests.cs` pins only where the
  convention requires).
- Honest handoff: anything held (known reds carried, E11 verdict,
  DoD deviations) goes in the handoff note, not smoothed over.

## Gates before you commit

1. `python3 tools/society/society-measure.py --check` → exit 0.
2. `pwsh tools/check.ps1` — full loop; red set identical to baseline
   except where the close legitimately flips something green.
3. `python3 tools/ux/ux-measure.py --check` → exit 0.
4. `dotnet exec tests/Kumunita.Web.Tests/bin/Debug/net10.0/Kumunita.Web.Tests.dll -class 'Kumunita.Web.Tests.WhatsNewTests'`
   and `-class 'Kumunita.Web.Tests.MilestonesTests'` — both green.
5. Broken-link gate back to its pre-close baseline.

## Commit

One commit, house style (em dash, lane reference):

    docs(society): the IMPROVE-SOCIETY lane close — scale A done (I01–I58)

Write the message to a file and commit with `git commit -F <file>`
(never inline `-m` with a long body). Note the before → after counts
and anything held.

After the commit: stamp this file's front matter with `landed: <hash>`.
The lane is then closed — update `docs/plans-milestones/README.md` to
point at the archive, and record the close in `docs/STATUS.md`.