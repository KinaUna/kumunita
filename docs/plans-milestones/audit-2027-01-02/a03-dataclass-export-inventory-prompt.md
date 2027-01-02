---
id: a03-dataclass-export-inventory-prompt
title: "A03 — register the three missing resident-export types in UserScopeInventory"
tier: living
kind: plan
status: current
audiences: [developer, agent]
related:
  - docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md
  - docs/adr/0298-data-classes-in-code.md
  - docs/SECURITY.md
lane: audit-2027-01-02
updated: 2027-01-02
---

> **Abstract:** cold-start prompt for unit A03 — add the three
> `ExportScope.Resident` `[DataClass]` types missing from the resident
> export inventory so the SecGate coverage test goes green.
> **Who is it for:** a clean-slate agent with a ~50K-token window.
> **When to read the rest:** you are dispatched A03 only.

# A03 — DataClass export inventory

You are picking up unit **A03** of the audit-remediation lane in
`/home/agent/projects/kumunita`, on branch `development`, measured from
`eb1d8b1e`. The contract is
[`plan-audit-remediation.md`](plan-audit-remediation.md) — read its
§Rules first.

**Read first, in order:**

1. `AGENTS.md` (repo root).
2. `docs/plans-milestones/audit-2027-01-02/plan-audit-remediation.md` (§Rules).
3. `tests/Kumunita.Web.Tests/SecGate/DataClassCoverageTests.cs` —
   `EveryResidentExportType_IsInUserScopeInventory` (~line 119).
4. `src/Kumunita.Core/Portability/UserScopeInventory.cs` — the whole
   file (165 lines); note how an `Entries` row and an `Excluded` row are
   shaped, and the doc comment claiming "35 doc families".
5. The three missing types' `[DataClass]` attributes:
   `src/Kumunita.Core/Announcements/Announcement.cs:41`,
   `src/Kumunita.Core/Announcements/AnnouncementTranslation.cs:52`,
   `src/Kumunita.Core/Tags/TagTranslation.cs:26`.
6. `docs/SECURITY.md` (§privacy-first) — only if a row's scope is unclear.

## Ground truth (verified 2027-01-02 at `eb1d8b1e`)

- The test scans every type carrying `[DataClass]` with
  `ExportScope.Resident` and requires each to be a key in
  `UserScopeInventory.Entries`. Exactly three are missing:
  `Kumunita.Core.Announcements.Announcement`,
  `Kumunita.Core.Announcements.AnnouncementTranslation`,
  `Kumunita.Core.Tags.TagTranslation`. All three are
  `PrivateContent, Erasure.Delete, ExportScope.Resident`.
- Their siblings (`AnnouncementComment`, `Tag`) **are** already in
  `Entries` — copy the sibling rows' shape exactly (field names, reason
  wording style, ordering convention). Do not invent a new shape.
- This is a **spec registration**, not a behaviour change: the types are
  already resident-scoped in the code; the inventory is the closed list
  the export surface reads.

## What to do

1. Add one `Entries` row per missing type, mirroring the closest sibling
   row (e.g. `AnnouncementComment` for the two announcement types).
2. Update any count claim in the file's doc comment ("35 doc families")
   if the count is now wrong — verify by counting, do not guess.
3. Do **not** touch the eraser files (A04), the `[DataClass]` attributes,
   or `tests/` — the test must pass unmodified.

## Exit gate (run exactly this, in order)

```bash
dotnet build Kumunita.slnx -c Debug
dotnet exec tests/Kumunita.Web.Tests/bin/Debug/net10.0/Kumunita.Web.Tests.dll \
  --filter "FullyQualifiedName~DataClassCoverageTests.EveryResidentExportType_IsInUserScopeInventory"
```

If the runner rejects `--filter`, run the full `Kumunita.Web.Tests.dll`
(~25 s) and confirm `EveryResidentExportType_IsInUserScopeInventory`
passes (the eraser test may still fail — that is A04's scope). Also run
`python3 tools/society/society-measure.py --check` and
`python3 tools/ux/ux-measure.py --check`; record both exit codes in the
commit message.

## Commit

One commit, only `src/Kumunita.Core/Portability/UserScopeInventory.cs`:

```
fix(core): register Announcement, AnnouncementTranslation and TagTranslation in the resident export inventory — …
```

When done, hand back.
