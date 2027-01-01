---
id: k99-cold-start-prompt
title: "K99 — cold-start prompt for the IMPROVE-SOCIETY round-7 cold read"
tier: archive
kind: plan
status: done
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society-k.md
  - docs/archive/lanes/improve-society/k04-cold-start-prompt.md
  - docs/archive/lanes/improve-society/improve-society-handoff-notes.md
updated: 2027-01-01
---

> **Abstract:** the cold-start prompt for the IMPROVE-SOCIETY round-7 (K)
> cold read — unit K99 only: walk the round's claims on a running instance,
> judge them honestly, append the verdict to the handoff note, and hold the
> close if anything fails. Every K unit has landed: K01 `173e051a`, K02
> `984fb585`, K03 `8137064d`, K04 `36825120`. K99 is the last unit of the
> round.
> **Who is it for:** the last clean-slate agent of round 7.

# K99 — the cold-start prompt

Give this to the last clean-slate, fresh-context agent of round 7. The
round's contract is
[`plan-improve-society-k.md`](plan-improve-society-k.md) — read it before
touching anything. All four units have landed on `development` (K01
`173e051a`, K02 `984fb585`, K03 `8137064d`, K04 `36825120`); your
baseline is whatever `development` is at the time you start — say so in
the commit body. **This is a cold read, not a build:** fresh eyes on a
running instance, the journeys as written. Do not fix failures in place —
a failure holds the close, it does not get patched quietly; that is a new
unit and a Per question.

**Read first, in this order, before touching anything:**

1. `AGENTS.md` (repo root) — commands, conventions, doc-sync rules.
2. `docs/archive/lanes/improve-society/plan-improve-society-k.md` — the round's
   contract: the Decisions table (KD1–KD3), the Rules for every K unit,
   the units table, and the Definition of Done. K99's row is your mission;
   the round's Definition of Done is your acceptance list.
3. The four landed commits — `git show 173e051a`, `984fb585`, `8137064d`,
   `36825120` (stat + message): what each unit actually changed.
4. `docs/dev/live-server-debugging.md` — the live-server doctrine. The
   boot recipe that works here (no docker app build): build
   (`dotnet build Kumunita.slnx -c Debug`), then from `src/Kumunita.Web`
   run the **built DLL directly** (NOT `dotnet run` — launchSettings
   overrides `ASPNETCORE_URLS` and binds 5123):
   `ASPNETCORE_URLS=http://127.0.0.1:3871 dotnet bin/Debug/net10.0/Kumunita.Web.dll`
   with **both** connection strings set
   (`ConnectionStrings__Kumunita` + `ConnectionStrings__KumunitaMigrate`,
   dev creds per `dev-db-init/01-app-role.sql` — with only the first, the
   app boots then crashes exit 134 on the EF migrations), plus
   `SMTP__Host=127.0.0.1 SMTP__Port=1025 SMTP__Secure=None SMTP__From=kumunita@localhost`,
   `SampleData__Enabled=false`, `ASPNETCORE_ENVIRONMENT=Development`.
   The docker Postgres (127.0.0.1:5433) + Mailpit (1025) must be up.
5. The sign-in idiom — route `/account/login`, fields `Email`/`Password`
   (NO `Input.` prefix), take the **LAST** `__RequestVerificationToken`
   on the page (the first four are `/language` forms — a first-match grab
   400s). Residents `Resident123!`, admin `Admin123!`.
6. The handoff's H99 entry (the tail of
   `docs/archive/lanes/improve-society/improve-society-handoff-notes.md`)
   — the shape of the previous round's cold read; your K99 entry appends
   after it in the same voice.

## The journeys (the plan's K99 row)

Each leg passes only if what you actually saw holds on the running
instance — not just in a test. Record pass/fail with the evidence (ids,
counts, the rendered value) for each:

1. **security.txt, configured — PASS/FAIL.** Set
   `Community__SecurityTxtExpires` to an RFC 3339 UTC value **10 months
   out** (e.g. `2027-11-01T00:00:00Z`), restart, `curl
   http://127.0.0.1:3871/.well-known/security.txt`. Passes when: the
   `Expires` line is present, serves **exactly** the configured value as
   RFC 3339 UTC (`yyyy-MM-ddTHH:mm:ssZ` — not a bare date), and the value
   is in the future and ≤ 1 year away.
