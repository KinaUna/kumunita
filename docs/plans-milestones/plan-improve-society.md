---
id: plan-improve-society
title: "Plan: IMPROVE-SOCIETY — integrative beyond one user"
tier: living
kind: plan
status: proposed
audiences: [developer, agent, community-admin]
related:
  - docs/philosophy/the-platform-as-integrator.md
  - docs/philosophy/the-human-system.md
  - docs/philosophy/domains-of-integration.md
  - docs/philosophy/anti-patterns.md
  - docs/archive/lanes/improve-ux/plan-improve-ux.md
  - docs/adr/0001-core-stack-and-identity-model.md
  - docs/adr/0028-guardian-controls-account-scope-supervision.md
  - docs/adr/0302-shared-kiosk-link.md
lane: improve-society
updated: 2026-11-22
---

> **Abstract:** the SOCIETY lane of the IMPROVE round. It asks whether the
> platform is integrative beyond a single user — for the whole community and
> for society — at four scales: **A** inclusion (the whole community),
> **B** governance (the community deciding), **C** between communities,
> **D** the platform in society. *Energizing* (does it give time and
> attention back?) is a check on every finding, not a scale. Each finding is
> sorted into **code enforces / defaults / governance guidance**. Scale A is
> measured and decided here: residents without their own email get a
> **managed account** with a **helper** who acts through an explicit
> "acting as" switch and is shown as *"via helper"*; the page speaks the
> viewer's and the author's language (`lang`/`dir`); a weekly printable
> sheet reaches neighbors with no device; machine-written translations show
> what still needs review. Scales B–D are open. Units are deliberately small:
> one seam, ≤ ~5 files, readable by an agent with a 32–64K context window.
> **Who is it for:** whoever picks up an `S`/`I` unit, and the cold reader at
> the close. **When to read the rest:** before starting a unit — read the
> Decisions table, then only your unit's card.

# Plan: IMPROVE-SOCIETY — integrative beyond one user

Measured from `main` `3e88224` (2026-11-17). Work lands on `development`;
nothing is pushed by the planning session. Numbers come from
`tools/society/society-measure.py` (kept as the gate, baseline
`tools/society/society-baseline.json`).

## What this lane is (and is not)

**Is:** who can take part at all (inclusion), who decides and how that is
seen (governance), how one community meets its neighbors (federation,
portability, open standards), and what the platform costs society (hosting,
sovereignty, energy, the commons) — each judged by whether it gives time and
attention back.

**Is not:** labels, alt text, empty states, jargon (done by IMPROVE-UX);
contrast, phone widths, hard-coded English, the CSS logical-properties sweep
(UI-refresh lane, `claude/ui-refresh-plan.md`); provisioning automation
(`claude/deployment-manager-plan.md`); new security policy (every unit that
touches access carries a SEC review step).

## The four scales

| Scale | What has to link | Failure | Lens domains | Status |
|---|---|---|---|---|
| **A. The whole community** (inclusion) | one design ↔ every resident | "it works for me" | Access, Cognition, Agency | **decided — units below** |
| **B. The community governing itself** | who decides ↔ how decisions are seen ↔ accountable moderation | god admins, decisions off-platform | Authority, Trust, Interpersonal | `// TODO ❓` not yet examined |
| **C. Between communities** | one instance ↔ its neighbors | walled garden, or privacy leaking across | Bilateral, Data, Spatial | `// TODO ❓` not yet examined |
| **D. The platform in society** | self-hosted ↔ managed, sovereignty, cost, energy, commons | only technical people can run it; drift to SaaS | Transpirational, Capacity, Value | `// TODO ❓` not yet examined |

## Decisions (scale A)

