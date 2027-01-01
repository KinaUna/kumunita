---
id: k00-cold-start-prompt
title: "K00 — cold-start prompt for the IMPROVE-SOCIETY round-7 agent"
tier: living
kind: plan
status: proposed
audiences: [developer, agent]
related:
  - docs/plans-milestones/plan-improve-society-k.md
  - docs/archive/lanes/improve-society/improve-society-handoff-notes.md
updated: 2027-01-01
---

> **Abstract:** the cold-start prompt for the IMPROVE-SOCIETY round-7 (K)
> agent — unit K01 only: the configured security.txt expiry (KD1, KD2).
> **Who is it for:** the next clean-slate agent picking up round 7.

# K00 — the cold-start prompt

Give this to the next clean-slate, fresh-context agent. Round 7 (the `K`
round) is a **fix round**, measured from `development` at `e1a4ff5d`
(2027-01-01), after a fourth independent verification of `development`
found round 5 holding with one medium item (the security.txt `Expires`
field, H04) and one low item (the inventory Return button's audience). The
contract is
[`plan-improve-society-k.md`](plan-improve-society-k.md) — read it before
touching anything. If `development` has moved, verify with
`git log --oneline -1` and re-read the plan against the new head first.

---

You are picking up IMPROVE-SOCIETY round 7 in
`/home/agent/projects/kumunita`, on branch `development` at `e1a4ff5d`.
Your mission in this session is **unit K01 only** — the configured
security.txt expiry (KD1, KD2). Do not start K02–K99; the plan's order is
K01 → K02 → K03, K04 any time, K99 last.

**Read first, in this order, before touching anything:**

1. `AGENTS.md` (repo root) — commands, conventions, doc-sync rules.
2. `docs/plans-milestones/plan-improve-society-k.md` — **the contract for
   this round**: the Decisions table (KD1–KD3), the Rules for every K unit,
   the units table, and the Definition of Done. Do not expand scope beyond
   K01's row.
3. The handoff's **H round** section (the tail of
   `docs/archive/lanes/improve-society/improve-society-handoff-notes.md`) —
   in particular H04, the red this round supersedes: leg 3 of
   `SecurityTxtResponseTests` was satisfied by serving `UtcNow + 13 months`
   as a bare date, which is what KD1 now replaces with an honest design.
4. The K01 row's "read first" list in the plan:
   `src/Kumunita.Core/CommunityOptions.cs`,
   `src/Kumunita.Web/Controllers/WellKnownController.cs`,
   `tests/Kumunita.Web.Tests/SecurityTxtResponseTests.cs` (leg 3, roughly
   lines 95–120).

**What K01 is (KD1, decided by Per 2027-01-01 — decided, not open):**
security.txt's `Expires` comes from a **configured date-time the operator
renews**: a new `DateTimeOffset? CommunityOptions.SecurityTxtExpires`,
shaped by a pure `SecurityTxtExpiry.Format(DateTimeOffset?)` → the served
value as **RFC 3339 UTC** (`yyyy-MM-ddTHH:mm:ssZ`); `WellKnownController`
serves it; leg 3 of `SecurityTxtResponseTests` is rewritten to the new rule
with **RFC 9116 §2.5.5 quoted in the test comment** (the section names the
requirement level — MUST/SHOULD/RECOMMENDED — per the round's new rule about
tests that pin external standards).

**What K01 must not do:** K02 (the `ConfigWarningsPolicy` warnings) and K03
(the operator docs) come after K01 lands; do not touch
`ConfigWarning.cs` / `ConfigWarningsPolicy.cs` /
`docs/ops/configuration-reference.md` in this unit.

**KD2 is the one open question in your unit** — what the served `Expires`
value is when `SecurityTxtExpires` is **unset** (fresh install, dev, an
operator who never set it). It is marked `// TODO ❓` in the code where the
decision bites (the null branch of `SecurityTxtExpiry.Format`), and you
**ask it, not decide it**: present the options you can defend (a sane
default such as a first-boot-derived date; omitting the field entirely and
saying so in the response; serving a fixed sentinel) and stop for Per's call
before committing the null-path behaviour. A `// TODO ❓` is asked, not
decided — that is a round rule, not a suggestion.

**Rules that bind every K unit** (round 5's rules, unchanged —
see [round 5 rules](../archive/lanes/improve-society/plan-improve-society-h.md#rules-for-every-h-unit)):

- one commit; ≤ ~5 files plus tests.
- a seam-crossing test, **written first and seen failing**, then the code.
- a `// TODO ❓` is asked, not decided.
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

**Commit style:** conventional commits, em dash between feature and detail,
e.g. `fix(core): security.txt Expires is the operator's configured RFC 3339 date-time (KD1)`.
Use `git commit -F <file>` for multi-line bodies, not inline `-m`.

**Definition of Done for K01** (from the plan): tests prove that a
configured date serves exactly that RFC 3339 value; the format test rejects
a bare date; the unset case does what KD2 says (once KD2 is answered). Run
the gates before committing and record their exit codes in the message.

Don't pause mid-unit to check in; stop only on a real blocker (an error, a
missing file, an open decision that needs Per — that is KD2 — or anything
destructive). The full loop is `pwsh tools/check.ps1` (`-Fast` skips the
slow core step); for K01's test leg
`dotnet test tests/Kumunita.Web.Tests --filter SecurityTxtResponseTests`
plus the gates is usually enough until the close. When the unit is done,
say so plainly and hand back — K02 depends on K01, but a fresh agent can
pick it up.