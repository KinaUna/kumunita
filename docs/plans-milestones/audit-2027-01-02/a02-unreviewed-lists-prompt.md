---
id: a02-unreviewed-lists-prompt
title: "A02 — regenerate _unreviewed.json lists and close the translation-parity reds"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md
  - docs/adr/0005-multilingual-support.md
  - docs/dev/testing-and-ci.md
lane: audit-2027-01-02
updated: 2027-01-02
---

> **Abstract:** cold-start prompt for unit A02 — regenerate the three
> `_unreviewed.json` lists with the repo's own generator so all remaining
> translation-parity tests go green. **Who is it for:** a clean-slate
> agent with a ~50K-token window. **When to read the rest:** you are
> dispatched A02 only, after A01 has landed.

# A02 — regenerate the unreviewed lists

You are picking up unit **A02** of the audit-remediation lane in
`/home/agent/projects/kumunita`, on branch `development`. This unit runs
**after A01** (`validation.community_not_enabled` translated into `fr`).
Do not touch any file outside the three `_unreviewed.json` lists.
The contract is [`plan-audit-remediation.md`](plan-audit-remediation.md)
— read its §Rules first.

**Read first, in order:**

1. `AGENTS.md` (repo root).
2. `docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md` (§Rules).
3. `tools/society/unreviewed-keys.py` — the whole file; it is short.
4. `tests/Kumunita.Core.Tests/Localization/UnreviewedKeysLoaderTests.cs`
   and `tests/Kumunita.Core.Tests/KnownTranslationKeys_ParityTests.cs`
   (`FrValues_Keys_Match_AllKeys_Exactly_NoEmptyValues`, ~line 158).
5. `tests/Kumunita.Core.Tests/Pages/LS_U04_SeederTests.cs`
   (`U04_Completeness_100Percent_ForDeFrDa`, ~line 106).

## Ground truth (verified 2027-01-02 at `eb1d8b1e`)

- `tools/society/unreviewed-keys.py` writes each language's
  `_unreviewed.json` as the **entire `en` universe, sorted ordinally**,
  never by hand. `--check` pins that every `en` key is either in the
  language's surface files or accounted for by the bookkeeping.
- Each list currently holds **2 950** entries; the `en` universe is
  **2 959**. The 9 missing keys are the same in all three languages:
  the four `admin.status.warning.securitytxt_expires_*` keys (K02),
  `languages.reviewed`, and four others — all added since the lists were
  last generated. The generator, not a manual edit, closes the gap.
- The `FrValues` red has the same single root cause as A01's fr gap:
  once `validation.community_not_enabled` exists in `fr` (A01), the
  `FrValues` keys match `AllKeys` exactly. If A01 has not landed, stop
  and report — do not do A01's work.
- `U04_Completeness_100Percent_ForDeFrDa` seeds the `en` floor plus the
  de/fr/da baselines and asserts 100% present. It goes green when the
  `fr` gap is filled (A01) and the universe is stable; no test change is
  needed or allowed here.

## What to do

1. Run `python3 tools/society/unreviewed-keys.py` (no arguments — the
   generator rewrites all three lists from the current `en` universe).
2. Run `python3 tools/society/unreviewed-keys.py --check`; it must exit 0.
3. Confirm `git diff --stat` touches **only**
   `src/Kumunita.Core/Localization/Keys/{de,fr,da}/_unreviewed.json`
   and that each diff is additions only (9 added lines each, sorted).

## Exit gate (run exactly this, in order)

```bash
python3 tools/society/unreviewed-keys.py --check
dotnet build Kumunita.slnx -c Debug
dotnet exec tests/Kumunita.Core.Tests/bin/Debug/net10.0/Kumunita.Core.Tests.dll \
  --filter "FullyQualifiedName~UnreviewedKeysLoaderTests|FullyQualifiedName~KnownTranslationKeys_ParityTests|FullyQualifiedName~LS_U04_SeederTests"
```

If the runner rejects `--filter`, run the full `Kumunita.Core.Tests.dll`
and confirm green: `Generated_Lists_Cover_The_En_Universe`,
`FrValues_Keys_Match_AllKeys_Exactly_NoEmptyValues`,
`U04_Completeness_100Percent_ForDeFrDa` (plus everything else except the
reds owned by A01 if it has not landed). Also run
`python3 tools/ux/ux-measure.py --check`; record both gate exit codes in
the commit message.

## Commit

One commit, only the three `_unreviewed.json` files:

```
fix(core): regenerate the de/fr/da _unreviewed.json lists from the current en universe — …
```

When done, hand back. After A01 + A02, all 7 known core test reds should
be gone; A16 (ledger prune) verifies that claim.
