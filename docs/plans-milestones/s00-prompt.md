---
id: s00-prompt
title: "Prompt: IMPROVE-SOCIETY S00 — the measurement gate"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/DOCS-CONVENTIONS.md
  - docs/archive/lanes/improve-ux/x01-prompt.md
lane: improve-society
updated: 2026-11-22
---

> **Abstract:** copy-ready prompt for a fresh agent implementing IMPROVE-SOCIETY
> **S00** — the first unit of the lane: `tools/society/society-measure.py` +
> the baseline JSON, so every later unit has a ratchet to protect the gains.
> The lane itself is scale A (inclusion) of the IMPROVE round; S00 ships
> **no product code**, only the gate.
> **Who is it for:** the next coding agent (fresh context). **When to read the
> rest:** when starting S00 (the lane's opening unit — no dependencies).

# Fresh-context prompt: IMPROVE-SOCIETY S00

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](plan-improve-society.md) is merged; the next unit
is **S00** (the plan's "Lane" table, first row):

> **S00** — this plan + `tools/society/society-measure.py` + baseline.
> **Done when:** plan merged. (The plan is merged — your part is the
> script + baseline.)

This is **gate-only work**: one new Python script, one new baseline file,
and **no other changes**. Do not touch product code, views, or the UX
script. The script's job is to measure the scale-A findings (E1–E11) so that
every unit that fixes one can prove it, and so that later sessions can't
silently regress what the lane has already fixed.

## The house pattern to copy

`tools/ux/ux-measure.py` + `tools/ux/ux-baseline.json` (IMPROVE-UX X01) is
the reference implementation. Mirror its shape:

- `TRACKED` tuple of category names, one `count_<name>()` per category,
  a `measure()` dict, a `report()` table, and a `--check` flag that fails
  (exit 1) when a tracked count **exceeds** the baseline. Counts below the
  baseline are fine — the baseline is a ratchet, not a target.
- `tools/ux/ux-baseline.json` shows the exact baseline format
  (`version`, `generated`, `generated_from` with the provenance prose,
  `counts` object). The UX baseline carries a `generated_from` history;
  yours starts with the S00 provenance and the first commit's
  `generated_from` line.
- The CI wiring (the `society-report` job) is **S01**, not this unit — do
  not add it.

## Deliverables

1. **`tools/society/society-measure.py`** — Python 3 stdlib only, same
   structure as `ux-measure.py` (argparse `--check` / hidden `--baseline`).
   Categories and their counting rules:

   | Category | Rule |
   |---|---|
   | `html_lang_static` | 1 if any file under `src/Kumunita.Web/Views/Shared/` matches `<html` with a literal `lang="..."` (quoted constant, not a Razor `@` expression), else 0. |
   | `ugc_render_no_lang` | Views that render user-authored text without a `lang`/`dir` attribute in the file. Define the file list explicitly in the script (the plan's I05–I07 batches name all of them); support a `survivors` list inside the script — a named file in it is excluded and must carry a one-line comment justifying why it has no stored language. Start the survivor list empty. |
   | `email_bound_account_paths` | Across the two account-creation seams — `src/Kumunita.Core/Identity/IIdentityService.cs` and `src/Kumunita.Core/Identity/IInvitationService.cs` — count public interface methods whose name starts `Register` or contains `Invite` and whose parameters include an email (`string email` / `emailAddress`). Exempt any method whose name contains `Managed`. Today this is 3 (sign-up, invitation, guardian child). |
   | `kiosk_no_pause` | 1 if `src/Kumunita.Web/client/lib/kiosk.ts` has no pause affordance (look for `aria-pressed`, `kiosk-pause`, or a Space/KeyS toggle), else 0. |
   | `guide_long_sentences_en` | Sentences longer than 25 words across `src/Kumunita.Core/Bootstrap/GuidePages/en/*.md` — split on sentence-final punctuation outside code fences, ignore headings and list markers; count prose words. |

   Keep each counter dumb and readable (regex + file walk, the way
   `count_jargon()` and `count_a11y()` do it) — this script will be re-read
   by many future sessions.

2. **`tools/society/society-baseline.json`** — the measured counts at this
   commit, format as above, plus an **`"expect": {}`** object that starts
   empty. Later units add expectations there (per the plan's DoD:
   `skip_link`, `print_stylesheet`, `rtl_dir_support`,
   `managed_account_path`, `delegation_surface` become true as their units
   land); `--check` must also **fail when an expectation is false or
   missing**. The plan's Evidence table (E1–E11) gives the expected
   baseline shape: `html_lang_static` 1, `kiosk_no_pause` 1,
   `email_bound_account_paths` 3, `guide_long_sentences_en` ≈ 89,
   `ugc_render_no_lang` ≈ 21 — sanity-check your output against it and
   adjust the *rules* if they disagree, not the numbers by hand.

## Gates before you commit

- `python3 tools/society/society-measure.py` → exit 0, prints the table.
- `python3 tools/society/society-measure.py --check` → exit 0 at baseline.
- Tamper-test: raise any count one and re-run `--check` → it must **fail**
  with a named category. Restore.
- `git diff --name-status` shows exactly: the two new
  `tools/society/` files (and nothing else).

## Commit

One commit, house style (conventional, em dash, lane reference):

    feat(gates): society measurements — society-measure.py + baseline (IMPROVE-SOCIETY S00)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body).
