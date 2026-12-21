---
id: guide-translator-appointment
title: "Appointing a translator"
tier: living
kind: guide
status: current
audiences: [platform-maintainer, developer, agent]
related:
  - docs/adr/0005-multilingual-support.md
  - docs/adr/0021-translator-role-delegated-translation-editing.md
updated: 2026-12-21
---

> **Abstract:** the admin note for machine-translated languages — grant
> the Translator standing, point the community at the "Needs review"
> filter, and read the reviewed percentage.
> **Who is it for:** a GlobalAdmin or operator of an instance.
> **When to read the rest:** when a language ships machine-translated
> and the community asks how to take it over.

# Appointing a translator

A language can ship machine-translated: the UI strings are on screen
but no human has checked them. The way a community takes ownership is
a **Translator** — grant the standing (Roles → Translator, ADR 0021),
then send them to the resident-facing guide, `translator.md` ("Your
language was machine-translated"), which explains the review loop.

The review loop is the **Needs review** filter on
`/admin/languages/{code}/translations`: it lists only keys on the
language's unreviewed list whose stored text still matches the bundled
baseline. Editing a key (a community override) drops it from the list
and counts it reviewed. `/admin/languages` shows the reviewed
percentage per language. The unreviewed lists themselves are
regenerated with `python3 tools/society/unreviewed-keys.py` whenever
the `en` universe grows; `--check` pins the bookkeeping.
