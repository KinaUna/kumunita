using Kumunita.Core.Bootstrap;
using Kumunita.Core.Identity;
using Kumunita.Core.Localization;
using Kumunita.Core.UserInfo;
using Marten;
using Microsoft.Extensions.Options;

namespace Kumunita.Core.Notifications;

/// <summary>
/// The <c>M6</c> (Notifications) composition service (ADR 0076). A
/// store-composing service over the frozen seams:
/// <see cref="IDocumentStore"/> (reads open their own
/// <c>QuerySession</c>), <see cref="IUserInfoService"/> (the
/// frozen <c>GetProfileAsync</c> read lane for the recipient's
/// <c>Profile.EmailLanguage</c> + <c>Email</c> — ADR 0061),
/// <see cref="ITranslationProvider"/> (the ADR 0061
/// <c>preferredLanguageCode</c> → <c>DefaultLanguageCode</c> → <c>en</c>
/// chain), and <see cref="IMailerStage"/> (the M1 durable-email
/// seam — the <c>StageAsync</c> idempotency guarantee is the **sole
/// email-side** dedup mechanism; the inbox-side dedup is the
/// <c>IdempotencyKey</c> look-up in <c>EmitAsync</c>, D4 / F10).
/// <para>
/// **Personal read, not an <c>AccessAction</c> decision (D3):** no
/// <c>Authorization.IAuthorizationService</c> in the constructor —
/// the <c>RecipientId</c> is the whole access story; no audit row is
/// emitted for an inbox read (F11).
/// </para>
/// </summary>
public sealed class NotificationService : INotificationEmitter
{
    /// <summary>The inbox cap (D8) — the most recent 50 rows, newest-first.</summary>
    public const int InboxCap = 50;

    private readonly IDocumentStore _store;
    private readonly IUserInfoService _userInfo;
    private readonly ITranslationProvider _translator;
    private readonly IMailerStage _mailer;
    // M20 (ADR 0121, D4) — the ADR 0019 platform-default time zone read
    // (GetDefaultTimezoneAsync) the quiet gate's effective-zone chain rides:
    // Profile.TimeZone override → platform default → UTC floor. Optional
    // (CS1736) so the existing test-construction sites that pass only the
    // four frozen seams keep compiling unchanged; a test that needs the quiet
    // gate to resolve a non-UTC zone passes it explicitly. Absence (null) →
    // the chain falls through to the UTC floor (the safe, never-quiet-for-zone
    // default: a schedule is still evaluated against UTC, never throws).
    private readonly ILocalizationService? _localization;
    private readonly bool _suppressSampleAccounts;
    // The instance's public base URL (the C3-07 IInstanceBaseUrlReader seam —
    // the read contract over the VerificationOptions.BaseUrl value, so this
    // module codes against a contract, not the concrete Identity policy type).
    // Used to turn the same-origin relative LinkPath into the absolute link the
    // email carries. Absence (null reader, e.g. test harnesses) → empty (the
    // email carries the relative path, a dev-only shape — a human can still
    // copy it into the browser bar).
    private readonly string _baseUrl;

    public NotificationService(
        IDocumentStore store,
        IUserInfoService userInfo,
        ITranslationProvider translator,
        IMailerStage mailer,
        IOptions<NotificationOptions>? options = null,
        // The instance base URL for the email's absolute link (C3-07, ADR 0297 —
        // the IInstanceBaseUrlReader read contract over the Identity
        // VerificationOptions.BaseUrl value; this module codes against the
        // contract, not the concrete policy type). Optional (CS1736
        // trailing-param idiom) so the existing test-construction sites that
        // pass only the four frozen seams keep compiling unchanged.
        IInstanceBaseUrlReader? baseUrlReader = null,
        // M20 (ADR 0121, D4) — the ADR 0019 platform-default zone read the
        // quiet gate's effective-zone chain uses. Optional (CS1736 trailing
        // param) so the eight existing construction sites (seven test
        // harnesses + the DI lambda) keep compiling unchanged; a test that
        // needs the gate to resolve a non-UTC zone passes a stand-in.
        ILocalizationService? localization = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _userInfo = userInfo ?? throw new ArgumentNullException(nameof(userInfo));
        _translator = translator ?? throw new ArgumentNullException(nameof(translator));
        _mailer = mailer ?? throw new ArgumentNullException(nameof(mailer));
        _localization = localization;
        // ADR 0078 — the host binds SuppressForSampleAccountsInProduction to
        // !IsDevelopment() in Program.cs; in Development (Mailpit) sample
        // accounts behave like real residents; in Production/Staging they are
        // silently skipped. Absence (null options, e.g. test harnesses) → false.
        _suppressSampleAccounts = options?.Value.SuppressForSampleAccountsInProduction ?? false;
        // C3-07 (ADR 0297) — the instance base URL via the IInstanceBaseUrlReader
        // contract (null reader, e.g. a test harness that omits the seam → the
        // empty-string relative-path fallback, the M1 verification link shape).
        _baseUrl = baseUrlReader?.BaseUrl ?? string.Empty;
    }

    /// <summary>
    /// Turn the same-origin relative <paramref name="linkPath"/> into the
    /// absolute link the email carries, using the instance's public
    /// <c>BaseUrl</c> (the <see cref="Identity.VerificationOptions.BaseUrl"/>
    /// absolute-link precedent — the M1 verification email builds its
    /// one-time link the same way). When <c>BaseUrl</c> is unset (a dev-only
    /// shape) the relative path is returned as-is — a human reading the mail
    /// can still copy it into the browser's bar (the same fallback the
    /// verification link uses). An empty/whitespace <paramref name="linkPath"/>
    /// returns <see cref="string.Empty"/> (no link to append).
    /// </summary>
    private static string AbsoluteLink(string baseUrl, string? linkPath)
    {
        if (string.IsNullOrWhiteSpace(linkPath)) return string.Empty;
        return (baseUrl is string root and not "" ? root.TrimEnd('/') : string.Empty) + linkPath;
    }

