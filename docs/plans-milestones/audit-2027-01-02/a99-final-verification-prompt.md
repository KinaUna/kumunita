---
id: a99-final-verification-prompt
title: "A99 — final verification of the audit-remediation lane (read-only)"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md
  - docs/dev/testing-and-ci.md
  - docs/dev/live-server-debugging.md
lane: audit-2027-01-02
updated: 2027-01-02
---

> **Abstract:** cold-start prompt for unit A99 — the read-only final
> verification of the audit-remediation lane: full loop, zero-warning
> build, live compose stack, and E2E. No code is written. **Who is it
> for:** a clean-slate agent with a ~50K-token window. **When to read
> the rest:** you are dispatched A99 only, after A16 has landed.

# A99 — final verification

You are picking up unit **A99** of the audit-remediation lane in
`/home/agent/projects/kumunita`, on branch `development`, measured from
`eb1d8b1e`. This unit runs **after A16**. The contract is
[`plan-audit-remediation.md`](plan-audit-remediation.md) — read its
§Definition of Done. **You write no code.** If anything fails, you
report it with evidence and stop; the lane is not closed.

**Read first, in order:**

1. `AGENTS.md` (repo root).
2. `docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md` (§Definition of Done).
3. `docs/dev/testing-and-ci.md` (§Running the tests, §The live gates).
4. `docs/dev/live-server-debugging.md` — only if the compose stack
   misbehaves.

## The verification (run in order, record every result)

1. **Clean tree + full loop:**
   ```bash
   git status --short          # must be empty
   pwsh tools/check.ps1        # must exit 0; all nine steps PASS; no [new], no [known]
   ```
   If any step fails, capture its full output section and report the
   failing gate/test by name — do not retry with `-Fast` to dodge it.
2. **Zero-warning build:**
   ```bash
   dotnet build Kumunita.slnx -c Debug --no-incremental 2>&1 | grep -E 'warning|error|Warning\(s\)|Error\(s\)'
   ```
   Must show `0 Warning(s)` and `0 Error(s)`.
3. **tsc:** `npm --prefix src/Kumunita.Web run build` exits 0.
4. **Live stack** (the audit's runtime check, repeated):
   ```bash
   docker compose build app && docker compose up -d
   # wait for /health, then:
   curl -sS http://localhost:5080/health
   curl -sS http://localhost:5080/.well-known/security.txt | grep -c '^Expires:'
   docker compose logs app --since 2m | grep -iE 'warn|error|fail|exception' || echo "logs clean"
   ```
   Expect: health `200 {"status":"ok",…}`, exactly **one** `Expires:`
   line (the KD2 rule), and no error/fail lines (the single benign
   `Hosting.Diagnostics[15]` port-override warning is acceptable —
   report it if present).
5. **E2E:**
   ```bash
   KUMUNITA_APP_URL=http://localhost:5080 KUMUNITA_MAILPIT_URL=http://localhost:8025 \
     npm --prefix e2e run test
   ```
   Expect `post_write` passing and `signup_verify_login` skipping only
   on the closed ADR 0050 gate. Any other result is a failure.

## Handoff

Write a handoff report to
`docs/plans-milestones/audit-2027-01-02/a99-verification-report.md`
(front-matter: `id: a99-verification-report`, `tier: living`,
`kind: handoff`, `status: current`, `audiences: [developer, agent]`,
`related:` the plan, `lane: audit-2027-01-02`, `updated: 2027-01-02`),
with an Abstract, the five checks and their actual outputs, and a
pass/fail verdict per check. This is the **only** file A99 may write.

## Commit

One commit, only the report:

```
docs(handoff): A99 final verification report for the audit-remediation lane — …
```

If any check fails, commit the report with the failures recorded
honestly and stop — the lane close (archive move, register update)
only happens after a green A99, by Per.
