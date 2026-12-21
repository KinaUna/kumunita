---
id: governance-managed-accounts
title: "Managed-account governance — helping a neighbor"
tier: living
kind: guide
status: current
audiences: [resident, community-admin]
related:
  - docs/adr/0308-managed-accounts-and-helpers.md
  - docs/guides/CONVENTIONS.md
lane: improve-society
updated: 2026-12-21
---

> **Abstract:** the managed-account governance guidance for the neighborhood —
> the "helping a neighbor" shape (what a managed account is, who may be one,
> what a helper may and may not do), the paper consent template, the helper
> responsibilities, and the 12-month review. It is the resident-facing summary
> of ADR 0308 D1–D4 / D8 / D9; the ADR remains the decision record, this doc
> is the guidance that ships with it. **Who is it for:** the resident who
> requests a managed account, the named helper, the community admin who
> reviews. **When to read the rest:** before requesting or acting as a managed
> account, and at each 12-month review.

# Managed-account governance — helping a neighbor

A **managed account** is an account with no email and no own sign-in, acted
for by a named **helper**. It exists so a resident without an email address —
or for whom an address would misrepresent them — can still take part: post,
reply, RSVP, message, borrow, with everything they do carrying both identities
("Ingrid Hansen · via Per").

This doc is the resident-facing guidance for the managed-account cluster. The
decision record is [ADR 0308](../adr/0308-managed-accounts-and-helpers.md);
this page is the *how* that accompanies it — the paper consent template, the
helper responsibilities, and the 12-month review.

## What a managed account is

- An Identity user with **no password** — it cannot sign in, never mails, and
  is never mailed. Its presence is `Profile.IsManaged`; every other surface
  treats it as a first-class author.
- It is **not a role**, not a flag on a normal account, and not a second
  identity model. Its audience choices are absolute — a managed account is an
  **author**, and the helper's standing never overrides them.

## Who may request one

- An **adult** resident may request a managed account for another adult via
  the request form ("Request a managed account"). A community admin reviews
  every request; the requester attests consent before submitting.
- For a **child**, the guardian lane applies unchanged (ADR 0028 / 0038) —
  no approval, no managed account: the guardian is the helper.

## The paper consent template

Before submitting a request, the resident requester and the managed person sign
this consent. It is the paper form of the in-product attestation on the request
form — one sheet per person, kept with the community's governance papers. The
template is intentionally short: the platform's own invariants (no password,
never mailed, the fixed helper scope, the 12-month renewal) are not negotiable
by the parties.

```text
Consent — managed account for community participation

I, ____________________________ (the managed person), confirm that:

1. I take part in this community through a managed account, with no email
   address and no own sign-in, acted for by a named helper.
2. I name ____________________________ as my helper, and I understand the
   helper acts as me: everything the helper does on my behalf is displayed
   as "my name · via the helper" to the rest of the community.
3. I understand the helper's scope is fixed: read, RSVP, post, reply,
   comment, react, message, inventory check-out. The helper cannot manage
   the account, change its standing, export or delete its data, or vote.
   The scope can be narrowed (never widened) by a community admin.
4. I understand the helper's standing lasts 12 months and is renewed only
   when the renewal is deliberately agreed; it is revoked automatically if
   I later attach my own email and verify it.
5. My audience choices are absolute: nothing I post is visible to anyone I
   have not chosen to share it with, and the helper's standing never
   overrides them.

Managed person: ____________________   Date: ____________
Helper: ____________________________   Date: ____________
Reviewed by (community admin): ________   Date: ____________
```

## Helper responsibilities

A helper acts **as** the managed person, through an explicit "Acting as"
switch — never silently, and never without the person's knowledge:
Switching on is required: with the switch off, the helper is themself and
holds no delegated standing. Each action is checked against the live grant
at the moment of writing; an action outside the scope is refused and the
refusal is audited.

- **Both identities always visible.** Every post, reply, RSVP, message, and
  check-out the helper makes on the person's behalf carries "· via {helper}".
  Do not post as the person outside the switch.
- **The scope is the preset, narrowable only.** The helper may read, RSVP,
  post, reply, comment, react, message, and check out inventory — nothing
  else. Account management, grant changes, export, delete, and voting are
  never in the preset. A helper may *request* a managed person's data export
  or deletion in the app; only a GlobalAdmin carries it out, with an audit
  row per step.
- **The standing is time-boxed.** The grant runs 12 months. Renewal is a
  deliberate act (a notification opens the window 30 days before expiry), not
  a silent extension.
- **The person's content stays theirs.** The helper never reads the managed
  person's audience-restricted content the person has not shared with them.
- **Upgrade is the person's.** If the person later gets their own email and
  verifies it, the account becomes standard with the same id and history, and
  every grant owned by it is revoked. Past "· via" labels stay — they are
  history, not a defect.

## The 12-month review

Once a year — and at every renewal — the helper and the managed person review
together:

1. **Is the arrangement still what the person wants?** The person may ask for
   the scope to be narrowed, for the helper to change, or for the account to
   be upgraded to their own sign-in at any time.
2. **Is the helper still the right person?** The arrangement serves the
   managed person, not the helper.
3. **Renew, narrow, or end.** The renewal is a deliberate decision on both
   sides; the community admin can narrow the scope or revoke the grant at the
   person's word.

Out of scope here: the child-account guardian lane (ADR 0028 / 0038 — a
different shape, no approval, no time-box), the moderator and admin lanes
(governed by their own ADRs), and any change to the platform's own invariants
(no password, never mailed, the preset scope) — those are recorded in
[ADR 0308](../adr/0308-managed-accounts-and-helpers.md).