    /// <summary>
    /// The writer (D4, D5, D7): stores the <see cref="Notification"/> row on
    /// <paramref name="session"/> (the inbox is the durable record) and
    /// **conditionally** calls <see cref="IMailerStage.StageAsync"/> (only if
    /// the recipient's preference enables the kind, D7), in the same
    /// transaction (C3 — the domain write + the outbox row + the envelope
    /// commit atomically). **Dedup (D4, F10):** if a <see cref="Notification"/>
    /// row with the same <paramref name="idempotencyKey"/> already exists
    /// (looked up on <paramref name="session"/>, the
    /// <c>IdempotencyKey</c> index in <c>NotificationDocTypes</c>), the method returns
    /// that existing row **without** storing a second row and **without**
    /// calling <c>StageAsync</c> — a re-emission of the same logical event is
    /// a no-op (no second inbox row, no second email). The key itself is the
    /// **emitter's** responsibility (D4) — a stable, content-derived
    /// <c>notification:{kind}:{stable-source-id}</c> string (the §6.3 table).
    /// Returns the stored (or pre-existing) row, or <c>null</c> when the
    /// recipient is a sample account in a production environment (ADR 0078 —
    /// the suppression gate: no inbox row, no email, no side effects).
    /// </summary>
    public async Task<Notification?> EmitAsync(
        IDocumentSession session,
        string recipientId,
        string kind,
        string idempotencyKey,
        string? body,
        CancellationToken ct = default)
        => await EmitAsync(session, recipientId, kind, idempotencyKey, body, targetId: null, linkPath: null, acceptPath: null, declinePath: null, onBehalfOfId: null, ct).ConfigureAwait(false);

