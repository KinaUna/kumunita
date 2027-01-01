---
id: k03-cold-start-prompt
title: "K03 — cold-start prompt for the IMPROVE-SOCIETY round-7 agent"
tier: archive
kind: plan
status: done
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-k.md
  - docs/archive/lanes/improve-society/k02-cold-start-prompt.md
  - docs/archive/lanes/improve-society/improve-society-handoff-notes.md
updated: 2027-01-01
---

> **Abstract:** the cold-start prompt for the IMPROVE-SOCIETY round-7 (K)
> agent — unit K03 only: the operator docs for the configured security.txt
> expiry (KD1). K01 landed at `173e051a`; K02 at `984fb585`. K03 is docs +
> config only — no Core/Web code changes.
> **Who is it for:** the next clean-slate agent picking up round 7 after K02.

# K03 — the cold-start prompt

Give this to the next clean-slate, fresh-context agent. Round 7 (the `K`
round) is a **fix round**, measured from `development` at `e1a4ff5d`
(2027-01-01). K01 (the configured security.txt expiry, KD1/KD2) landed at
`173e051a`; K02 (the four operator warning keys) landed at `984fb585`.
Your mission in this session is **unit K03 only** — the operator docs for
the expiry. Do not start K04–K99; the plan's order is K01 → K02 → K03,
K04 any time, K99 last.

**Read first, in this order, before touching anything:**

1. `AGENTS.md` (repo root) — commands, conventions, doc-sync rules, and
   the doc ↔ code parity pairs.
2. `docs/archive/lanes/improve-society/plan-improve-society-k.md` — **the contract for
   this round**: the Decisions table (KD1–KD3), the Rules for every K unit,
   the units table, and the Definition of Done. Do not expand scope beyond
   K03's row.
3. `docs/DOCS-CONVENTIONS.md` — the shared doc rules (front-matter, the
   Abstract block, the ADR cap, linking). The docs step of `check.ps1`
   enforces these.
4. The two K01 landings — `git show 173e051a --stat` and
   `git show 984fb585 --stat` plus both commit messages (the gates' exit
   codes are recorded there). K03 documents exactly what those commits
   built: `CommunityOptions.SecurityTxtExpires` (K01) and the four
   `securitytxt-expires-*` warning keys (K02).
5. The three files K03 touches:
   `docs/ops/configuration-reference.md` (the per-instance env table),
   `docs/ops/owner-ops-ledger.md` (the owner-ops record), and
   `src/Kumunita.Web/appsettings.Development.json` (the Development
   sample — currently has a `Community` section with `Name` +
   `SupportEmail` only).
6. The K02 shapes the docs must name truthfully:
   `src/Kumunita.Core/SecurityTxtExpiry.cs` (the RFC 3339 UTC shape —
   `yyyy-MM-ddTHH:mm:ssZ`), `ConfigWarning.Keys.SecurityTxtExpires*`
   (the four stable keys), and `src/Kumunita.Core/InstanceStatus/
   ConfigWarningsPolicy.cs` (the firing rules: unset / past / ≤ 30 days /
   > 1 year).

