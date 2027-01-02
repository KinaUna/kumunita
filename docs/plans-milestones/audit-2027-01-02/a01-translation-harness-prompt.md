---
id: a01-translation-harness-prompt
title: "A01 — translation harness fix + the fr gap"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md
  - docs/adr/0289-data-as-embedded-resources.md
  - docs/dev/testing-and-ci.md
lane: audit-2027-01-02
updated: 2027-01-02
---

> **Abstract:** cold-start prompt for unit A01 — fix the
> `NoKeyIsDefinedInMoreThanOneSurfaceFile` test harness (it deserializes the
> `_unreviewed.json` array as a surface object) and add the one genuinely
> missing `fr` translation. **Who is it for:** a clean-slate agent with a
> ~50K-token window. **When to read the rest:** you are dispatched A01 only.

# A01 — translation harness + the fr gap

You are picking up unit **A01** of the audit-remediation lane in
`/home/agent/projects/kumunita`, on branch `development`, measured from
`eb1d8b1e` (2027-01-02). Do **not** touch A02's files (the `_unreviewed.json`
lists) or any other unit's write list. The contract is
[`plan-audit-remediation.md`](plan-audit-remediation.md) — read its §Rules
first; this prompt is the whole job.

**Read first, in order:**

1. `AGENTS.md` (repo root).
2. `docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md` (§Rules).
3. `tests/Kumunita.Core.Tests/EmbeddedResourceParityTests.cs` — especially
   `NoKeyIsDefinedInMoreThanOneSurfaceFile` (lines ~87–118) and the
   `IntentionallyMissingIn*` lists at the top.
4. `src/Kumunita.Core/Localization/Keys/en/validation.json` and
   `src/Kumunita.Core/Localization/Keys/fr/validation.json` (the `fr` file
   may not exist yet — check).
5. `docs/dev/testing-and-ci.md` (§Running the tests — use the `dotnet exec`
   in-process form; `dotnet test` discovery is broken).

## Ground truth (verified 2027-01-02 at `eb1d8b1e`)

- `NoKeyIsDefinedInMoreThanOneSurfaceFile` fails for `de`/`fr`/`da` with
  `JsonException: The JSON value could not be converted to Dictionary<string,string>`.
  Cause: the test enumerates **every** manifest resource under
  `Kumunita.Core.Localization.Keys.<lang>.`, including `_unreviewed.json`,
  which is a **JSON array of key strings**, not a flat object. The loader
  (`KnownTranslationKeys.Load`) already skips `_`-prefixed files — the test
  forgot to. This is a test bug, not a data bug.
- `EveryEnKeyExistsInLanguage_OrIsListedIntentionallyMissing(lang: "fr")`
  fails for exactly one key: `validation.community_not_enabled`. The `en`
  universe has 2 959 keys; `fr` has 2 958; `de`/`da` are complete. No
  duplicate keys exist in any language; no orphan keys.
- `IntentionallyMissingInFr` is empty and must stay empty (decision R3:
  fix the data, don't list it).

## What to do

1. **Harness fix:** in `NoKeyIsDefinedInMoreThanOneSurfaceFile`, skip
   resource names whose file name starts with `_` (the same rule the loader
   uses), with a comment naming the rule. Keep the rest of the test
   unchanged — including the loader-count assertion.
2. **fr gap:** add `validation.community_not_enabled` to the `fr`
   validation surface file, in the same position/style as the `en` file,
   with a genuine French translation (not the English string copied).
   Check first whether a `fr/validation.json` exists; if not, create it
   with just this key.
3. Do **not** regenerate `_unreviewed.json` (that is A02) and do **not**
   touch `de`/`da` JSON.

## Exit gate (run exactly this, in order)

```bash
dotnet build Kumunita.slnx -c Debug
dotnet exec tests/Kumunita.Core.Tests/bin/Debug/net10.0/Kumunita.Core.Tests.dll \
  --filter "FullyQualifiedName~EmbeddedResourceParityTests"
```

If the runner rejects `--filter`, run the full `Kumunita.Core.Tests.dll`
(~3.5 min, Testcontainers Postgres) and confirm these are green:
`NoKeyIsDefinedInMoreThanOneSurfaceFile` (all 4 parameterizations),
`EveryEnKeyExistsInLanguage_OrIsListedIntentionallyMissing` (all 3),
`NonEnLanguagesHaveNoOrphanKeys` (all 3). The other 5 known core reds
(A02's scope) may still fail — that is expected; report them, do not fix
them. Also run
`python3 tools/society/society-measure.py --check` and
`python3 tools/ux/ux-measure.py --check`; record both exit codes in the
commit message.

## Commit

One commit, only the two write-list files:

```
fix(core): skip _-prefixed bookkeeping files in the duplicate-surface parity test and translate validation.community_not_enabled into French — …
```

`git status --short` before committing must show exactly:
`tests/Kumunita.Core.Tests/EmbeddedResourceParityTests.cs` and the `fr`
validation JSON. When done, hand back — A02 depends on A01.