    /// <summary>
    /// ADR 0084 — the writer with the per-target subscription gate. Same
    /// contract as <see cref="EmitAsync(IDocumentSession, string, string, string, string, CancellationToken)"/>,
    /// plus: when <paramref name="kind"/> is in
    /// <see cref="NotificationKinds.OptInKinds"/> and <paramref name="targetId"/>
    /// is provided, the recipient's effective
    /// <see cref="IsSubscriptionEnabledForAsync"/> choice is consulted **
    /// first** (before dedup, before the profile read, before staging — the
    /// gate short-circuits with a <c>null</c> return, the ADR 0078
    /// sample-suppression shape): a disabled recipient stores no inbox row
    /// and no email, exactly as if the event never happened. <c>null</c> /
    /// empty <paramref name="targetId"/> (legacy emitters, or kinds with no
    /// per-target scope) skips the gate — the kind's existing behavior is
    /// unchanged. <paramref name="linkPath"/> is the same-origin relative
    /// path to the item this notification is about (e.g.
    /// <c>/posts/{id}#reply-{replyId}</c>): it is stored on the
    /// <see cref="Notification.LinkPath"/> field (the inbox renders it as a
    /// clickable link) and appended to the **email** body as an absolute
    /// link via the instance <c>BaseUrl</c> (the
    /// <see cref="Identity.VerificationOptions.BaseUrl"/> precedent).
    /// <c>null</c> / empty <paramref name="linkPath"/> (the non-content
    /// kinds: reports, to-dos, account lanes) stores no
    /// link and appends nothing.
    ///
    /// <paramref name="acceptPath"/> / <paramref name="declinePath"/> (ADR 0095) are
    /// the same-origin relative paths to the ACCEPT / DECLINE **actions** this
    /// notification offers (e.g. <c>/groups/{id}/invitations/accept</c>). They
    /// are stored on <see cref="Notification.AcceptPath"/> /
    /// <see cref="Notification.DeclinePath"/> (the inbox renders them as
    /// clickable action buttons) and appended to the **email** body as absolute
    /// links via the instance <c>BaseUrl</c> with localized
    /// <see cref="KnownTranslationKeys"/> labels — the same absolute-link
    /// precedent as <paramref name="linkPath"/>. <c>null</c> / empty (every
    /// kind that isn't actionable, and every emitter that predates the
    /// fields) stores nothing and appends nothing. A group-invite notification
    /// supplies **both** (accept and decline); the two are independent —
    /// either may be absent.
    /// </summary>
    public async Task<Notification?> EmitAsync(
        IDocumentSession session,
        string recipientId,
        string kind,
        string idempotencyKey,
        string? body,
        string? targetId = null,
        string? linkPath = null,
        string? acceptPath = null,
        string? declinePath = null,
        string? onBehalfOfId = null,
        CancellationToken ct = default)
    {
        ValidateEmitArguments(session, recipientId, kind, idempotencyKey);

        // (0) ADR 0084 — the per-target subscription gate. Consulted **
        //     first** (before dedup, before the profile read, before the
        //     sample-suppression gate — a disabled recipient short-circuits
        //     with no side effects of any kind). Skipped for a kind with no
        //     per-target scope (targetId absent — the gate has nothing to
        //     resolve against): legacy emitters that don't pass targetId are
        //     unaffected. The default (opt-in vs opt-out) is resolved inside
        //     IsSubscriptionEnabledForAsync from the
        //     NotificationKinds.OptInKinds table: opt-IN kinds (the 3 new
        //     ADR 0084 kinds) default to disabled, opt-OUT kinds (group.post
        //     and the other 10 legacy kinds) default to enabled.
        if (!string.IsNullOrWhiteSpace(targetId)
            && !await IsSubscriptionEnabledForAsync(session, recipientId, kind, targetId, ct).ConfigureAwait(false))
        {
            return null;   // ADR 0084 — recipient disabled this (kind, target): suppress
        }

        // (1) Inbox-side dedup (D4 / F10): a same-key row already stored (on
        //     this session or in a prior commit — the <c>IdempotencyKey</c>
        //     index in <c>NotificationDocTypes</c>) makes this emission a no-op: no
        //     second row, no <c>StageAsync</c> call.
        // (U09 fix: `FirstAsync` throws on an empty sequence — i.e. on every
        //  first emission, which is the normal path. The intent (and the null
        //  check below) is "no row yet" → proceed. `FirstOrDefaultAsync`.)
        var existing = await session.Query<Notification>()
            .Where(n => n.IdempotencyKey == idempotencyKey)
            .OrderBy(n => n.Created)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (existing is not null)
            return existing;

        // (2) Resolve the recipient's <c>Profile.EmailLanguage</c> (ADR 0061)
        //     and the per-kind subject + body templates (C-M6·6) **before**
        //     storing the row — the <c>Notification.Subject</c> / <c>Body</c>
        //     fields are the localized display values (recipient's language)
        //     with the UGC snippet (sender's authored language, ADR 0018).
        //     The M4 <c>BuildLocalizedReminder</c> precedent: the service
        //     resolves the templates via <see cref="ITranslationProvider"/>
        //     and appends the UGC content.
        var profile = await _userInfo.GetProfileAsync(recipientId).ConfigureAwait(false);

        // (2a) ADR 0078 — sample-account suppression gate (production only):
        //      a recipient whose profile e-mail matches a code-owned sample
        //      address is a no-op (see <see cref="IsSampleAccountSuppressed"/>).
        if (IsSampleAccountSuppressed(profile))
            return null;   // ADR 0078 — sample account in production: suppress

        // (2) Compose the localized subject + body from the recipient's
        //     profile and the per-kind templates (ADR 0061 / C-M6·6) — see
        //     <see cref="ComposeContentAsync"/>.
        var (lang, subject, composedBody) = await ComposeContentAsync(profile, kind, body, ct).ConfigureAwait(false);

        // (3) The inbox row is stored **unconditionally** (D7 — the inbox is
        //     the durable record; the email is the best-effort nudge).
        var notification = new Notification
        {
            Id = Guid.NewGuid().ToString("N"),            // the codebase idiom (PostService / EventService — externally-assigned string key; Marten does not auto-generate string Ids)
            RecipientId = recipientId,
            Kind = kind,
            IdempotencyKey = idempotencyKey,
            SourceId = SourceIdFromKey(kind, idempotencyKey),
            Subject = subject,
            Body = composedBody,
            // The same-origin relative link to the item (stored as-is for the
            // inbox; the email below appends the instance BaseUrl to make it
            // absolute). `null` when the emitter didn't provide one.
            LinkPath = string.IsNullOrWhiteSpace(linkPath) ? null : linkPath,
            // ADR 0095 — the accept/decline action links (stored relative, same
            // shape as LinkPath; `null` when the kind isn't actionable). The
            // email below appends the instance BaseUrl to make them absolute.
            AcceptPath = string.IsNullOrWhiteSpace(acceptPath) ? null : acceptPath,
            DeclinePath = string.IsNullOrWhiteSpace(declinePath) ? null : declinePath,
            // G08 (GD3, ADR 0308): a caller that already redirected a managed
            // recipient's emission to a helper passes the managed account here
            // (the FD6 copy shape — the inbox renders it "for {name}"). Null
            // for every ordinary emission; the managed-recipient copy lane
            // below sets the same field on its own helper copies.
            // Stored verbatim: callers pass null (ordinary emissions) or a
            // real managed-account id (the G08 redirect) — never a blank.
            OnBehalfOfId = onBehalfOfId,
            Created = DateTimeOffset.UtcNow,
        };
        session.Store(notification);

        // (3b) ADR 0308 — FD6: the managed-account helper copy. When the
        //      recipient is a **managed account** (Profile.IsManaged = true),
        //      one row per **active helper** is also written into each helper's
        //      own inbox — same kind and link, OnBehalfOfId = the managed
        //      account, idempotency key suffixed :for:{helperId}. The helper's
        //      own email preferences and quiet hours apply to the copy (the
        //      helper is a real user — never overridden). An expired or
        //      revoked grant gets nothing (GetActiveHelpersAsync returns only
        //      live grants). Runs on the caller's session — the caller's one
        //      SaveChangesAsync commits the recipient's row, the copies, and
        //      their outbox rows atomically (the atomic-commit decision).
        await CopyForActiveHelpersAsync(
            profile, session, recipientId, kind, idempotencyKey,
            linkPath, acceptPath, declinePath, ct).ConfigureAwait(false);

        // (4)–(5) The email nudge decision + staging — the D7 email-kind
        //     gate, the M4 event-reminder hand-off, the M20 quiet-hours
        //     deferral, and the IMailerStage nudge itself (the view /
        //     accept / decline absolute links + the F17 bounce gate). The
        //     inbox row is already stored (D7); this phase either stages the
        //     email or defers / skips it and returns the same row — see
        //     <see cref="StageEmailNudgeAsync"/>.
        return await StageEmailNudgeAsync(
            session, recipientId, kind, idempotencyKey, subject, composedBody,
            lang, notification, profile, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// C10 (IMPROVE-CODE) — the email nudge phase of <see
    /// cref="EmitAsync"/> extracted along the (4)–(5) phase seam the method
    /// already comments. Takes the **stored** inbox row (D7 — it is the
    /// durable record, returned in every branch) and either stages the email
    /// via <see cref="IMailerStage"/> or defers / skips it, always returning
    /// the same <paramref name="notification"/>. Behaviour is unchanged: the
    /// D7 email-kind gate, the M4 <c>event.reminder</c> hand-off, the M20
    /// quiet-hours deferral, the view / accept / decline absolute links, and
    /// the F17 bounce gate all run in the same order with the same gates.
    /// </summary>
    private async Task<Notification> StageEmailNudgeAsync(
        IDocumentSession session,
        string recipientId,
        string kind,
        string idempotencyKey,
        string subject,
        string composedBody,
        string? lang,
        Notification notification,
        Profile? profile,
        CancellationToken ct)
    {
        // (4) The D7 email gate — resolved on the caller's session **before**
        //     deciding to stage: a non-null, non-empty <c>KindsEnabled</c>
        //     that omits <paramref name="kind"/> suppresses the email (F9);
        //     <c>null</c> / empty = all enabled (the lean-default).
        if (!await EmailEnabledForAsync(session, recipientId, kind, ct).ConfigureAwait(false))
            return notification;

        // (4a) The <c>event.reminder</c> kind's email is **M4's** — staged
        //      directly by <c>EventReminderService</c> with the frozen
        //      <c>remind:{eventId}:{userId}</c> key (ADR 0054, the M4 surface).
        //      M6's role for this kind is the inbox row only — the F4 pin:
        //      "the email is M4's; the inbox row is M6's". Staging here too
        //      would double-send: the two keys differ, so the outbox dedup
        //      can't catch the second (F10 — the idempotency-key contract).
        if (kind == NotificationKinds.EventReminder)
            return notification;

        // (M20 — the quiet-hours gate, D4) — consulted AFTER the inbox row is
        // stored (D7) and AFTER the D7 email-kind gate, BEFORE the email is
        // staged. A quiet recipient keeps the inbox row (D7) but the email is
        // DEFERRED, not dropped (D1): mark the row EmailDeferred and return —
        // no IMailerStage.StageAsync. A non-quiet recipient falls through to
        // the existing (5) email-nudge path unchanged (byte-identical to
        // pre-M20, C-M20·3). The gate is a pure function of (schedule,
        // instant, effective zone) — no authorization surface (C-M20·5), and
        // it never returns null / never skips the session.Store above
        // (C-M20·1 / ADR 0076 D7 — the inbox is always durable).
        if (await QuietNowForAsync(session, recipientId, now: DateTimeOffset.UtcNow, ct).ConfigureAwait(false))
        {
            notification.EmailDeferred = true;
            return notification;   // inbox row stored (D7); email held (D1)
        }

        // (5) The email nudge — the <see cref="IMailerStage"/> idempotency
        //     guarantee is the **sole** email-side dedup (D4). Staged on the
        //     caller's session — one caller <c>SaveChangesAsync</c> = the row
        //     + the outbox row + the envelope commit atomically (C3);
        //     <c>EmitAsync</c> does not commit (D5). A recipient without a
        //     known email is skipped (no address to deliver to — the M4
        //     precedent; the inbox row is the record, D5).
        if (profile is null || string.IsNullOrWhiteSpace(profile.Email))
            return notification;

        // (5d) ADR 0308 D1 — the managed-account mail guard. A managed
        //      account (Profile.IsManaged = true: no password, cannot sign in)
        //      is **never mailed** — the managed lane stages nothing for it
        //      elsewhere (no verification email, no outbox row; see
        //      IIdentityService.RegisterManagedAccountAsync and the sign-in
        //      guard's comments), and this nudge lane honours the same rule.
        //      The inbox row above is already stored (D7 — the durable record,
        //      written in every branch); only the StageAsync call is skipped.
        //      Ordered after the D7 email-kind gate, the M4 hand-off and the
        //      M20 quiet-hours deferral (a managed recipient with a quiet
        //      schedule still defers — the row shape is unchanged) and before
        //      the bounce/complaint suppression gate below (a suppressed
        //      managed address never reaches the SuppressedAddress read).
        if (profile.IsManaged)
            return notification;

        // (5a) The item link (the content/reply notification surface): when
        //      the emitter supplied a <c>LinkPath</c>, the email carries it
        //      as an **absolute** link (the instance <c>BaseUrl</c> + the
        //      same-origin relative path — the
        //      <see cref="Identity.VerificationOptions.BaseUrl"/> precedent,
        //      the M1 verification email builds its one-time link the same
        //      way). A short localized "view" prefix makes the link read
        //      naturally (the <c>notifications.view</c> key, the en floor
        //      "View" / de "Ansehen" / fr "Voir" / da "Se"). The link is
        //      appended **only to the email** — the stored <see
        //      cref="Notification.Body"/> stays the inbox's localized text +
        //      UGC snippet (the inbox renders the <c>LinkPath</c> as its own
        //      clickable link in the view). A kind with no <c>LinkPath</c>
        //      (the non-content lanes: reports, to-dos, group add/invite,
        //      account lanes) appends nothing.
        var emailBody = composedBody;
        if (!string.IsNullOrWhiteSpace(notification.LinkPath))
        {
            var viewPrefix = await _translator.GetAsync("notifications.view", lang).ConfigureAwait(false);
            emailBody += "\n\n" + viewPrefix + ": " + AbsoluteLink(_baseUrl, notification.LinkPath);
        }
        // (5b) ADR 0095 — the accept/decline action links (the group-invite
        //      lane): each is appended **only to the email** as an **absolute**
        //      link (instance BaseUrl + relative path, the same precedent as
        //      the view link above), each with its own localized label (the
        //      <c>notifications.accept</c> / <c>notifications.decline</c>
        //      keys, the <c>notifications.view</c> sibling pattern; the en
        //      floor "Accept" / "Decline"). The stored row's AcceptPath /
        //      DeclinePath stay relative — the inbox renders them as its own
        //      clickable buttons. Either may be absent.
        if (!string.IsNullOrWhiteSpace(notification.AcceptPath))
        {
            var acceptLabel = await _translator.GetAsync("notifications.accept", lang).ConfigureAwait(false);
            emailBody += "\n\n" + acceptLabel + ": " + AbsoluteLink(_baseUrl, notification.AcceptPath);
        }
        if (!string.IsNullOrWhiteSpace(notification.DeclinePath))
        {
            var declineLabel = await _translator.GetAsync("notifications.decline", lang).ConfigureAwait(false);
            emailBody += "\n\n" + declineLabel + ": " + AbsoluteLink(_baseUrl, notification.DeclinePath);
        }

        // (5c) F17 — bounce/complaint suppression gate (pin §2.1; additive,
        //      after the ADR 0078 sample-suppression gate, before the
        //      StageAsync call). Read-only lookup: is this recipient's
        //      e-mail on the SuppressedAddress list? If yes, skip the email
        //      — the inbox row is already stored (D7 — the inbox is the
        //      durable record; the email is the best-effort nudge). No new
        //      audit row (pin §2.3 — the gate is a pure read + return);
        //      no SaveChangesAsync here (the caller's own SaveChangesAsync
        //      commits the inbox row + its domain write).
        if (profile is not null && !string.IsNullOrWhiteSpace(profile.Email))
        {
            var suppressed = await session.LoadAsync<SuppressedAddress>(
                profile.Email.Trim().ToLowerInvariant(), ct).ConfigureAwait(false);
            if (suppressed is not null)
                return notification;   // F17 — suppressed recipient: inbox row stored, email skipped
        }

        // profile is non-null here by construction (a notification always has a
        // recipient profile); the `!` suppresses the compiler's nullable analysis
        // which cannot see the guard above (it was a scoped if, not a method-level
        // contract).
        await _mailer.StageAsync(session, idempotencyKey, profile!.Email!, subject, emailBody, ct).ConfigureAwait(false);
        return notification;
    }

    /// <summary>
    /// C10 (IMPROVE-CODE) — the content-composition phase of <see
    /// cref="EmitAsync"/> extracted along the (2) phase seam the method
    /// already comments: resolves the recipient's <c>Profile.EmailLanguage</c>
    /// (ADR 0061) and the per-kind subject + body templates (C-M6·6) and
    /// appends the UGC snippet (sender's authored language, ADR 0018). Pure
    /// <c>(lang,
    /// subject, body)</c> tuple. Behaviour is unchanged — the same two
    /// <see cref="ITranslationProvider"/> lookups and the same template +
    /// snippet composition the inline code performed.
    /// </summary>
    private async Task<(string? Lang, string Subject, string Body)> ComposeContentAsync(
        Profile? profile, string kind, string? body, CancellationToken ct)
    {
        var lang = profile?.EmailLanguage;                    // the ADR 0061 per-recipient resolution input
        var subject = await _translator.GetAsync($"notification.{kind}.subject", lang).ConfigureAwait(false);
        var bodyTemplate = await _translator.GetAsync($"notification.{kind}.body", lang).ConfigureAwait(false);
        var composedBody = string.IsNullOrWhiteSpace(body)
            ? bodyTemplate
            : bodyTemplate + " " + body;                      // localized template + UGC snippet (sender's language, ADR 0018)
        return (lang, subject, composedBody);
    }

    /// <summary>
    /// The managed-account helper copy (ADR 0308 — FD6): when the recipient is
    /// a **managed account** (<c>Profile.IsManaged</c> = true), one row per
    /// **active helper** is also written into each helper's own inbox — same
    /// kind and link, with the additive
    /// <see cref="Notification.OnBehalfOfId"/> = the managed account and the
    /// idempotency key suffixed <c>:for:{helperId}</c> (the per-helper dedup
    /// anchor — a re-emission of the same logical event is a no-op per
    /// helper). The helper is a real user with real preferences: its own
    /// email-kind gate and quiet-hours deferral apply to the copy (the
    /// <see cref="StageEmailNudgeAsync"/> phase, unchanged — never
    /// overridden). An expired or revoked grant gets nothing (the grant-read
    /// shape: <see cref="IUserInfoService.GetActiveHelpersAsync"/> returns
    /// only live, unexpired, unrevoked grants). The managed gate lives here
    /// (not in <see cref="EmitAsync"/>) so the emit lane's cyclomatic
    /// complexity is unchanged — a null <paramref name="profile"/> or a
    /// non-managed recipient short-circuits with no copy.
    /// </summary>
    private async Task CopyForActiveHelpersAsync(
        Profile? recipientProfile,
        IDocumentSession session,
        string recipientId,
        string kind,
        string idempotencyKey,
        string? linkPath,
        string? acceptPath,
        string? declinePath,
        CancellationToken ct)
    {
        if (recipientProfile is not { IsManaged: true })
            return;   // not a managed account — no copy (the ordinary lane)

        var helpers = await _userInfo.GetActiveHelpersAsync(recipientId).ConfigureAwait(false);
        if (helpers.Count == 0)
            return;   // managed but no live grant — nothing to copy

        foreach (var helperId in helpers)
        {
            if (string.IsNullOrWhiteSpace(helperId))
                continue;

            // Per-helper dedup (D4 — the same-key re-emission is a no-op): a
            // row with the :for:{helperId}-suffixed key already stored makes
            // this helper's copy a no-op, exactly as EmitAsync dedups the
            // managed recipient's own row.
            var helperKey = idempotencyKey + ":for:" + helperId;
            var existing = await session.Query<Notification>()
                .Where(n => n.IdempotencyKey == helperKey)
                .OrderBy(n => n.Created)
                .FirstOrDefaultAsync(ct).ConfigureAwait(false);
            if (existing is not null)
                continue;

            // The helper's own profile drives the composition: its language
            // resolves the templates (ADR 0061 — the same ComposeContentAsync
            // lane the recipient's row went through), and its email + quiet
            // hours are honoured by StageEmailNudgeAsync on the copy (the
            // helper is a real user — never overridden).
            var helperProfile = await _userInfo.GetProfileAsync(helperId).ConfigureAwait(false);
            var (lang, subject, composedBody) = await ComposeContentAsync(helperProfile, kind, null, ct).ConfigureAwait(false);

            var copy = new Notification
            {
                Id = Guid.NewGuid().ToString("N"),            // the codebase idiom (externally-assigned string key)
                RecipientId = helperId,
                Kind = kind,
                IdempotencyKey = helperKey,
                SourceId = SourceIdFromKey(kind, helperKey),
                Subject = subject,
                Body = composedBody,
                LinkPath = string.IsNullOrWhiteSpace(linkPath) ? null : linkPath,
                AcceptPath = string.IsNullOrWhiteSpace(acceptPath) ? null : acceptPath,
                DeclinePath = string.IsNullOrWhiteSpace(declinePath) ? null : declinePath,
                OnBehalfOfId = recipientId,                   // the managed account the copy is "for" (ADR 0308 — FD6)
                Created = DateTimeOffset.UtcNow,
            };
            session.Store(copy);

            // The helper's own email preferences + quiet hours apply (the
            // helper is a real user with real prefs — never overridden):
            // stage the nudge through the same lane, on the same session, so
            // the caller's one SaveChangesAsync commits the row + the outbox
            // row atomically (the atomic-commit decision).
            await StageEmailNudgeAsync(
                session, helperId, kind, helperKey, subject, composedBody,
                lang, copy, helperProfile, ct).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// C10 (IMPROVE-CODE) — the argument-guard phase of <see cref="EmitAsync"/>
    /// extracted along the method's leading guard seam. Throws the same
    /// <see cref="ArgumentException"/>s (same messages / parameter names) the
    /// inline guards produced; <c>null</c> <paramref name="session"/> is
    /// still refused by <see cref="ArgumentNullException.ThrowIfNull"/>.
    /// Behaviour is unchanged.
    /// </summary>
    private static void ValidateEmitArguments(
        IDocumentSession session, string recipientId, string kind, string idempotencyKey)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (string.IsNullOrWhiteSpace(recipientId)) throw new ArgumentException("A recipient id is required.", nameof(recipientId));
        if (string.IsNullOrWhiteSpace(kind)) throw new ArgumentException("A kind is required.", nameof(kind));
        if (string.IsNullOrWhiteSpace(idempotencyKey)) throw new ArgumentException("An idempotency key is required.", nameof(idempotencyKey));
    }

    /// <summary>
    /// C10 (IMPROVE-CODE) — the ADR 0078 sample-account suppression gate
    /// extracted along the (2a) phase seam of <see cref="EmitAsync"/>. The
    /// host binds <c>SuppressForSampleAccountsInProduction</c> to
    /// !IsDevelopment(); a recipient whose profile e-mail matches a code-owned
    /// sample address (<see cref="SampleDataSeeder.SampleAccountEmails"/>) is a
    /// no-op (no inbox row, no email, no translation lookup). Pure read — the
    /// caller's transaction is unaffected. Behaviour is unchanged.
    /// </summary>
    private bool IsSampleAccountSuppressed(Profile? profile)
    {
        if (!_suppressSampleAccounts || profile is null || string.IsNullOrWhiteSpace(profile.Email))
            return false;
        return SampleDataSeeder.SampleAccountEmails.Contains(profile.Email.Trim());
    }

    /// <summary>
    /// The inbox read (D8): the most recent <see cref="InboxCap"/> (50)
    /// rows for the recipient, newest-first (<c>Created</c> descending).
    /// **No pagination, no per-kind filter in M6** (D8). A personal read —
    /// no <c>IAuthorizationService</c> call, no audit row (D3, F11).
    /// </summary>
    public async Task<IReadOnlyList<Notification>> ListInboxAsync(
        string recipientId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(recipientId)) throw new ArgumentException("A recipient id is required.", nameof(recipientId));

        await using var session = _store.QuerySession();
        return await session.Query<Notification>()
            .Where(n => n.RecipientId == recipientId)
            .OrderByDescending(n => n.Created)
            .Take(InboxCap)
            .ToListAsync(ct).ConfigureAwait(false);
    }

    /// <summary>
    /// The unread count (D8): the number of the recipient's rows with
    /// <c>ReadAt</c> null. A personal read — no audit row (D3, F11).
    /// </summary>
    public async Task<int> CountUnreadAsync(string recipientId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(recipientId)) throw new ArgumentException("A recipient id is required.", nameof(recipientId));

        await using var session = _store.QuerySession();
        return await session.Query<Notification>()
            .Where(n => n.RecipientId == recipientId && n.ReadAt == null)
            .CountAsync(ct).ConfigureAwait(false);
    }

    /// <summary>
    /// The "mark all read" state lane (D8): sets <c>ReadAt = now</c> on
    /// **all** the recipient's unread rows (one load + one store + one
    /// <c>SaveChangesAsync</c> — the codebase's universal write idiom;
    /// Marten 9.31's <c>IDocumentSession</c> exposes no expression-based
    /// bulk <c>Update</c>, so the "one update" is a single session commit
    /// over the matched set, not a per-row round-trip loop). A state lane,
    /// not a read — no audit row (D3).
    /// </summary>
    public async Task MarkAllReadAsync(string recipientId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(recipientId)) throw new ArgumentException("A recipient id is required.", nameof(recipientId));

        await using var session = _store.OpenSession(new Marten.Services.SessionOptions());
        var unread = await session.Query<Notification>()
            .Where(n => n.RecipientId == recipientId && n.ReadAt == null)
            .ToListAsync(ct).ConfigureAwait(false);
        if (unread.Count == 0)
            return;                                              // nothing to mark — a no-op (no round-trip, no commit)
        var now = DateTimeOffset.UtcNow;
        foreach (var n in unread)
            n.ReadAt = now;
        session.Store(unread.ToArray());
        await session.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <summary>
    /// The single-row "mark read" state lane (ADR 0096): sets
    /// <c>ReadAt = now</c> on the **one** notification the recipient owns.
    /// A **personal** lane — the row is loaded and gated on
    /// <see cref="Notification.RecipientId"/> (D3 — the recipient id *is*
    /// the whole access story; a row the recipient does not own is a
    /// <see cref="KeyNotFoundException"/>, never a cross-recipient write).
    /// A state lane, not a read — no audit row (D3, F11).
    /// </summary>
    public async Task MarkReadAsync(
        string recipientId,
        string notificationId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(recipientId)) throw new ArgumentException("A recipient id is required.", nameof(recipientId));
        if (string.IsNullOrWhiteSpace(notificationId)) throw new ArgumentException("A notification id is required.", nameof(notificationId));

        await using var session = _store.OpenSession(new Marten.Services.SessionOptions());
        var row = await session.LoadAsync<Notification>(notificationId, ct).ConfigureAwait(false);
        if (row is null || row.RecipientId != recipientId)
            throw new KeyNotFoundException("The notification is not owned by this recipient.");
        row.ReadAt = DateTimeOffset.UtcNow;
        session.Store(row);
        await session.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <summary>
    /// The single-row "mark unread" state lane (ADR 0096): clears
    /// <c>ReadAt</c> (back to <c>null</c> = unread) on the **one**
    /// notification the recipient owns. Same **personal** gate as
    /// <see cref="MarkReadAsync"/> — a row the recipient does not own is a
    /// <see cref="KeyNotFoundException"/>, never a cross-recipient write.
    /// A state lane, not a read — no audit row (D3, F11).
    /// </summary>
    public async Task MarkUnreadAsync(
        string recipientId,
        string notificationId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(recipientId)) throw new ArgumentException("A recipient id is required.", nameof(recipientId));
        if (string.IsNullOrWhiteSpace(notificationId)) throw new ArgumentException("A notification id is required.", nameof(notificationId));

        await using var session = _store.OpenSession(new Marten.Services.SessionOptions());
        var row = await session.LoadAsync<Notification>(notificationId, ct).ConfigureAwait(false);
        if (row is null || row.RecipientId != recipientId)
            throw new KeyNotFoundException("The notification is not owned by this recipient.");
        row.ReadAt = null;
        session.Store(row);
        await session.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <summary>
    /// The preference read (D9): the recipient's
    /// <see cref="NotificationPreference"/>; returns a **default** instance
    /// (<c>KindsEnabled = null</c> = all enabled) when none exists — the
    /// lean-default, never a <see cref="KeyNotFoundException"/>. A personal
    /// read — no audit row (D3).
    /// </summary>
    public async Task<NotificationPreference> GetPreferencesAsync(
        string recipientId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(recipientId)) throw new ArgumentException("A recipient id is required.", nameof(recipientId));

        await using var session = _store.QuerySession();
        return await session.LoadAsync<NotificationPreference>(recipientId, ct).ConfigureAwait(false)
            ?? new NotificationPreference { RecipientId = recipientId };
    }