**What K03 is (the plan's K03 row — docs + config only):**

- `docs/ops/configuration-reference.md`: a `Community__SecurityTxtExpires`
  row in the env table — the format (RFC 3339 UTC,
  `yyyy-MM-ddTHH:mm:ssZ`), the ≤ 1 year rule, and the **yearly renewal**
  duty. It must **name the four warning keys** the operator sees on
  `/admin/status` when the posture is wrong:
  `securitytxt-expires-unset`, `securitytxt-expires-soon` (≤ 30 days),
  `securitytxt-expires-past`, `securitytxt-expires-too-far` (> 1 year) —
  the plan's Done-when: "the reference names the warning keys".
- `docs/ops/owner-ops-ledger.md`: a dated row (2027-01-01) — renew the
  expiry before it lapses — with the **blank "last verified" cell** (the
  ledger's own rule: blank = open, that is the point of the column) and the
  "what proves it" cell naming the K02 policy + tests
  (`ConfigWarningsPolicyTests`) as the witness.
- `src/Kumunita.Web/appsettings.Development.json`: a sample
  `SecurityTxtExpires` value in the existing `Community` section — pick a
  plausible future date and keep the JSON valid; the Development posture is
  informational (the K02 warning is not environment-gated).

**What K03 must not do:** no Core/Web code changes (K02 landed the
behaviour); no K04 work (the inventory Return button, KD3 — separate
unit); no ADR (KD1 is already recorded in the plan's Decisions table — a
new ADR is for capabilities that settle a design question, and this one is
settled). Do not touch `docs/dev/code-map.md` by hand — it is generated.

**Rules that bind every K unit** (unchanged from round 5):

- one commit; ≤ ~5 files plus tests (K03 is three files).
- a seam-crossing test, **written first and seen failing** — for a
  docs-only unit the "seam" is the docs gate leg itself: run
  `pwsh tools/docs/docs-check.ps1` (or `pwsh tools/check.ps1 -Only docs`)
  **before** the edit and record which known-shape reds already fire, then
  show the edit adds no new shape. If the plan's Done-when ("docs-check
  green") cannot be met because a pre-existing red fires, prove it against
  `tools/known-reds.json` and say so in the commit — never silently accept.
- a `// TODO ❓` is asked, not decided. K03 has no open question; if one
  appears, stop and ask Per.
- "pre-existing" proved against `tools/known-reds.json`.
- **both Python gates' exit codes in every commit message**:
  `python3 tools/society/society-measure.py --check` and
  `python3 tools/ux/ux-measure.py --check`. An unreported red counts as a
  defect. Keep the baselines honest, never silently re-base.
- a test (or here, a docs-gate check) that pins an external standard
  quotes it: the configuration-reference row should cite **RFC 9116
  §2.5.5** for the `Expires` field shape — the same quote the K01 test
  comment carries — and RFC 9116 recommends a shorter validity window than
  a year, which is the standard behind the > 1 year `-too-far` warning.

**Gotchas K02 hit (they may bite K03 too):**

- **The docs step of `check.ps1` already carries known-shape reds** —
  front-matter (17), ADR ≤ 250 lines (1 over), broken relative links (23),
  archive-frozen (50), ADR index drift (0305/0306). Do not claim any of
  them "fixed" without proving it against the ledger; do not let them grow.
- **The docs Abstract gate** fires on any new doc over 60 lines — K03 adds
  rows to existing docs, not new docs, so this should not fire; if you add
  a doc, give it the standard `> **Abstract:**` block.
- **The JSON edit must stay parseable** — `appsettings.Development.json`
  is embedded/loaded at boot; validate with
  `python3 -c "import json;json.load(open('src/Kumunita.Web/appsettings.Development.json'))"`
  before committing.
- **The localization registries are closed-set pinned** — K03 adds no keys
  (the warning keys landed in K02), so the parity tests must show the same
  red set as at `984fb585`. If a new red appears, it is yours.
- **The web step carries 2 known reds** (`SecGate.DataClassCoverageTests`
  ×2, first red `20d04311`, owner improve-sec IS24) — proved against
  `tools/known-reds.json`; they are not your regressions.
- **No new test file at a test project's root** — the `test-files-at-root`
  devx ratchet is shrink-only (limit 142). K03 should add no test files at
  all; if you find yourself adding one, put it in the context folder.

**Commit style:** conventional commits, em dash between feature and detail,
e.g. `docs(ops): configuration reference names the security.txt expiry knob
and its warning keys (KD1)`. Use `git commit -F <file>` for multi-line
bodies, not inline `-m`.

**Definition of Done for K03** (from the plan): `docs-check.ps1` green (or
its failures proven identical to the ledger), and the configuration
reference names the warning keys. Run the gates before committing and
record their exit codes in the message.

Don't pause mid-unit to check in; stop only on a real blocker (an error, a
missing file, an open decision that needs Per, or anything destructive). The
full loop is `pwsh tools/check.ps1` (`-Fast` skips the slow core step); for
K03's leg `pwsh tools/check.ps1 -Only docs` plus the two Python gates is
usually enough until the close — but run the full loop once before handing
back, since the Development appsettings sample feeds the web step's boot.
When the unit is done, say so plainly and hand back — K99 (the cold read)
depends on every unit; K04 is independent.