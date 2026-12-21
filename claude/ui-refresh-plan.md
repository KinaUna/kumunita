---
id: ui-refresh-plan
title: "Plan: UI refresh"
tier: living
kind: plan
status: proposed
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society.md
  - docs/plans-milestones/plan-improve-society-fix.md
lane: ui-refresh
updated: 2026-12-21
---

> **Abstract:** the UI-refresh plan — visual polish, contrast, phone
> widths, and the CSS direction sweep that IMPROVE-SOCIETY handed off
> (the `<html dir>` plumbing landed there; the stylesheet conversion is
> a visual-refresh job, not a plumbing one).
> **Who is it for:** whoever picks up the UI-refresh lane.
> **When to read the rest:** when starting the logical-properties sweep.

# Plan: UI refresh

## Hand-off from IMPROVE-SOCIETY

### Convert the 52 physical direction properties in `site.css` to logical ones

`src/Kumunita.Web/wwwroot/css/site.css` carries **52 physical**
direction properties (`margin-left` / `margin-right`,
`padding-left` / `padding-right`, `border-left` / `border-right`,
`text-align: left|right`, `left` / `right`, `float: left|right`)
against 10 logical ones (`margin-inline-*`, `padding-inline-*`,
`border-inline-*`, `inset-inline-*`, `text-align: start|end`,
`float: inline-*`). The `dir` plumbing is in place — `TextDirection`
(ADR 0005) and the `<html lang>` / `<html dir>` wiring — so an
right-to-left language renders with `dir="rtl"`, but the physical
properties keep the layout mirrored in the wrong places.

The sweep, in one pass over `site.css`:

1. Rewrite each of the 52 physical properties to its logical
   counterpart (`margin-inline-start` / `margin-inline-end`,
   `padding-inline-*`, `border-inline-*`, `inset-inline-*`,
   `text-align: start|end`, `float: inline-start|inline-end`).
2. Keep the 10 existing logical properties as they are.
3. Verify visually in an `rtl` language (e.g. `ar`) and an `ltr`
   language — the layout should flip correctly, not just not-break.

When the sweep lands, remove the `languages.rtl_warning` banner on
`/admin/languages` (the "layout is partly right-to-left until …"
warning) and its four key entries — the warning exists only because
the sweep has not landed yet.