    /// <summary>
    /// The preference write lane (D9): upserts the recipient's
    /// <see cref="NotificationPreference"/> with <paramref name="kindsEnabled"/>
    /// (the subset of the <see cref="NotificationKinds.Known"/> closed set the
    /// resident has enabled; <c>null</c> / empty = all enabled — the
    /// lean-default) and sets <c>Updated = now</c>. A state lane — no audit
    /// row (D3).
    /// </summary>
    public async Task SetPreferencesAsync(
        string recipientId,
        IReadOnlyList<string>? kindsEnabled,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(recipientId)) throw new ArgumentException("A recipient id is required.", nameof(recipientId));

        await using var session = _store.OpenSession(new Marten.Services.SessionOptions());
        var existing = await session.LoadAsync<NotificationPreference>(recipientId, ct).ConfigureAwait(false);
        var preference = existing ?? new NotificationPreference { RecipientId = recipientId };
        preference.KindsEnabled = kindsEnabled;
        preference.Updated = DateTimeOffset.UtcNow;
        session.Store(preference);
        await session.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    // --- M20 (ADR 0121) — the per-resident quiet schedule (D2) ─────────
    // The <see cref="SetProfileTimezoneAsync"/> single-write-lane shape:
    // owner scope, **no** AccessAudit row (the ADR 0019 personal-preference
    // lane, C-M20·7). The Web boundary (U06) owns the owner check (the
    // signed-in subject must equal recipientId); these seams do **not**
    // re-check User.