| # | Decision | Chosen | Alternatives rejected |
|---|---|---|---|
| D1 | How someone without their own email takes part | **Managed account + helper**: an account with no email and no own sign-in; a named helper acts for it through a scoped, time-boxed, audited `DelegationGrant` (the ADR 0001 caretaker delegation, finally wired) | Delegation only (still needs email); outbound-only (read, no voice) |
| D2 | Who creates a managed account for an adult | **Resident requests + GlobalAdmin approves**; requester attests consent; both steps audited; paper consent template in governance docs. Children: the guardian, no approval (ADR 0028/0038) | GlobalAdmin only (god part); any resident directly (unchecked impersonation) |
| D3 | What a helper may do | **Fixed "helper" preset, narrowable** by the approver: read, RSVP, post/reply/comment/react, messages, inventory check-out. **Never**: account management, grant changes, export, delete, voting (scale B). Grant `To` = +12 months, renewable | Full impersonation; action-by-action picker (an inclusion failure itself) |
| D4 | What other residents see | ***"Ingrid Hansen · via Per"*** on authored content, a marker on RSVPs; both identities in the audit log. Needs `ActedById` (additive) and one `_Byline` partial (none exists today — 25 views render the author directly) | Owner only (hidden ventriloquism); helper only (the person disappears) |
| D5 | Reaching people with no device | **Print stylesheet + printable notice + weekly printable sheet**, community-visible items only, the weekly sheet in the community's default language | Print stylesheet only; notice only |
| D6 | Right-to-left languages | **Plumbing now, CSS later**: direction derived from the language code (known RTL list, no schema), `dir` beside `lang` on page and content, Bootstrap's RTL build when `rtl`; the 52 physical CSS properties handed to the UI-refresh plan; `/admin/languages` warns until then | Full RTL now; declare LTR-only |
| D7 | Machine-written translations | **Mark, surface, guide**: a generated per-language list of still-machine-written keys; a community override counts as reviewed; `/admin/languages` shows % reviewed; translator "Needs review" filter; a governance guide | Guidance only; ship de/fr disabled until reviewed |
| D8 | A managed account later gets its own sign-in | **Upgrade in place**: guardian/admin attaches an email → standard verification → same id/history; the helper grant is revoked (audited) on completion; past "via" labels stay | Fresh account (history lost); helper keeps grant (no review prompt) |
| D9 | How a helper switches identity | **Explicit "Acting as" switch**: server-side session marker (not a claim), persistent banner, audited switch; no switch ⇒ the helper is themself; one helper may serve several people. Today delegation is **always on** and **first grant only** (`AuthorizationService.cs:165-180, 572-584`) | Always on (helper loses own standing); per-composer "post as" picker |

Not decisions but carried as defaults (no objection raised): guide
plain-language ceiling falls from 89 (E8), skip link (E9), kiosk pause (E10).

## Evidence (scale A, `3e88224`)

