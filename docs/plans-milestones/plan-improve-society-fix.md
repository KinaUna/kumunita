---
id: plan-improve-society-fix
title: "Plan: IMPROVE-SOCIETY fix round — close the scale-A seams"
tier: living
kind: plan
status: proposed
audiences: [developer, agent]
related:
  - docs/archive/lanes/improve-society/plan-improve-society.md
  - docs/archive/lanes/improve-society/improve-society-handoff-notes.md
  - docs/adr/0308-managed-accounts-and-helpers.md
  - docs/SECURITY-AUDIT.md
  - docs/philosophy/anti-patterns.md
lane: improve-society
updated: 2026-12-15
---

> **Abstract:** the follow-on round of IMPROVE-SOCIETY scale A. An independent
> verification of `development` @ `5b19ea6f` found the gate green but the
> lane's central linkage broken at several seams. That linkage runs identity →
> grant → acting-as → authorization → author pair → byline → inbox. Concretely:
> D9's switch still falls back to always-on delegation; the author pair is
> stored inverted against D4; scope narrowing is never enforced; the "via"
> label shows a raw id; the weekly sheet prints Razor source; six units
> (I09, I10, I15–I18) never landed. This plan fixes them as small units. Two
> things are deliberate: one shared `IActingAuthorship` seam replaces eight
> private copies, and every fix carries a test that crosses the seam it
> repairs. **Who is it for:** whoever picks up an `F` unit, and the cold
> reader at F99. **When to read the rest:** before starting a unit — read
> the Rules and your unit's row, then the unit's prompt.

# Plan: IMPROVE-SOCIETY fix round

Measured from `development` `5b19ea6f` (2026-12-15). The evidence is the
verification note (project doc `claude/improve-society-verification.md`).
The verifying session had no .NET SDK, so **S1 is a strong reading of the
code that F01's first test must confirm** before the fix lands.

## Why this round exists (the lens)

Every part passed its own test, and the gate counted the parts. The
failures sit where parts meet — *parts work, seams don't*, *silent
coupling*, *signals without loops*. The rule for this round is therefore:
**each unit's test crosses the seam it fixes** (a render test for a view, a
lane test that goes through the shared seam, an integration test from
grant creation to a read decision). A model-only or partial-only test does
not count as Done.

## Decisions

| # | Decision | Status |
|---|---|---|
| FD1 | No acting-as marker ⇒ **no grant** (ADR 0308 D9 as written). The pre-lane always-on read is removed, not kept as a fallback | settled by ADR 0308 |
| FD2 | While acting: **`AuthorId` = the managed account, `ActedById` = the helper** (ADR 0308 D4 as written; matches the existing field docs on `Message.ActedById`) | settled by ADR 0308 |
| FD3 | **One Core seam** `IActingAuthorship` resolves the pair, checks the live grant's scope via `CanActForAsync`, and audits a refusal. It replaces the 8 private `ResolveActedById` copies | proposed (structure, follows FD1/FD2) |
| FD4 | `_Byline` resolves the helper's display name itself (the `_MentionRenderer` precedent: services from `RequestServices`). It replaces the 8 per-view `ResolveViaHelperName` copies | proposed |
| FD5 | Rows written inverted by I41–I43 before F03–F06 | **decided 2026-12-15 — leave them.** "Acting as" was never used on a deployed `development` build, so there is nothing to migrate; recorded in ADR 0308 by F17. F07 is dropped |
| FD6 | How a managed account's inbound reaches its helper | **decided 2026-12-15 — both.** Notifications to a managed account are also copied to each active helper's own inbox, labelled "for Ingrid" (so a reply is noticed); while acting, the notifications and messages pages read the managed account's inbox and threads (so it is answered as Ingrid). F12b–F12d |
| FD7 | A managed person's GDPR rights and the consent record | **decided 2026-12-15.** (1) **A GlobalAdmin carries out export or deletion on request**: the helper, a guardian or the person asks in the app; both the request and the action are audited; D3 stays intact (a helper never exports or deletes). Children: ADR 0143 unchanged. (2) **The consent record survives its requester, pseudonymised**: `RequesterId` → the erasure tombstone, attestation, dates and approving admin kept under audit retention; removed when the managed account itself is erased. F16a–F16c |
| FD8 | I23's QR code library | **no decision needed** (corrected 2026-12-15): QRCoder has been a dependency since ADR 0174 (MFA enrollment QR, 2026-10-26); I23 reused it. The verification's claim that I23 added it was wrong |

## Rules for every F unit (one place — prompts link here)

