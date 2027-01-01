---
id: k02-cold-start-prompt
title: "K02 — cold-start prompt for the IMPROVE-SOCIETY round-7 agent"
tier: archive
kind: plan
status: done
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-k.md
  - docs/archive/lanes/improve-society/k00-cold-start-prompt.md
  - docs/archive/lanes/improve-society/improve-society-handoff-notes.md
updated: 2027-01-01
---

> **Abstract:** the cold-start prompt for the IMPROVE-SOCIETY round-7 (K)
> agent — unit K02 only: the operator warnings for the security.txt expiry
> (KD1). K01 landed at `173e051a`; K02 builds the four closed-set warning
> keys on top of it.
> **Who is it for:** the next clean-slate agent picking up round 7 after K01.

# K02 — the cold-start prompt

Give this to the next clean-slate, fresh-context agent. Round 7 (the `K`
round) is a **fix round**, measured from `development` at `e1a4ff5d`
(2027-01-01). K01 (the configured security.txt expiry, KD1/KD2) landed at
`173e051a`. Your mission in this session is **unit K02 only** — the operator
warnings for the expiry. Do not start K03–K99; the plan's order is
K01 → K02 → K03, K04 any time, K99 last.

**Read first, in this order, before touching anything:**

1. `AGENTS.md` (repo root) — commands, conventions, doc-sync rules.
2. `docs/archive/lanes/improve-society/plan-improve-society-k.md` — **the contract for
   this round**: the Decisions table (KD1–KD3), the Rules for every K unit,
   the units table, and the Definition of Done. Do not expand scope beyond
   K02's row.