| # | Finding | Where | Lens | Layer | Sev |
|---|---|---|---|---|---|
| E1 | `<html lang="en">` literal although the layout resolves the effective language 5× — screen readers mispronounce every de/fr/da page | `Views/Shared/_Layout.cshtml:212` | Access, Cognition · *parts work, seams don't* | code | S |
| E2 | Content carries an authored-in language (ADR 0018) but **21** views render it without `lang` | see I05–I07 | Access · *silent coupling* | code | M |
| E3 | All **3** account-creation seams need the person's own email (sign-up, invitation, guardian child) | `IIdentityService.cs:42,75`, `IInvitationService.cs:84` | Access · closed-loop test fails | code | S |
| E4 | `DelegationGrant` exists (scoped, revocable, erased, exported) but has **no write seam and no Web surface**; when active it is always on and first-only | `Core/UserInfo/Group.cs:87`, `UserInfoService.cs:117-131`, `AuthorizationService.cs:165-180,572-584` | Authority, Access · *part with no linkage* | code | M |
| E5 | No print path — no `@media print`; the shared kiosk link is the only channel to people without a device | `wwwroot/css` | Access, Value · handoff test | code + defaults | M |
| E6 | `dir` never set; an admin can add any language (ADR 0116); `site.css` has 52 physical vs 8 logical direction properties | layout, `site.css` | Access, Fit · latent | code + hand-off | M |
| E7 | de/fr/da machine-written, native review parked; the translator role (ADR 0021) has no signal of what needs review | `Localization/Keys/*`, UI-refresh plan | Trust · *accidental integration* | code + guidance | M |
| E8 | 89 of 514 English guide sentences > 25 words (avg 17.3) | `Bootstrap/GuidePages/en` | Cognition | docs | L |
| E9 | No skip-to-content link | layout | Access | code | L |
| E10 | Kiosk auto-cycles with no viewer pause (WCAG 2.2.2) | `client/lib/kiosk.ts` | Access | code | L |
| E11 | Possible seam mismatch: the in-scope delegated `ActorContext` carries the **owner's** id but the **delegate's** group/community sets | `AuthorizationService.cs:568-580` | Authority · *silent coupling* | SEC review (unconfirmed) | ? |
| — | Already integrated (kept true by the gate's `expect`): guardian controls + time limits + approvals, guest accounts, shared kiosk link, reduced motion, 44 guides × 4 languages | — | — | — | ✓ |

## The units

Rules for every unit: **one commit, one seam, ≤ ~5 files** (plus
translation JSON). Each card names the files to read first. Intermediate
commits may compile without running. New strings go to en/de/fr/da (de/fr/da
machine-written — after I17 they land in the unreviewed list automatically).
A unit that makes a decision writes or amends an ADR in the same commit.
`society-measure.py --check` (after S01) and `ux-measure.py --check` must not
regress. Open questions sit as `// TODO ❓` at the unit that needs them; ask
Per when you reach one.

Suggested order: S01 → I01–I04 (cheap, broad) → I30 (ADR) → I31–I38 (the
helper core) → I44–I47 (byline) → the rest in any order → S99.

### Lane

| # | Unit | Depends | Done when |
|---|---|---|---|
| S00 | This plan + `tools/society/society-measure.py` + baseline | — | plan merged |
| S01 | **Gate**: report-only CI step `python3 tools/society/society-measure.py --check` next to the `ux-measure` step | S00 | CI prints the table; a raised count fails locally |
| S99 | **Close + cold read**: a fresh agent runs the gate, walks the journeys below on a running instance, checks every DoD line, writes the handoff note | all | handoff with before → after, or an honest held close |

### Language & structure (E1, E2, E6, E9)

| # | Unit | Read first | Depends | Done when |
|---|---|---|---|---|
| I01 | `<html lang="@effLang">` from the already-resolved effective language; integration test (de cookie → `lang="de"`) | `_Layout.cshtml:120-215`, one Web test using the language cookie | — | `html_lang_static` 0 |
| I02 | Pure `TextDirection.For(code)` → `ltr`/`rtl` (closed RTL list: ar, he, fa, ur, ps, sd, ug, yi, dv, ckb; region subtags ignored); unit tests | `Localization/LanguageCatalog.cs` | — | tests green |
| I03 | `dir` on `<html>` + load `bootstrap.rtl.min.css` instead of `bootstrap.min.css` when `rtl`; test | `_Layout.cshtml`, `_LayoutScripts.cshtml` | I01, I02 | `rtl_dir_support` true; added to `expect` |
| I04 | `lang`/`dir` on user content: `_MentionRenderer` accepts the content's language code and wraps the body in `<div lang dir>` (blank/unknown → no attribute); tests | `Shared/_MentionRenderer.cshtml`, `Post.cs:80-90` | I02 | partial emits both attributes |
| I05 | Pass the content language — batch 1: `Posts/Detail`, `Shared/_PostReply`, `Groups/PostDetail`, `Groups/_GroupPostReplies`, `Announcement/Detail`, `Event/Detail`, `Groups/EventDetail` | those views + the doc's `LanguageCode` | I04 | their count → 0 |
| I06 | Batch 2: `Page/Show`, `StaticPages/Page`, `Projects/ProjectDetail`, `Todos/TodoDetail`, `Todos/_TodoComments`, `Todos/_TodoDisplay`, `Boards/BoardDetail` | same | I04 | → 0 |
| I07 | Batch 3: `Shared/_BoardCard`, `Inventory/Detail`, `Directory/Detail`, `Notes/Index`, `Notifications/Index`, `Event/Calendar` (+ `Shared/_MentionRenderer` itself credited by I04). A surface with no stored language passes none, recorded as a justified survivor | same | I04 | `ugc_render_no_lang` ≤ survivors, re-based |
| I08 | Skip link: first focusable `<a href="#main" class="visually-hidden-focusable">` + `id="main"` on `<main>`; `layout.skip_to_content` key; test | `_Layout.cshtml` | — | `skip_link` true; in `expect` |
| I09 | `/admin/languages`: adding an RTL code shows "layout is partly right-to-left until …"; keys | `Views/Languages/Index.cshtml`, its controller | I02 | warning shows for `ar` |
| I10 | Hand-off: add "convert 52 physical direction properties in `site.css` to logical ones" to `claude/ui-refresh-plan.md` with the count and the I09 warning to remove after — docs only | UI-refresh plan | I09 | item visible in that plan |

### Kiosk (E10)

| # | Unit | Read first | Depends | Done when |
|---|---|---|---|---|
| I11 | Pause/resume button (`aria-pressed`, `data-kiosk-pause`) + Space toggles; paused stops cycling *and* scrolling, refresh continues; keys | `client/lib/kiosk.ts`, `Views/Kiosk/Index.cshtml` | — | `kiosk_no_pause` 0 |

### Translation review (E7, D7)

| # | Unit | Read first | Depends | Done when |
|---|---|---|---|---|
| I15 | `tools/society/unreviewed-keys.py`: writes `Localization/Keys/<lang>/_unreviewed.json` (every de/fr/da key today); `--check` fails if a key is missing from both a language file and the list's bookkeeping | `KnownTranslationKeys.cs:25-50` | — | three lists generated; loader ignores `_`-prefixed files (test) |
| I16 | Core: `LanguageCompleteness` gains `ReviewedPercent` (a key is reviewed if not listed **or** a community override row exists); unit tests | `Localization/LanguageCompleteness.cs`, `TranslationResource.cs` | I15 | tests: override flips a key to reviewed |
| I17 | `/admin/languages` shows "N % reviewed"; `/languages/translations` gains a "Needs review" filter; keys | `Views/Languages/Index.cshtml`, `Translations.cshtml` | I16 | filter lists only unreviewed keys |
| I18 | Governance guide: "Your language was machine-translated — appoint a translator, review with the filter" (help guide page `translator.md` extended en + 3 languages; `docs/guides/` admin note) — docs only | `GuidePages/en/translator.md` | I17 | guide links the filter |

### Print (E5, D5)

| # | Unit | Read first | Depends | Done when |
|---|---|---|---|---|
| I20 | Extract the inline community-visible test into a pure `CommunityVisibility` predicate (audience has the community flag, group not private, not community-targeted announcement, not draft); kiosk tests unchanged | `Services/KioskItemCatalog.cs:172-230` | — | predicate unit tests; kiosk tests green |
| I21 | Print stylesheet: hide nav/notice strip/buttons/composers, show link targets, sane page breaks, black on white | `wwwroot/css/site.css` | — | `print_stylesheet` true; in `expect`; manual print preview of 3 pages |
| I22 | `GET /events/{id}/notice` + `GET /announcements/{id}/notice`: one A4 page (title, date/time in the community time zone, place, short body); 404 unless `CommunityVisibility`; "Print notice" action on both detail pages; keys | `Event/Detail.cshtml`, `Announcement/Detail.cshtml`, I20 | I20, I21 | restricted item → 404 (test) |
| I23 | QR code on the notice linking to the item. `// TODO ❓` dependency: a small MIT library (e.g. QRCoder) or a BCL-only encoder? The repo prefers BCL-only (`IcsWriter` precedent) | I22 view | I22 | QR scans to the item URL |
| I24 | `GET /print/week?from=`: coming 7 days of community-visible events (`ListInRangeAsync`) + current announcements (`ListVisibleAsync`), filtered by `CommunityVisibility`, rendered in the **community default language**; no storage; tests | `IEventService.cs:93`, `IAnnouncementService.cs:37`, `LocaleSettings` | I20, I21 | test: private group event absent |
| I25 | Links to the weekly sheet from the events calendar and the admin hub; help guide `calendar.md` mention; keys | `Event/Calendar.cshtml`, `Views/Admin/Index.cshtml` | I24 | reachable in two clicks |

### Managed accounts & helpers (E3, E4, D1–D4, D8, D9)

| # | Unit | Read first | Depends | Done when |
|---|---|---|---|---|
| I30 | **ADR 0308** "Managed accounts and helpers" recording D1–D4, D8, D9, the helper preset, the "acting as" session marker and what a managed account can never do — doc only | ADR 0001 §delegation, ADR 0028, ADR 0141 | — | ADR merged |
| I31 | Core: `Profile.IsManaged` + `RegisterManagedAccountAsync(displayName, createdById)` — no password, cannot sign in (explicit guard in the sign-in lane), never mailed. `// TODO ❓` Identity's `RequireUniqueEmail` (`Program.cs:597`) needs an email: a synthetic `managed+{id}@kumunita.invalid` (RFC 2606, suppressed) or relax the validator for managed users? | `IdentityService.cs:220-300` (`RegisterCoreAsync`), `User.cs` | I30 | tests: created, sign-in refused, no mail staged |
| I32 | Guardian "add a child without email" option → `RegisterManagedAccountAsync` + the existing guardian link; guardian is the helper (grant with preset scope); tests | `GuardianController.cs:560-640`, `Views/Guardian/Index.cshtml:170-220` | I31, I34, I35 | child created with no email; guardian can act for it |
| I33 | Core: `ManagedAccountRequest` doc (`[DataClass]`) + `IManagedAccountService.RequestAsync(requesterId, displayName, consentAttested)` / `ApproveAsync(id, adminId, scope)` / `DeclineAsync`; approve = I31 + grant to the requester in one session; audit rows; tests | `CoreDocTypes.cs:86` (GU approval lane shape), `Invitation.cs` (doc style) | I31, I35 | tests: approve creates account + grant; decline creates nothing |
| I34 | Core: `HelperScope.Preset` (closed action-id list) + `HelperScope.Never` pinned by a test (account, grant, export, delete, vote); `Narrow()` only removes | `Authorization/AccessAction.cs` | — | test fails if a Never id enters the preset |
| I35 | Core grant write seams: `CreateGrantAsync` / `NarrowGrantAsync` / `RenewGrantAsync` / `RevokeGrantAsync` (owner, approver or GlobalAdmin), `To` default +12 months; one audit row each; tests | `UserInfo/Group.cs:60-110`, `IUserInfoService.cs:37` | I34 | tests per seam incl. revoke keeps the row |
| I36 | Authorization (D9): `GetActiveGrantAsync(delegateId, actingAsOwnerId)` — null owner ⇒ null grant; named owner ⇒ that grant only; both call sites pass the request's acting-as owner via a scoped `IActingAsContext` (default: none); tests (not acting → own standing; acting → owner within scope; two grants → the named one). **SEC review step**; also confirm or dismiss E11 | `AuthorizationService.cs:160-185, 545-585`, `UserInfoService.cs:117-131` | I35 | tests green; SEC note in the commit |
| I37 | Web: `POST /acting-as/{ownerId}` / `POST /acting-as/clear`; marker in a data-protected cookie (not a claim), validated each request against an active grant (stale → cleared); middleware fills `IActingAsContext`; audit row per switch; tests | `Security/RevocationStampMiddleware.cs` (middleware shape), `Program.cs` pipeline | I36 | tests: revoked grant clears the marker |
| I38 | Account menu "Act as …" list + persistent banner "You're acting as X — switch back" in `_LayoutNotices`; keys | `Shared/_AccountNav.cshtml`, `Shared/_LayoutNotices.cshtml` | I37 | banner on every page while acting |
| I39 | Resident form "Request a managed account for someone" (name, consent attestation) + `/admin/managed-accounts` queue (approve with narrowable scope checkboxes, decline, list helpers + renewal dates); keys | `Views/AdminGuests/Index.cshtml` (admin list shape) | I33 | request → approve end to end |
| I40 | Notifications: `managed.request` → GlobalAdmins; `managed.decided` → requester; `helper.renewal` 30 days before `To` → helper + admins; add to `NotificationKinds.Known`; tests | `Notifications/NotificationKinds.cs`, an existing scheduled tick | I33, I35 | three kinds emitted with links |
| I41 | `ActedById` (additive) set by write lanes while acting — batch 1: posts, replies, group posts, group replies; tests | `PostService.cs` create/reply lanes | I36 | tests: acting post stores both ids |
| I42 | Batch 2: announcement comments, to-do comments, event RSVPs, inventory check-outs | those services | I36 | same |
| I43 | Batch 3: messages, group messages | `Messaging/`, `GroupMessaging/` services | I36 | same |
| I44 | `_Byline` partial (author name + link + time) — batch 1: `Posts/*`, `Shared/_PostReply`, `Groups/PostDetail`, `Groups/_GroupPostReplies`, `Groups/Detail`, `Groups/EventDetail` | those views | — | identical render (snapshot test) |
| I45 | Batch 2: `Announcement/*`, `Event/Detail`, `Event/_EventCard`, `Blog/Feed`, `Page/Show`, `Inventory/Detail`, `Moderation/Index`, `Moderation/Resolve` | same | I44 | same |
| I46 | Batch 3: `Projects/*`, `Todos/*`, `Boards/BoardIndex`, `Boards/_BoardBylineLinksTags`, `Goals/GoalDetail` | same | I44 | no view renders an author name outside `_Byline` (script check) |
| I47 | `_Byline` renders "· via {helper}" when `ActedById` ≠ author; RSVP marker; keys; tests | `_Byline` | I41–I46 | label visible on all surfaces |
| I48 | Core upgrade in place (D8): `AttachEmailAsync(managedId, email, actorId)` (guardian of the child / GlobalAdmin) → standard verification; on verify `IsManaged=false` and every grant owned by the account revoked; audit; tests | `IdentityService.cs` verify lane, I35 | I31, I35 | tests: same id, grants revoked |
| I49 | Upgrade form on the guardian child page and `/admin/managed-accounts`; keys | I39 view, `Guardian/Detail.cshtml` | I48 | end to end |
| I50 | Privacy: `[DataClass]` + erasure block + export scope for `ManagedAccountRequest`; who exercises a managed person's GDPR rights (`// TODO ❓` the helper, or only admin on request?) | `ResidentAccountRowsEraser.cs`, `Portability/UserScopeInventory.cs` | I33 | data-class test green |
| I51 | **SEC review** of I31–I50 (independent agent or SEC lane): impersonation paths, acting-as marker, preset vs Never, audit chain identity → grant → action → record | diffs | I50 | review note; findings fixed or filed |
| I52 | Governance guidance: help guide "Helping a neighbor" (en + 3), paper consent template, helper responsibilities, the 12-month review — docs only | `GuidePages/en/child-accounts.md` (shape) | I39 | guide reachable from the request form |

### Plain language (E8)

| # | Unit | Read first | Depends | Done when |
|---|---|---|---|---|
| I55 | Rewrite long sentences, en batch 1: `kiosk`, `deleting-an-account`, `child-accounts`, `translator`, `moderators`, `directory`, `communities` (32) | those guides | — | count ≤ 57, re-based |
| I56 | En batch 2: `security`, `group-settings`, `calendar`, `boards`, `admins`, `quiet-hours`, `projects`, `platform`, `pages`, `notes` (25) | same | — | ≤ 32 |
| I57 | En batch 3: the remaining 27 guides with ≥ 1 long sentence | same | — | ≤ 5 justified survivors |
| I58 | Re-sync de/fr/da guide pages to the rewritten English (machine, marked for review per I18's guide) | `GuidePages/{de,fr,da}` | I55–I57 | parity of headings/sections |

## Definition of Done (scale A)

1. `society-measure.py --check` green; counts at or below: `html_lang_static`
   0, `ugc_render_no_lang` ≤ justified survivors, `email_bound_account_paths`
   ≤ 3 **with** `managed_account_path` true (and in `expect`), `kiosk_no_pause` 0,
   `guide_long_sentences_en` ≤ 5.
2. `expect` gains `skip_link`, `print_stylesheet`, `rtl_dir_support`,
   `delegation_surface`.
3. ADR 0308 merged; I36/I51 SEC notes recorded; E11 confirmed or dismissed.
4. `ux-measure.py --check`, `dotnet build`, unit + integration tests,
   translation parity green.
5. Handoff note with before → after and anything held, honestly.

## Journeys for the cold read (`S99`)

| Who | Journey | Passes when |
|---|---|---|
| Daughter (resident) | Requests a managed account for her mother → admin approves → acts as mother → RSVPs and posts → switches back | post shows "· via"; her own feed is hers when not acting; audit shows both ids |
| Guardian | Adds a 7-year-old with no email → acts for the child → later attaches an email → child verifies | same id, history kept, grant revoked |
| Screen-reader user (de) | Opens a German page with a French post | `html lang="de"`, post `lang="fr"` |
| Volunteer | Prints the weekly sheet for the noticeboard | community-visible items only, community language |
| Community translator | Opens "Needs review", fixes 10 strings | `% reviewed` rises |
| Kiosk viewer | Pauses the wall display with Space | cycling stops, content still refreshes |

## Scales B–D (not yet examined)

`// TODO ❓` Examined in later sessions of this lane, one scale at a time,
with the same workflow (measure → evidence → one question at a time →
units appended here). Seeds from the first look, not measured:

- **B governance:** no polls/votes or decision record; moderation
  accountability (who sees moderator actions, appeal); the helper preset
  already excludes voting (D3).
- **C between communities:** OpenIddict referenced once; iCal (ADR 0112) and
  portability (ADR 0108/0148) exist; cross-instance escalation outcome
  parked (IMPROVE-UX E22).
- **D society:** self-hosting docs vs managed hosting
  (`claude/deployment-manager-plan.md`), operating cost and energy figures,
  licence and contribution path.

## Not in this lane (recorded so nobody re-finds it)

- CSS logical-properties sweep (52 properties) → UI-refresh (via I10).
- Native human review of de/fr/da → communities, enabled by I15–I18.
- SMS or phone channels → not proposed; revisit only if a community asks.