- **Start from `development`**, note the commit you started from, one commit per unit.
- **≤ ~5 files plus tests.** Each prompt names the files to read first; read only those.
- **A test that crosses the seam** (see the lens above). Write it first and watch it fail on the unfixed code.
- **Cite ADR 0308 in code comments, never unit codes.** The lane-code ratchet is `tools/devx/devx-check.ps1`.
- **Gates:** `pwsh tools/check.ps1 -Fast` red set identical to baseline (stash and re-run, don't assume); `python3 tools/society/society-measure.py --check` and `python3 tools/ux/ux-measure.py --check` exit 0.
- **Open questions are asked, not decided.** A `// TODO ❓` is a question for Per: stop at it and ask. Don't resolve it "per the don't-pause rule". The original lane's I31 and I50 did.
- **Commit message:** `fix(<area>): <what> (IMPROVE-SOCIETY F<NN>)`, written to a file and committed with `git commit -F`. After the commit, stamp the prompt's front matter `landed: <hash>`.

## Evidence (from the verification, `5b19ea6f`)

| # | Finding | Fixed by |
|---|---|---|
| S1 | No marker → always-on, first-grant read; helpers and guardians who are not switched likely read with the managed person's standing (`AuthorizationService.cs:176-183, 417, 596-609`) | F01 |
| S2 | Pair stored inverted (`AuthorId` = helper, `ActedById` = managed) in 8 services; byline reads "Per · via Ingrid"; DMs "as Ingrid" come from Per | F02–F06 |
| S3 | "via" shows a raw subject id (8 copies of `ResolveViaHelperName`) | F08 |
| S4 | Scope narrowing never enforced (`CanActForAsync` has no caller) | F02–F06 |
| S5 | `Notice/Weekly.cshtml:25,38,50` print Razor source | F10 |
| M1 | `dir="@(BodyLang)"` holds a language code; swapped body keeps the authored-in `lang` | F11 |
| M2 | "via" absent on replies, to-do comments, messages, group messages | F09 |
| M3 | Managed inbound reaches no one; mail staged to `@kumunita.invalid` | F12a–F12d |
| M4 | I09, I10, I15–I18 never landed | F13 |
| M5 | I01/I03 tests red: their `<html\b[^>]*>` matches `<html>` in a layout comment | F14 |
| M6 | `ugc_render_no_lang` reads a fixed list and passes any `lang=`/`dir=` | F15 |
| M7 | Consent record erased with its requester; GDPR question half-answered | F16a–F16c |
| L1–L2 | Open `// TODO ❓`s decided in-lane (I31, I50); I51 SEC review missed S1–S4 | F17 |

## The units

| # | Unit | Read first | Depends | Done when |
|---|---|---|---|---|
| F01 | **No marker ⇒ no grant.** `ResolveActiveGrantAsync` returns null without a marker. First a failing integration test: a guardian adds a no-email child (grant created), then reads a post in their *own* restricted group and their own draft — both must be allowed. Update `G10_DelegateWithoutReadDenied`, `GE10_DelegateWithoutReadDenied`, `ActingAsGrantResolutionTests` #8–9 to set a marker. `GetActiveGrantAsync` stays for the menu only, or is deleted if unused | `AuthorizationService.cs:160-190, 590-612`; `ActingAsGrantResolutionTests.cs:200-270` | — | the integration test is green; no read path calls the always-on form |
| F02 | **`IActingAuthorship` seam** (Core): `ResolveAsync(actorId, actionId, ct)` → `(AuthorId, ActedById)`. Not acting gives `(actor, null)`. Acting and in scope gives `(owner, helper)`. Acting and out of scope throws `UnauthorizedAccessException` (`CanActForAsync` writes the refusal row). Also `IsAuthorAsync(docAuthorId, actorId)` for author-only edits. Unit tests only; no lane uses it yet | `IActingAsContext.cs`; `UserInfoService.cs` `CanActForAsync`; `HelperScope.cs` | F01 | tests: 3 resolve paths + refusal audit row + edit check |
| F03 | Posts lanes through the seam: community posts, replies, group posts, group replies. Delete the private `ResolveActedById` copies; membership and author-only checks use the resolved author | `PostService.cs:500-540, 650-690, 880-895`; `GroupPostService.cs`; `ActedByIdWriteLaneTests.cs` | F02 | acting post: `AuthorId` = managed, `ActedById` = helper; unticked `post` → refused |
| F04 | Announcements + comments, events + RSVPs (incl. guardian RSVP service), inventory check-outs | those services; `ActedByIdWriteLaneTestsBatch2.cs` | F02 | same pair + scope assertions per lane |
| F05 | Projects, boards, to-dos, to-do comments (`ProjectsStore`, `ProjectService`, `BoardService`, `TodoService`, `TodoCommentService`) | those services | F02 | same; no `ResolveActedById` left in Core (grep) |
| F06 | Messages + group messages: `SenderId` = managed account while acting, `ActedById` = helper; thread participation follows `SenderId` | `MessagingService.cs:340-470`; `GroupMessagingService.cs`; `ActedByIdWriteLaneTestsBatch3.cs` | F02 | a reply to a message sent "as Ingrid" lands in Ingrid's thread |
| F08 | `_Byline` resolves the helper's display name from `ActedById` (FD4). `BylineModel` drops `HelperDisplayName`; the 8 views drop `ResolveViaHelperName` and `_bylineHelper`. **Render test** through a real view (`Posts/Detail`) asserting "Ingrid Hansen · via Per" | `_Byline.cshtml`; `BylineModel.cs`; `ViaHelperLabel.cs`; `BylinePartialTests.cs` | F03 | no subject id in the rendered label; no copy left (grep) |
| F09 | "via" on replies (`_PostReply`, `_GroupPostReplies`), to-do comments, message threads (direct + group): a small `_ViaHelper` partial shared with `_Byline`; view models carry `ActedById` | those views + their view models | F08, F06 | render test per surface family (reply, comment, message) |
| F10 | Weekly sheet headings: resolve the three strings in the controller into `PrintWeekViewModel` (no `@x ? :` in markup). **Render test** of `/print/week` asserting the heading text | `Notice/Weekly.cshtml`; `NoticeController.cs:190-320`; `PrintWeekSheetTests.cs` | — | rendered HTML has "Events"/"Announcements", no `is null ?` |
| F11 | Notice + weekly `lang`/`dir`: `dir` from `TextDirection.For`; the swap returns the language of the text it chose, so `BodyLang` follows the body. Fix the `PrintWeekSheetTests.cs:176` pin | `Notice/Index.cshtml:25`; `Notice/Weekly.cshtml:31,43`; `NoticeController.cs` `SwapEvent`/`SwapAnnouncement` | F10 | German body → `lang="de" dir="ltr"`; `ar` → `dir="rtl"` |
| F12a | Never mail a managed account: `StageEmailNudgeAsync` (and any other `IMailerStage` caller resolving a recipient address) skips `Profile.IsManaged`. The inbox row is still written | `NotificationService.cs:260-330`; `IMailerStage.cs` | — | test: managed recipient → inbox row, no outbox row |
| F12b | **Copy to helpers** (Core, FD6): when a notification is written for a recipient whose `Profile.IsManaged` is true, also write one row per **active helper** (new `IUserInfoService.GetActiveHelpersAsync(ownerId)`), same kind and link, with a new additive `Notification.OnBehalfOfId` = the managed account; the idempotency key gets a `:for:{helperId}` suffix; the helper's own email preferences and quiet hours apply | `NotificationService.cs` (the write lane); `Notification.cs`; `IUserInfoService.cs:37-70`; `UserInfoService.cs` grant reads | F12a | closed-loop test: neighbor replies to Ingrid → her helper's inbox has the row with `OnBehalfOfId` = Ingrid; an expired or revoked grant gets nothing |
| F12c | **Read as Ingrid while acting** (Web, FD6): `NotificationsController` and `MessagesController` (list, thread, mark-read, reply) use the acting-as owner when `IActingAsContext` is set, the signed-in subject otherwise; the reply lane goes through F06's seam | `NotificationsController.cs`; `MessagesController.cs`; `IActingAsContext.cs`; `ActingAsMiddleware.cs` | F06, F12b | integration test: acting as Ingrid, `/notifications` and `/messages` show her rows; switching back shows the helper's |
| F12d | **"for Ingrid" in the inbox**: rows with `OnBehalfOfId` show "for {name}" (name resolved as in F08) and a "Switch to {name}" action posting to `/acting-as/{ownerId}` with a return URL to the item; keys en/de/fr/da | `Views/Notifications/Index.cshtml`; its row model; `ActingAsController.cs` (return-URL handling) | F12b, F08 | render test: label and action present, no subject id |
| F13 | Land the six missing units **as their original cards**: I09 (RTL warning), I10 (UI-refresh hand-off), I15 (unreviewed-key lists), I16 (`ReviewedPercent`), I17 (% reviewed + "Needs review" filter), I18 (translator guide). One commit each, prompts `f13-i09`…`f13-i18` | `docs/archive/lanes/improve-society/plan-improve-society.md` rows I09–I18 | — | the six cards' Done-when lines |
| F14 | I01/I03 tests: match the real tag (skip `@* … *@` comments before matching, or anchor on `<html lang=`). No change to the layout | `HtmlLangAttributeTests.cs:60-90`; `HtmlDirAttributeTests.cs:55-90` | — | both green; a deliberately broken tag still fails |
| F15 | Gate: `ugc_render_no_lang` scans every view again. It counts `new MentionBodyModel(` without a language argument, plus `MarkdownRenderer.RenderHtml(` outside an element carrying `lang="@` (survivors keep their one-line justification). It also counts `dir="@(` values not produced by `TextDirection.For` as a new `dir_not_direction` metric | `tools/society/society-measure.py:28-110`; baseline | F11 | re-based honestly; the M1 bug would have failed it |
| F16a | **Consent record survives its requester** (FD7 part 2): move `ManagedAccountRequest` from delete to **pseudonymize** in `ResidentAccountRowsEraser` (`RequesterId` → `Erasure` tombstone, the blocks 10–12 shape); erase it with the **managed account** instead; update its `[DataClass]` | `ResidentAccountRowsEraser.cs` (block 16, blocks 10–12); `ManagedAccountRequest.cs`; `Privacy/Erasure.cs` | — | tests: erase requester → row kept, requester tombstoned; erase managed account → row gone |
| F16b | **Data-rights request seam** (Core, FD7 part 1): `ManagedDataRequest` doc (`Kind` Export/Delete, `ManagedAccountId`, `RequestedById`, `Status`, `DecidedById`, dates, `[DataClass]`); `IManagedAccountService.RequestDataActionAsync` (caller must be an active helper or the guardian) and `CompleteDataActionAsync(adminId)` — Export runs `IPortabilityService.ExportAsync` for the managed account and returns the stream to the admin; Delete runs `IIdentityService.DeleteAccountAsync(managedId, adminId)`; one audit row per step | `UserInfo/IManagedAccountService.cs`; `ManagedAccountRequest.cs` (doc shape); `Portability/PortabilityService.cs:44-70`; `Identity/IdentityService.AccountOps.cs:186` | F16a | tests: helper requests → admin completes → audit rows; non-helper refused; helper can't complete |
| F16c | **Request and act in the app**: "Request a copy of / deletion of {name}'s data" on the helper's acting banner menu; `/admin/managed-accounts` lists open data requests with "Download export" / "Delete account" (confirm step); erasure and export of `ManagedDataRequest` itself wired; keys en/de/fr/da | `Views/AdminManagedAccounts/*` (I39); `Shared/_LayoutNotices.cshtml` (acting banner); `ResidentAccountRowsEraser.cs` | F16b | end-to-end test: request → admin download returns the managed account's archive; delete → account gone, audit trail kept |
| F17 | Docs truth pass: the handoff note (ledger, "known reds", survivor claim), SECURITY-AUDIT §3 F4/F5 (re-read against FD1/FD2), ADR 0308 consequences (always-on removed; FD3/FD4; FD5: no migration, "Acting as" was never used on a deployed build; FD7: admin-run data rights on request, consent record pseudonymised), `helping-a-neighbor.md` checked against the fixed behaviour — docs only | those files | F01–F16 | every claim traceable to a commit or test |
| F99 | **Cold read** by a fresh agent on a running instance: the original plan's six journeys plus "a neighbor replies to Ingrid" and "admin unticks `message`" | `plan-improve-society.md` § Journeys | all | handoff appended; honest held close if anything fails |

Suggested order: F01 → F02 → F03 → F08 (the visible fix) → F04–F06 → F09 → F10, F11, F12a, F14 (independent, any time) → F12b → F12c → F12d → F15 → F16a → F16b → F16c → F13 → F17 → F99.

## Definition of Done

1. F01's integration test is green: a guardian who is not switched keeps their own standing.
2. Acting writes store `(managed, helper)` on every lane, and an unticked action is refused with an audit row. No private `ResolveActedById` and no `ResolveViaHelperName` remain (grep).
3. Rendered pages read "Ingrid Hansen · via Per" on posts, replies, comments, messages and RSVPs (render tests).
4. The weekly sheet and notice render real headings, a direction value in `dir`, and a `lang` that matches the printed text (render tests).
5. Managed accounts are never mailed; a reply to a managed account reaches its helper's own inbox and can be answered as them (F12b–F12d closed-loop tests green).
6. I09, I10, I15–I18 have landed; I01/I03 tests are green; the gate scans again.
7. FD5–FD7 are recorded in ADR 0308 (F17).
8. F99's cold read passes, or the close is honestly held.