3. The K01 landing — `git show 173e051a --stat` and the K01 commit message
   (the gates' exit codes are recorded there). K02 depends on K01: the
   warning keys describe the expiry K01 introduced.
4. The K02 row's "read first" list in the plan:
   `src/Kumunita.Core/InstanceStatus/ConfigWarning.cs`,
   `ConfigWarningsPolicy.cs`, `InstanceStatusService.cs`;
   `tests/Kumunita.Core.Tests/InstanceStatus/ConfigWarningsPolicyTests.cs`.
5. The UI mapping the keys must fit:
   `src/Kumunita.Web/Views/AdminStatus/Index.cshtml` (the `WarningKey`
   helper maps a stable key to `admin.status.warning.<underscored>`), and
   the four-language key registries
   `src/Kumunita.Core/Localization/Keys/{en,de,fr,da}/admin.json` (plus
   the `_unreviewed.json` sidecars).

**What K02 is (KD1, decided by Per 2027-01-01 — decided, not open):**
the admin config warnings gain the security.txt expiry posture.
`ConfigWarningInputs` gains the configured expiry and "now";
`ConfigWarningsPolicy.Evaluate` emits the closed-set keys
`securitytxt-expires-unset`, `securitytxt-expires-soon` (≤ 30 days),
`securitytxt-expires-past`, `securitytxt-expires-too-far` (> 1 year), each
with a secret-free reason; `InstanceStatusService` supplies the inputs from
`CommunityOptions.SecurityTxtExpires`; the four keys are registered in
en/de/fr/da.

**The rule set each key fires on (from KD1's row — implement exactly this):**

- `-unset` — `SecurityTxtExpires` is null. (KD2, Per 2027-01-01: the served
  file omits the `Expires` field entirely when unset — the warning is the
  operator's nudge to configure it.)
- `-soon` — set, and ≤ 30 days from now.
- `-past` — set, and already past. (The file still serves it — a stale file
  is the honest signal RFC 9116 intends; the warning tells the operator to
  renew.)
- `-too-far` — set, and more than 1 year away.

**Boundary discipline:** the 30-day and 1-year boundaries are the test's
job — pin them in `ConfigWarningsPolicyTests` (e.g. exactly 30 days fires
`-soon`, exactly 1 year + 1 second fires `-too-far`; decide the inclusive/
exclusive edge and state it in the test's comment). A test that pins an
external standard quotes it (RFC 9116 §2.5.5 where relevant — K01's
`SecurityTxtExpiry.Format` is the shape the warning describes).

**What K02 must not do:** K03 (the operator docs —
`docs/ops/configuration-reference.md`, `owner-ops-ledger.md`, the
Development appsettings sample) comes after K02 lands; do not touch those
files in this unit. K04 (the inventory Return button, KD3) is a separate
unit with no dependency on K02.

**Rules that bind every K unit** (round 5's rules, unchanged —
see [round 5 rules](plan-improve-society-h.md#rules-for-every-h-unit)):

- one commit; ≤ ~5 files plus tests.
- a seam-crossing test, **written first and seen failing**, then the code.
- a `// TODO ❓` is asked, not decided. (KD1/KD2 are decided — K02 has no
  open question; if one appears, stop and ask Per.)
- "pre-existing" proved against `tools/known-reds.json`.
- **both Python gates' exit codes in every commit message**:
  `python3 tools/society/society-measure.py --check` and
  `python3 tools/ux/ux-measure.py --check`. An unreported red counts as a
  defect. Since round 5 the UX gate is CI-enforced — keep the baselines
  honest, never silently re-base.
- the addition this round: **a test that pins an external standard quotes
  it** (RFC / WCAG section + requirement level). If the code and the
  standard disagree, fix whichever contradicts the standard and say which in
  the commit — that is the H04 lesson.

**Gotchas K01 hit (they will bite K02 too):**

- **The `test-files-at-root` devx ratchet is shrink-only (limit 142).** A new
  test file at a test project's *root* bumps the count and fails the devx
  step. K02's tests belong in `tests/Kumunita.Core.Tests/InstanceStatus/`
  (the context folder already exists — `ConfigWarningsPolicyTests.cs` is
  there); do not add root-level test files.
- **The docs Abstract gate** ("Abstract on every non-ADR doc > 60 lines")
  fires on any new doc over 60 lines — give it the standard
  `> **Abstract:**` block if you add one.
- **`docs/dev/code-map.md` is generated** — if you add a Core file or
  context, run `pwsh tools/devx/code-map.ps1` and commit the regenerated
  map with the unit.
- **The web step carries 2 known reds** (`SecGate.DataClassCoverageTests`
  ×2, first red `20d04311`, owner improve-sec IS24) — proved against
  `tools/known-reds.json`; they are not your regressions. The docs/code
  steps carry pre-existing known shapes (front-matter 17, ADR index drift
  0305/0306, boundary violations) — same rule: prove against the ledger,
  never claim a known red is "fixed" without proving it.
- **Localization key registries are closed-set pinned:** adding the four
  keys to en/de/fr/da `admin.json` moves the count pins in
  `EmbeddedResourceParityTests` / `KnownTranslationKeys_ParityTests`
  (several are already known-red on the fr side — check
  `tools/known-reds.json` before claiming a red is new). The
  `KnownTranslationKeys_ParityTests` fr-count red is pre-existing; do not
  silently re-base it.

**Commit style:** conventional commits, em dash between feature and detail,
e.g. `feat(core): config warnings flag the security.txt expiry posture (KD1)`.
Use `git commit -F <file>` for multi-line bodies, not inline `-m`.

**Definition of Done for K02** (from the plan): policy tests per key incl.
the 30-day boundary; the admin status notice render test shows the `-soon`
warning. Run the gates before committing and record their exit codes in the
message.

Don't pause mid-unit to check in; stop only on a real blocker (an error, a
missing file, an open decision that needs Per, or anything destructive). The
full loop is `pwsh tools/check.ps1` (`-Fast` skips the slow core step); for
K02's test leg
`dotnet test tests/Kumunita.Core.Tests --filter ConfigWarningsPolicyTests`
plus the gates is usually enough until the close. When the unit is done,
say so plainly and hand back — K03 depends on K02, but a fresh agent can
pick it up.