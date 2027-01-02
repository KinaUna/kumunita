---
id: a13-broken-links-prompt
title: "A13 — repair the 22 broken relative .md links"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md
  - docs/DOCS-CONVENTIONS.md
lane: audit-2027-01-02
updated: 2027-01-02
---

> **Abstract:** cold-start prompt for unit A13 — fix all 22 broken
> relative Markdown links reported by docs-check gate 4, retargeting
> each to its real home or removing the dead mention. **Who is it for:**
> a clean-slate agent with a ~50K-token window. **When to read the
> rest:** you are dispatched A13 only, after A11 has landed.

# A13 — broken links

You are picking up unit **A13** of the audit-remediation lane in
`/home/agent/projects/kumunita`, on branch `development`, measured from
`eb1d8b1e`. This unit runs **after A11** (ADR 0304 trim + index).
The contract is [`plan-audit-remediation.md`](plan-audit-remediation.md)
— read its §Rules first.

**Read first, in order:**

1. `AGENTS.md` (repo root).
2. `docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md` (§Rules).
3. `docs/DOCS-CONVENTIONS.md` — the linking rule ("link, don't
   backtick"): a path mention becomes a relative link to the real file.
4. `tools/docs/docs-check.ps1` gate 4 (the regex is
   `\[([^\]]*)\]\(([^)]+)\)`; a link is broken if its relative target
   does not exist — anchors and `http(s)://` links are not checked).
5. Each source file in the table below — read only the lines around
   the broken link.

## Ground truth — the 22 broken links (audit output)

| Source | Broken target | Real home (verify) |
|---|---|---|
| `docs/archive/lanes/code-hygiene/plan-code-hygiene.md` | `in-progress/u00-clean-slate-brief.md` | `u00-clean-slate-brief.md` (same folder) |
| `docs/archive/lanes/code-hygiene/plan-code-hygiene.md` | `../dev/testing-and-ci.md` | `../../dev/testing-and-ci.md` |
| `docs/archive/lanes/improve-devx/dx03-prompt.md` | `branch-flow.md` | `../../dev/branch-flow.md` |
| `docs/archive/lanes/improve-devx/dx04-prompt.md` | `../../docs/dev/testing-and-ci.md` | `../../dev/testing-and-ci.md` |
| `docs/archive/lanes/improve-devx/dx15-prompt.md` | `../adr/0004.md` | `../../adr/0004-data-persistence-and-schema-evolution.md` |
| `docs/archive/lanes/improve-devx/dx16-prompt.md` | `docs/dev/code-map.md` | `../../dev/code-map.md` |
| `docs/archive/lanes/improve-devx/dx20-prompt.md` | `../dev/branch-flow.md` | `../../dev/branch-flow.md` |
| `docs/archive/lanes/improve-devx/improve-devx-handoff-notes.md` | `0NNN-….md` (placeholder) | Delete the link (keep the sentence, drop the brackets/target) — it is a template placeholder, not a real file. |
| `docs/archive/lanes/improve-sec/improve-sec-handoff-notes.md` | `data-classes.md` | `../../adr/0298-data-classes-in-code.md` (the data-classes ADR) |
| `docs/archive/lanes/improve-sec/is09-prompt.md` | `data-classes.md` (×2) | Same as above. |
| `docs/archive/lanes/improve-sec/is30-prompt.md` | `../adr/0299-instance-export-operator-gated.md` | `../../adr/0299-instance-export-operator-gated.md` (depth) |
| `docs/archive/lanes/improve-sec/plan-improve-sec.md` | `../../ARCHITECTURE.md` | `../../../ARCHITECTURE.md` |
| `docs/archive/lanes/improve-sec/plan-improve-sec.md` | `../../archive/lanes/sec/plan-sec-remediation.md` | `../sec/plan-sec-remediation.md` (verify the `sec/` lane exists; if not, delete the link) |
| `docs/archive/lanes/improve-sec/plan-improve-sec.md` | `../../archive/lanes/sec/sec-handoff-notes.md` | Same check as above. |
| `docs/archive/lanes/improve-society/plan-improve-society-h.md` | `../../archive/lanes/improve-society/plan-improve-society-g.md` | `plan-improve-society-g.md` (same folder) |
| `docs/design/improve-sec-design.md` | `../plans-milestones/plan-improve-sec.md` (×2) | `../archive/lanes/improve-sec/plan-improve-sec.md` |
| `docs/ops/owner-ops-ledger.md` | `../adr/0050-signup-gate.md` | `../adr/0050-admin-managed-signup-gate-open-or-invitation-only.md` |
| `docs/security/decisions-open-items.md` | `../plans-milestones/plan-improve-sec.md` (×3) | `../archive/lanes/improve-sec/plan-improve-sec.md` |

Before editing, run the gate yourself to confirm this list is current
(HEAD may have moved). "Verify" means: the target file exists on disk
at that path. If a proposed real home does not exist either, delete
the link and keep the prose — never invent a target.

## What to do

1. Fix each link in place (relative path only; do not rewrite the
   surrounding sentence unless the placeholder case requires it).
2. Re-run gate 4 until `[OK]`; if the gate reports a *new* broken link
   you introduced, fix it here; if it reports one you did not touch,
   stop and report.

## Exit gate (run exactly this, in order)

```bash
pwsh -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/docs/docs-check.ps1 | grep -E '^(\[FAIL\]|\[OK\]) 4 |^docs-check'
```

Gate 4 must be `[OK]`. Also run `python3 tools/society/society-measure.py --check`
and `python3 tools/ux/ux-measure.py --check`; record both exit codes in
the commit message.

## Commit

One commit, only the link-bearing files in the table:

```
docs: repair the 22 broken relative .md links — …
```

When done, hand back.