    /// <summary>
    /// M20 (ADR 0121, D2) — the quiet-schedule READ (owner-scope, no audit row
    /// — the <c>SetProfileTimezoneAsync</c> personal-preference shape, ADR
    /// 0019). Returns the recipient's schedule, or <c>null</c> = "never quiet"
    /// (the floor, C-M20·3). The Web boundary owns the owner check (the
    /// signed-in subject must equal <paramref name="recipientId"/>); this seam
    /// does not re-check <c>User</c>.
    /// </summary>
    public async Task<NotificationQuietSchedule?> GetQuietScheduleAsync(
        string recipientId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(recipientId)) throw new ArgumentException("A recipient id is required.", nameof(recipientId));

        await using var session = _store.QuerySession();
        return await session.LoadAsync<NotificationQuietSchedule>(recipientId, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// M20 (ADR 0121, D2) — the quiet-schedule WRITE (owner-scope, **no** audit
    /// row — a personal preference, C-M20·7 / ADR 0019). Store-or-update the
    /// recipient's schedule; a <c>null</c> <paramref name="schedule"/> clears
    /// it (the recipient's schedule is deleted = "never quiet", the floor). The
    /// Web boundary owns the owner check; this seam does not re-check
    /// <c>User</c> and appends **no** <c>AccessAudit</c> row (the
    /// <c>SetProfileTimezoneAsync</c> shape — C-M20·7). Stamps <c>Updated</c>
    /// on a real write.
    /// </summary>
    public async Task SetQuietScheduleAsync(
        string recipientId, NotificationQuietSchedule? schedule, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(recipientId)) throw new ArgumentException("A recipient id is required.", nameof(recipientId));

        await using var session = _store.OpenSession(new Marten.Services.SessionOptions());
        if (schedule is null)
        {
            // Clear = never quiet (the floor): delete the recipient's row, if
            // any. A delete is the record of "the resident cleared their
            // schedule" — the read seam returns null (C-M20·3). (The synchronous
            // <c>session.Delete&lt;T&gt;(id)</c> lane — the
            // <c>AuditPurgeService</c> / <c>LocalizationService</c> precedent —
            // the <c>SaveChangesAsync</c> below commits it.)
            session.Delete<NotificationQuietSchedule>(recipientId);
        }
        else
        {
            schedule.RecipientId = recipientId;    // pin the identity (the Web layer owns the owner check, C-M20·7)
            schedule.Updated = DateTimeOffset.UtcNow;
            session.Store(schedule);
        }
        await session.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    // --- ADR 0084 — per-target subscription lanes (the §6.1
    //     NotificationSubscription shape; the same personal-read / no-audit
    //     convention as the NotificationPreference lanes, D3 / F11) ──────

    /// <summary>
    /// ADR 0084 — the subscription read (the settings page's list): the
    /// recipient's <see cref="NotificationSubscription"/> rows, in
    /// (Kind, TargetId) order (the stable display order). A personal read
    /// — no audit row (D3).
    /// </summary>
    public async Task<IReadOnlyList<NotificationSubscription>> GetSubscriptionsAsync(
        string recipientId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(recipientId)) throw new ArgumentException("A recipient id is required.", nameof(recipientId));
        await using var session = _store.QuerySession();
        return await session.Query<NotificationSubscription>()
            .Where(s => s.RecipientId == recipientId)
            .OrderBy(s => s.Kind).ThenBy(s => s.TargetId)
            .ToListAsync(ct).ConfigureAwait(false);
    }

