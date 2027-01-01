---
id: plan-improve-society-k
title: "Plan: IMPROVE-SOCIETY round 7 — a security.txt expiry the operator owns"
tier: living
kind: plan
status: proposed
audiences: [developer, agent, operator]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-h.md
  - docs/ops/configuration-reference.md
  - docs/ops/owner-ops-ledger.md
lane: improve-society
updated: 2027-01-01
---

> **Abstract:** the seventh round of IMPROVE-SOCIETY scale A. A fourth
> independent verification of `development` @ `e1a4ff5d` found round 5
> holding, with one medium item and one low item. (P1) H04 made
> security.txt serve `Expires = UtcNow + 13 months` as a bare date, to
> satisfy a test that requires "more than 12 months out". RFC 9116
> recommends less than a year and an RFC 3339 date-time, and a date that
> always rolls forward never goes stale, which defeats the field. (P2) The
> inventory Return button shows to anyone who ever borrowed the item. Per
> decided KD1 on 2027-01-01: the expiry is a configured date-time the
> operator renews. It is checked to be in the future and less than a year
> away, and the existing admin config warnings flag it 30 days ahead. One
> question (KD2, the unset case) sits at K01. **Who is it for:** whoever
> picks up a `K` unit, and the cold reader at K99.

# Plan: IMPROVE-SOCIETY round 7

Measured from `development` `e1a4ff5d` (2027-01-01). The evidence is in
the project doc `claude/improve-society-verification-r3.md`, round 4.

## Decisions

| # | Decision | Status |
|---|---|---|
| KD1 | security.txt's `Expires` comes from a **configured date-time the operator renews**: `Community:SecurityTxtExpires`, served as RFC 3339 UTC (`yyyy-MM-ddTHH:mm:ssZ`). The test asserts RFC 3339 format, **in the future** and **≤ 1 year away**. `ConfigWarningsPolicy` warns when it is unset, **within 30 days**, past, or more than a year away. An operator who forgets to renew gets a stale file, which is the honest signal RFC 9116 intends | **decided by Per, 2027-01-01** |
| KD2 | `// TODO ❓` What security.txt serves when `SecurityTxtExpires` is **unset** (fresh, dev, or an operator who never set it) | **open — K01** |
| KD3 | The Return button shows only to the holder of the **open** checkout (the lane's own rule). `IsOpenLoanHolder` filters `history` to the checkout with no check-in time | follows the lane's rule (H01a) |

## Rules for every K unit

Round 5's rules apply unchanged
([round 5 rules](../../archive/lanes/improve-society/plan-improve-society-h.md#rules-for-every-h-unit)):

- one commit
- ≤ ~5 files plus tests
- a seam-crossing test, written first and seen failing
- a `// TODO ❓` is asked, not decided
- "pre-existing" proved against `tools/known-reds.json`
- **both Python gates' exit codes in every commit message**

One addition: **a test that pins an external standard quotes it.** When a
test asserts an RFC or WCAG rule, its comment names the section and the
requirement level (MUST/SHOULD/RECOMMENDED). If the code and the standard
disagree, fix whichever contradicts the standard and say which in the
commit. That is the H04 lesson.

## The units

| # | Unit | Read first | Depends | Done when |
|---|---|---|---|---|
| K01 | **Configured expiry** (KD1, KD2): `CommunityOptions.SecurityTxtExpires` (`DateTimeOffset?`) + a pure `SecurityTxtExpiry.Format(DateTimeOffset?)` → the served value (RFC 3339 UTC) or KD2's answer for null; `WellKnownController` serves it; `SecurityTxtResponseTests` leg 3 rewritten per the new rule (RFC 9116 §2.5.5 quoted) | `Core/CommunityOptions.cs`; `Web/Controllers/WellKnownController.cs`; `tests/Kumunita.Web.Tests/SecurityTxtResponseTests.cs:95-120` | — | tests: a configured date serves exactly that RFC 3339 value; the format test rejects a bare date; the unset case does what KD2 says |
| K02 | **Operator warnings** (KD1): `ConfigWarningInputs` gains the configured expiry and "now"; `ConfigWarningsPolicy` emits closed-set keys `securitytxt-expires-unset`, `-soon` (≤ 30 days), `-past`, `-too-far` (> 1 year) with reasons; `InstanceStatusService` supplies the inputs; keys en/de/fr/da | `Core/InstanceStatus/ConfigWarning.cs`, `ConfigWarningsPolicy.cs`, `InstanceStatusService.cs`; `tests/Kumunita.Core.Tests/InstanceStatus/ConfigWarningsPolicyTests.cs` | K01 | policy tests per key incl. the 30-day boundary; the admin status notice render test shows the `-soon` warning |
| K03 | **Operator docs**: `Community:SecurityTxtExpires` in `docs/ops/configuration-reference.md` (format, the ≤ 1 year rule, the yearly renewal); a dated line in `owner-ops-ledger.md` (renew before it expires); the Development appsettings gets a sample value — docs + config only | those files; `src/Kumunita.Web/appsettings.Development.json` | K01, K02 | `docs-check.ps1` green; the reference names the warning keys |
| K04 | **Return only for the open loan** (KD3): `IsOpenLoanHolder` considers only the open checkout (`CheckedInAt is null`), matching `CheckInAsync` | `Web/Controllers/InventoryController.cs` (`IsOpenLoanHolder`, the detail action) | — | render test: a past borrower sees no Return while someone else holds the item; the current holder (or the helper acting as them) does |
| K99 | **Cold read**: with an expiry configured 10 months out, `/.well-known/security.txt` serves it as RFC 3339; set it 20 days out → the admin notice shows `-soon`; past → `-past` and the file still serves it; unset → KD2's behaviour + `-unset`; inventory: a past borrower sees no Return; both gates exit 0 | the round-7 plan; the running app | all | handoff section appended; held close if anything fails |

Order: K01 → K02 → K03; K04 any time; then K99.

## Definition of Done

1. security.txt's `Expires` is the operator's configured RFC 3339 date-time, tested for format and the ≤ 1 year rule, with RFC 9116 §2.5.5 quoted in the test.
2. The admin config warnings flag unset, within 30 days, past and too far.
3. The operator docs say how and when to renew it.
4. The Return button shows only to the open loan's holder.
5. Both gates exit 0; the K99 cold read passes, or the close is honestly held.