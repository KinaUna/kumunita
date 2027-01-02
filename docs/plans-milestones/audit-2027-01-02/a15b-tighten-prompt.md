---
id: a15b-tighten-prompt
title: "A15b — the single --tighten, the ModerationController allowlist, and the CS8600 fix"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md
  - docs/philosophy/in-code.md
lane: audit-2027-01-02
updated: 2027-01-02
---

> **Abstract:** cold-start prompt for unit A15b — the lane's **only**
> `code-baseline.json` re-baseline: add the `ModerationController`
> Marten allowlist entry with a real reason, fix the one `CS8600` in
> `CodeMetrics`, then run `--tighten` exactly once. **Who is it for:**
> a clean-slate agent with a ~50K-token window. **When to read the
> rest:** you are dispatched A15b only, after A14a/A14b/A15a have landed.

# A15b — tighten, once

You are picking up unit **A15b** of the audit-remediation lane in
`/home/agent/projects/kumunita`, on branch `development`, measured from
`eb1d8b1e`. This unit runs **after A14a, A14b, and A15a**. The contract
is [`plan-audit-remediation.md`](plan-audit-remediation.md) — read its
§Rules and **Decision R2** first.

**Read first, in order:**

1. `AGENTS.md` (repo root).
2. `docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md` (§Rules, R2).
3. `docs/philosophy/in-code.md` — §the ratchet (raising needs an
   `adr:` reason; the baseline only goes down).
4. `tools/code/CodeMetrics/Program.cs` — `TightenBaseline` (~line 808)
   and the allowlist check (~line 618). Understand before running it:
   `--tighten` rewrites the baseline **to current measured values** —
   it preserves existing `adr` reasons, drops stale entries, and adds
   new entries (with `adr: null`) for anything still over a ceiling.
   It is a snapshot, not a fix.
5. `tools/code/CodeMetrics/Program.cs:680` — the `CS8600`.
6. Two existing allowlist entries for the reason style, e.g.
   `AdminAnalyticsController` and `AdminController` in
   `tools/code/code-baseline.json` (`controllers_marten_allowlist`).

## Ground truth (verified 2027-01-02)

- `code-check` reports 91 violations at `eb1d8b1e`. After A14a/A14b/A15a
  only (a) residual size/boundary items you could not fix without a
  design decision, and (b) the `ModerationController` allowlist item
  should remain. Verify with a fresh `code-check` run before starting.
- `ModerationController.cs` touches Marten directly but has no
  allowlist entry. Read the controller: if it does reads the store
  owns (the `AdminController` precedent — "RE reads, not writes"),
  the allowlist entry is honest; if it does writes, prefer routing
  through the `ModerationService` seam first (stop and report if you
  cannot).
- `tools/code/CodeMetrics/Program.cs:680` — `warning CS8600: Converting
  null literal or possible null value to non-nullable type`. The only
  warning in the tool itself.

## What to do

1. Fix the `CS8600` at `Program.cs:680` properly (null check or
   `??`/`?.`, per the surrounding code — no suppression).
2. Add the `ModerationController` allowlist entry by hand-editing
   `tools/code/code-baseline.json`'s `controllers_marten_allowlist`,
   with a reason in the existing style (what store op, why no service
   seam owns it, cite the ADR/lane).
3. Run the tighten **exactly once**:
   ```bash
   dotnet run --project tools/code/CodeMetrics -- --tighten tools/code/code-baseline.json .
   ```
4. Inspect `git diff tools/code/code-baseline.json` entry by entry:
   - every entry that **kept or gained** a max above its previous
     value (a raise) must get an `adr:` reason — add one, citing the
     ADR or this lane's decision. A raise with no `adr:` is a defect.
   - every **dropped** entry (stale, e.g. `GuardianController.Detail`)
     is expected and needs no reason.
   - boundary edges that survive must carry an `adr:` reason too
     (name the ADR 0006 exception decision, or record this lane as the
     accepted debt — see Decision R2).
5. If the diff contains a raise you cannot justify, revert the tighten
   (`git checkout -- tools/code/code-baseline.json`), fix the code
   instead, and re-run. Do not commit an unjustified raise.

## Exit gate (run exactly this, in order)

```bash
pwsh -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tools/code/code-check.ps1
dotnet build tools/code/CodeMetrics/CodeMetrics.csproj -c Debug --no-incremental 2>&1 | grep -E 'warning|error' || echo "CodeMetrics clean"
dotnet build Kumunita.slnx -c Debug
```

`code-check` must exit 0 (`code-check: OK (0 violations)`), the tool
build must be warning-free, and the solution build must succeed. Also
run `python3 tools/society/society-measure.py --check` and
`python3 tools/ux/ux-measure.py --check`; record both exit codes in the
commit message.

## Commit

One commit, only `tools/code/code-baseline.json` and
`tools/code/CodeMetrics/Program.cs`:

```
chore(code): re-tighten the code baseline once after the A14/A15 size and boundary fixes — …
```

When done, hand back. (A16 then prunes the known-reds ledger.)