    /// <summary>
    /// ADR 0084 — the subscription write lane (upsert on the
    /// (RecipientId, Kind, TargetId) business key): stores the recipient's
    /// explicit <paramref name="enabled"/> choice for the named (kind, target)
    /// and sets <c>Updated = now</c>. The row is **never deleted** — an
    /// opt-in toggle-off stores an <c>Enabled = false</c> row (the gate
    /// consults the row's value, not its presence, so the row is the record
    /// of the resident's last explicit choice — the same convention as the
    /// <see cref="SetPreferencesAsync"/> lane, which stores the whole
    /// preference rather than deleting it on an opt-out). A state lane — no
    /// audit row (D3).
    /// </summary>
    public async Task SetSubscriptionAsync(
        string recipientId,
        string kind,
        string targetId,
        bool enabled,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(recipientId)) throw new ArgumentException("A recipient id is required.", nameof(recipientId));
        if (string.IsNullOrWhiteSpace(kind)) throw new ArgumentException("A kind is required.", nameof(kind));
        if (string.IsNullOrWhiteSpace(targetId)) throw new ArgumentException("A target id is required.", nameof(targetId));

        await using var session = _store.OpenSession(new Marten.Services.SessionOptions());
        var existing = await session.Query<NotificationSubscription>()
            .Where(s => s.RecipientId == recipientId && s.Kind == kind && s.TargetId == targetId)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        var sub = existing ?? new NotificationSubscription
        {
            Id = Guid.NewGuid().ToString("N"),
            RecipientId = recipientId,
            Kind = kind,
            TargetId = targetId,
        };
        sub.Enabled = enabled;
        sub.Updated = DateTimeOffset.UtcNow;
        session.Store(sub);
        await session.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <summary>
    /// ADR 0084 — the per-target subscription gate, on the caller's session
    /// (the <see cref="EmailEnabledForAsync"/> / preference-gate pattern, but
    /// resolved per-(recipient, kind, target) rather than per-(recipient,
    /// kind)). Resolves the recipient's effective choice for the named (kind,
    /// target) by combining the stored
    /// <see cref="NotificationSubscription"/> row (if any) with the kind's
    /// default from <see cref="NotificationKinds.OptInKinds"/>:
    /// <list type="bullet">
    /// <item>an **opt-IN** kind (in <see cref="NotificationKinds.OptInKinds"/>)
    ///   defaults to <b>disabled</b> — an absent row is treated as
    ///   <c>false</c>, a stored row's <c>Enabled</c> value is returned
    ///   verbatim.</item>
    /// <item>an **opt-OUT** kind (not in <see cref="NotificationKinds.OptInKinds"/>)
    ///   defaults to <b>enabled</b> — an absent row is treated as
    ///   <c>true</c>, a stored row's <c>Enabled</c> value is returned
    ///   verbatim (an <c>Enabled = false</c> row disables).</item>
    /// </list>
    /// **Personal read, no audit row** (D3 / F11 carried): the
    /// <c>RecipientId</c> is the whole access story. A pure read — no write,
    /// no commit (the caller's transaction is unaffected).
    /// </summary>
    public async Task<bool> IsSubscriptionEnabledForAsync(
        IDocumentSession session,
        string recipientId,
        string kind,
        string targetId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (string.IsNullOrWhiteSpace(recipientId)) throw new ArgumentException("A recipient id is required.", nameof(recipientId));
        if (string.IsNullOrWhiteSpace(kind)) throw new ArgumentException("A kind is required.", nameof(kind));
        if (string.IsNullOrWhiteSpace(targetId)) throw new ArgumentException("A target id is required.", nameof(targetId));

        var row = await session.Query<NotificationSubscription>()
            .Where(s => s.RecipientId == recipientId && s.Kind == kind && s.TargetId == targetId)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (row is not null)
            return row.Enabled;

        // No row stored — fall back to the kind's default (the
        // <see cref="NotificationKinds.OptInKinds"/> table: opt-IN kinds
        // default to disabled, everything else defaults to enabled — the
        // ADR 0084 "fresh install behaves exactly like before" pin).
        return !NotificationKinds.OptInKinds.Contains(kind, StringComparer.Ordinal);
    }

