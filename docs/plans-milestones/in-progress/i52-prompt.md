---
id: i52-prompt
title: "Prompt: IMPROVE-SOCIETY I52 — the governance guidance docs (helping a neighbor)"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society.md
  - docs/plans-milestones/in-progress/i47-prompt.md
lane: improve-society
updated: 2026-12-14
landed: e64e16de
---

> **Abstract:** copy-ready prompt for a fresh agent implementing
> IMPROVE-SOCIETY **I52** — the governance guidance docs for the
> managed-account cluster: the "Helping a neighbor" help guide (en + 3),
> the paper consent template, the helper responsibilities, the 12-month
> review. **Done when:** the guide is reachable from the request form.
> **Who is it for:** the next coding agent (fresh context). **When to
> read the rest:** when starting I52 — I39 landed at `8c56db38` (the Web
> surfaces), I40 at `bba7dd35` (the notification lane); read ADR 0308
> D1–D4 first.

# Fresh-context prompt: IMPROVE-SOCIETY I52

You are working in the Kumunita repository on `development`. The plan
[`plan-improve-society.md`](../plan-improve-society.md) is merged; the
managed-account cluster is built: **I31–I46 + I48–I51 are landed** (the
request → approve lane, the helper grant seams, the Web surfaces, the
upgrade lane, the notification lane I40 `bba7dd35`, the `ActedById`
write lanes, the `_Byline` batches). The next unit is **I52**:

> **I52** — Governance guidance: help guide "Helping a neighbor"
> (en + 3), paper consent template, helper responsibilities, the
> 12-month review — docs only. **Depends:** I39. **Done when:** guide
> reachable from the request form.

Current state you are building on:

- **The guide shape exists:** `src/Kumunita.Core/Bootstrap/GuidePages/`
  carries the resident guides as embedded markdown (`{lang}/<slug>.md` +
  `order.json` + `parent-map.json`) — read `GuidePages/en/child-accounts.md`
  (the ADR 0028/0038 guardian guide) as the shape precedent. The seed
  path (`FirstBootSeeder` / `SeededContentCatalog`) materializes them; the
  completeness view + the four-language parity tests pin the shape — a new
  guide is a new file in all four languages, or a deliberately-listed gap
  (check `EmbeddedResourceParityTests`' intentionally-missing lists before
  assuming).
- **The request form exists (I39):** `ManagedAccountsController` +
  `Views/ManagedAccounts/RequestForm.cshtml` — the done-when is the guide
  reachable from that form (a link, the shape the request form's flash /
  lede already use). Do not invent a new resident-facing page for it.
- **The consent attestation exists (I33):** the request form's
  `ConsentAttested` checkbox is the in-product attestation; the plan card
  asks for the **paper** consent template — a governance doc, not a new
  form field. Where governance docs live in this repo is yours to find
  (search `docs/` for the existing consent / governance shapes before
  writing; if none exists, the docs-only lane means a `docs/` file, not a
  guide-page file — check both and pick the shape the repo already uses).

## Rules

- **Docs only:** no code change to a service, controller, or view beyond
  the link that makes the guide reachable from the request form (the
  done-when). No new notification kind, no schema change.
- New UI strings (the guide's title / lede, the form's link label) go
  through the closed key registry (`Localization/Keys/{en,de,fr,da}/`) if
  they are `kw-l` keys; the guide pages themselves are embedded markdown
  per language.
- The four-language parity tests (`EmbeddedResourceParityTests`,
  `KnownTranslationKeys_ParityTests`, the completeness view) are the
  gate — a new en guide key without its de/fr/da counterpart fails them.
- House comment rule: cite ADR 0308, never unit codes like `I52` in code
  comments (the lane-code ratchet — `tools/devx/devx-check.ps1`).

## Gates before you commit

1. `pwsh tools/check.ps1 -Fast` — the red set must be identical to
   baseline (`git stash -u` + re-run; do not assume counts). The `web` /
   `docs` / `code` steps carry pre-existing reds; the `devx` code-map step
   goes stale whenever the context list changes — regenerate with
   `pwsh tools/devx/code-map.ps1` if it fails on your diff.
2. The guide parity / completeness tests pass under the assembly fixture
   (mirror the existing guide tests' boot).
3. `python3 tools/society/society-measure.py --check` → exit 0;
   `python3 tools/ux/ux-measure.py --check` → exit 0.

## Commit

One commit, house style (em dash, lane reference):

    docs(governance): the managed-account governance guidance — helping a neighbor (IMPROVE-SOCIETY I52)

Write the message to a file and commit with `git commit -F <file>` (never
inline `-m` with a long body). Note which ADR 0308 decisions the docs
record and what stays out of scope.

After the commit: stamp this file's front matter with `landed: <hash>`.
The following units are **I55–I58** (the guide-sentence rewrites + the
de/fr/da re-sync — the plan's next rows); write the next prompt brief.