2. **security.txt, -soon — PASS/FAIL.** Set the value **20 days out**,
   restart. Passes when: the admin config warnings show the
   `securitytxt-expires-soon` key (the ≤ 30-day branch, inclusive).
3. **security.txt, past — PASS/FAIL.** Set the value **past**, restart.
   Passes when: the warnings show `securitytxt-expires-past` **and the
   file still serves the configured value** (the advisory-field posture —
   RFC 9116 §2.5.5: the operator's stale file is the honest signal, the
   warning is the compensating control; the app does not silently rewrite
   it).
4. **security.txt, unset — PASS/FAIL.** Remove the env value, restart.
   Passes when: the served file carries **no** `Expires` line at all (KD2,
   Per 2027-01-01: omitted entirely — the honest signal) and the warnings
   show `securitytxt-expires-unset`.
5. **inventory Return, closed loan — PASS/FAIL.** The K04 leg: as a
   resident who has a **closed** (returned) loan on an item, while someone
   else holds the item, `GET /inventory/{id}` shows **no** check-in (Return)
   form; the **current holder** (or a helper acting as them, with the live
   `inventory.checkout` grant) **does** see it, and the check-in POST
   succeeds for the holder. The H01b pair holds on the live instance: a
   helper acting as the managed person sees Return on the managed person's
   open loan; not acting, the helper does not.
6. **Gates — PASS/FAIL.** `python3 tools/society/society-measure.py
   --check` and `python3 tools/ux/ux-measure.py --check` both exit 0 at
   your commit; `pwsh tools/check.ps1`'s red set matches the known-reds
   ledger (web 2 `SecGate`, core 7 localization/parity, docs/code shape
   reds) — stash and re-run if anything looks new; compare violation SETS,
   not exit codes.

**Stop the server when done** (`kill` the PID; confirm the port is free —
a stale server on 3871 is a known quirk).

## Rules that bind K99

- **One commit** — the handoff append. If a leg fails, do NOT fix it in
  place: record it honestly, hold the close (the round's close is then
  *held*, like G99/F99 before it), and the fix is a new unit needing Per.
- A `// TODO ❓` is asked, not decided. If an open decision appears during
  the read, stop and ask Per.
- "pre-existing" proved against `tools/known-reds.json`, never assumed.
- Cite ADR numbers in prose, not raw unit codes (the lane-codes ratchet —
  `pwsh tools/devx/devx-check.ps1` stays green; K04 measured 12220 against
  the 12222 limit, do not grow it).
- **Commit style:** conventional commits, em dash between feature and
  detail. Use `git commit -F <file>` for the multi-line body, not inline
  `-m`. Suggested subject:
  `docs(handoff): K99 — the round-7 cold read: security.txt expiry legs + the open-loan Return leg on a running instance`.
  In the body: the commit you started from, the per-leg verdicts with the
  evidence, and both gates' exit codes.
- After the handoff append, update the register
  (`docs/plans-milestones/README.md`): the K-round paragraph moves to the
  shipped-and-closed shape (the J99 precedent), and the round's plan +
  cold-start prompts move to `docs/archive/lanes/improve-society/` via
  `git mv` with `tier: archive` / `status: done` front matter and every
  cross-reference repointed — but **only if the close passes**; a held
  close leaves the register saying so (the G99/F99 precedent).

## Definition of Done (the round's, from the plan)

All six legs above attempted on a running instance, each recorded pass/fail
with what you actually saw; the handoff note
(`docs/archive/lanes/improve-society/improve-society-handoff-notes.md`)
carries the K99 verdict; the close is claimed only if every leg passes,
honestly held otherwise. Both gates exit 0 at the commit.

Don't pause mid-unit to check in; stop only on a real blocker (an error, a
missing file, an open decision that needs Per, or anything destructive).
When the unit is done — close claimed or held — say so plainly and hand
back. This is the last unit of round 7; nothing follows it.