    // --- Internals ------------------------------------------------------------

    /// <summary>
    /// M20 (ADR 0121, D4) — the quiet-gate resolution: (1) load the recipient's
    /// <see cref="NotificationQuietSchedule"/> (the D2 read seam, on the
    /// caller's session), (2) resolve the ADR 0019 effective zone
    /// (<see cref="IUserInfoService"/> profile <c>TimeZone</c> override →
    /// <see cref="ILocalizationService.GetDefaultTimezoneAsync()"/> platform
    /// default → <see cref="TimeZoneInfo.Utc"/> floor), and (3) call the pure
    /// <see cref="QuietScheduleEvaluator.IsQuietNow"/> (D3). <paramref
    /// name="now"/> is the emit instant (the caller passes
    /// <see cref="DateTimeOffset.UtcNow"/>; a test may pin a different
    /// instant). A missing schedule / a disabled schedule → <c>false</c>
    /// (never quiet, C-M20·3). A zone-resolution failure (blank / unknown
    /// id) degrades to the UTC floor — **never throws into the caller's
    /// transaction** (the safe default is "evaluate against UTC", never
    /// "fail the emit").
    /// </summary>
    private async Task<bool> QuietNowForAsync(
        IDocumentSession session, string recipientId, DateTimeOffset now, CancellationToken ct)
    {
        // (1) The schedule — the floor: no row, or the master off → never
        //     quiet (C-M20·3). Loaded on the caller's session (a pure read —
        //     no commit, the caller's transaction is unaffected).
        var schedule = await session.LoadAsync<NotificationQuietSchedule>(recipientId, ct).ConfigureAwait(false);
        if (schedule is null || !schedule.Enabled)
            return false;

        // (2) The ADR 0019 effective-zone chain (the EventReminderService
        //     "recipient's Profile is the actor" shape + the platform default
        //     read): Profile.TimeZone override → GetDefaultTimezoneAsync →
        //     UTC floor. Each blank / unknown id falls through to the next;
        //     the UTC floor guarantees a concrete zone (never a throw).
        var profile = await _userInfo.GetProfileAsync(recipientId).ConfigureAwait(false);
        var zoneId = profile?.TimeZone;
        if (string.IsNullOrWhiteSpace(zoneId) && _localization is not null)
            zoneId = await _localization.GetDefaultTimezoneAsync().ConfigureAwait(false);
        var zone = TryResolveZone(zoneId) ?? TimeZoneInfo.Utc;

        // (3) The pure evaluator (D3) — the verdict is a function of
        //     (schedule, instant, zone) only (C-M20·2 / C-M20·5).
        return QuietScheduleEvaluator.IsQuietNow(schedule, now, zone);
    }

    /// <summary>
    /// An IANA zone id → a <see cref="TimeZoneInfo"/>, or <c>null</c> when the
    /// id is blank / not present on the OS (the
    /// <see cref="Events.EventReminderService"/> "TryResolveZone fall through"
    /// rule — never a throw). The UTC floor is the caller's responsibility.
    /// </summary>
    private static TimeZoneInfo? TryResolveZone(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return null;
        try
        {
            return System.TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// The D7 gate, on the caller's session: <c>true</c> when the recipient's
    /// <see cref="NotificationPreference"/> is absent, or <c>KindsEnabled</c>
    /// is <c>null</c> / empty (the lean-default — all enabled), or the list
    /// contains <paramref name="kind"/>.
    /// </summary>
    private static async Task<bool> EmailEnabledForAsync(IDocumentSession session, string recipientId, string kind, CancellationToken ct)
    {
        var preference = await session.LoadAsync<NotificationPreference>(recipientId, ct).ConfigureAwait(false);
        var kinds = preference?.KindsEnabled;
        return kinds is null || kinds.Count == 0 || kinds.Contains(kind, StringComparer.Ordinal);
    }

    /// <summary>
    /// The <see cref="Notification.SourceId"/> for the row (display/debug,
    /// never a gate — D4): the stable source id trailing the
    /// <c>notification:{kind}:</c> prefix (the §6.3 table —
    /// <c>notification:post.reply:{replyId}</c> → <c>{replyId}</c>).
    /// </summary>
    private static string? SourceIdFromKey(string kind, string idempotencyKey)
    {
        var prefix = $"notification:{kind}:";
        if (!idempotencyKey.StartsWith(prefix, StringComparison.Ordinal))
            return null;                                       // a non-conforming key (the emitter's responsibility, D4) — no derivable source id
        var source = idempotencyKey[prefix.Length..].TrimEnd();
        return string.IsNullOrEmpty(source) ? null : source;
    }
}
