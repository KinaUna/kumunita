using Kumunita.Core.UserInfo;

namespace Kumunita.Core.Identity;

/// <summary>
/// The IdentityModule's public surface — ADR 0006 §A (frozen; changes are breaking).
/// <para>
/// Only the IdentityModule knows the identity source (ASP.NET Core Identity,
/// <c>identity</c> schema; cookie claims now, the later OIDC <c>sub</c> swap is mechanical
/// and confined to this module) and only it issues <see cref="ThinPrincipal"/>.
/// </para>
/// <para>
/// **M1 lifecycle methods** (the ADR 0006-E *compatible* lane — added to the owning
/// module's public surface, named here): the M1 design's identity lifecycle
/// (signup, the verification token + admin manual-verify valve, the seed-admin setup
/// token) reaches the module through these. Each such action appends its own
/// <see cref="Authorization.AccessAudit"/> admin-action row (<c>via: Admin</c> /
/// <c>via: BreakGlass</c>) in the same commit as its own writes.
/// </para>
/// </summary>
public interface IIdentityService
{
    /// <summary>The thin principal for the current request, or null when unauthenticated
    /// (built from <see cref="IClaimsSource.Current"/>'s claim set — the claim shape is
    /// the whole principal).</summary>
    Task<ThinPrincipal?> GetCurrentAsync();

    /// <summary>The principal for a given subject, or null (identity lookup for decisions
    /// made on someone else's behalf — e.g. resolving a moderator's scope).</summary>
    Task<ThinPrincipal?> GetBySubjectAsync(string subjectId);

    // ── M1 lifecycle (ADR 0006-E compatible lane) ──────────────────────────────────────

    /// <summary>
    /// Signup (OPS §2/§7, the design's "the first resident touch"): create an
    /// *unverified* account, bootstrap its <see cref="Profile"/>, create a fresh
    /// <see cref="IdentityToken"/> (kind
    /// <see cref="IdentityToken.KindVerify"/>, idempotency <c>verify:{userId}:1</c>), and
    /// stage the one verification email (<see cref="OutboxEmail"/>) — the only world seam,
    /// the single-send designed handoff. The account cannot sign in until verified.
    /// </summary>
    Task<ThinPrincipal> RegisterAsync(string displayName, string email, string password);

    /// <summary>
    /// <b>Session kill-all</b> (F5, AUTH-04): rotate the account's security stamp so that
    /// every live session (and any pending two-factor sign-in) that predates this
    /// rotation is rejected by the per-request revocation gate on its next request.
    /// This is the Core write seam the <c>/settings/security/sessions/kill-all</c>
    /// surface (F5.U3, the F3 <c>SecuritySettingsController</c> shape) calls — Core stays
    /// HTTP-free (ADR 0006). The rotation reuses the existing
    /// <see cref="Microsoft.AspNetCore.Identity.UserManager{TUser}.UpdateSecurityStampAsync"/>
    /// seam (the same one <c>ChangePasswordAsync</c> already calls at the
    /// password-change lane) so there is exactly one stamp-rotation path in Core; the
    /// gate that makes the rotation operative lives in the Web (F5.U2's
    /// <c>RevocationStampMiddleware</c>), which is the repo's actual invalidation idiom
    /// (ADR 0006-B "fat authorization, per request"; the <c>SecurityStampValidator</c>
    /// is intentionally neutered by the 14-day <c>ValidationInterval</c>, see
    /// <c>Program.cs</c> and <c>PrivilegedStampMiddleware</c>).
    /// </summary>
    Task KillAllSessionsAsync(string subjectId);

    /// <summary>
    /// ADR 0146 — <b>child-account formation</b> (the GU add-a-child lane): create an
    /// *unverified* account **with no password**, bootstrap its <see cref="Profile"/>,
    /// create a fresh <see cref="IdentityToken"/> (kind <see cref="IdentityToken.KindVerify"/>,
    /// idempotency <c>verify:{userId}:1</c>), and stage a verification email that tells the
    /// <b>child</b> to set <b>their own</b> password when they click the link (the
    /// <see cref="email.verify_child_body"/> body). The guardian never holds the child's
    /// credential — supervision rides the <c>GuardianLink</c>, not the password (ADR 0028
    /// "the parent does not need the child's credentials to supervise"). The account
    /// cannot sign in until the child activates it via
    /// <see cref="VerifyAndSetPasswordAsync"/>. ADR 0006-E compatible ADD (the
    /// <c>RegisterAsync</c> shape, minus the credential).
    /// </summary>
    Task<ThinPrincipal> RegisterChildAccountAsync(string displayName, string email);

    /// <summary>
    /// IMPROVE-SOCIETY managed-account lane (ADR 0308 D1) — <b>managed-account
    /// formation</b>: create a **managed account** for a resident who has no (usable)
    /// email of their own. The account is an Identity user with **no password** (it
    /// cannot sign in — an explicit guard in the sign-in lane refuses an
    /// <see cref="UserInfo.Profile.IsManaged"/> account), is <b>never mailed</b> (no
    /// verification email, no outbox row, no GlobalAdmin notify — the managed lane
    /// stages nothing), and carries <see cref="UserInfo.Profile.IsManaged"/> =
    /// <c>true</c> on its <see cref="Profile"/>. The person is an **author** (the ADR
    /// 0028 cardinal rule) acted for through a scoped <c>DelegationGrant</c> (the grant
    /// seam is out of scope here). Identity's unique-email constraint
    /// (<c>RequireUniqueEmail</c>, Program.cs) is satisfied with a synthetic
    /// <c>managed+{id}@kumunita.invalid</c> address (the RFC 2606 <c>.invalid</c> TLD
    /// can never resolve, and the mailer never stages for it by construction) rather
    /// than relaxing the validator — the plan's open question, resolved per the
    /// don't-pause rule; see the <c>// TODO ❓</c> note on the impl for the SEC review.
    /// <paramref name="createdById"/> is the acting actor's subject id (the creation
    /// lane's authority — the approval lane passes the approving GlobalAdmin, the
    /// guardian lane passes the guardian); recorded on the audit row (<c>via:
    /// Admin</c>). Additive (the <see cref="RegisterChildAccountAsync"/> shape, minus
    /// the credential and the verification email).
    /// </summary>
    Task<ThinPrincipal> RegisterManagedAccountAsync(string displayName, string createdById);

    /// <summary>
    /// IMPROVE-SOCIETY managed-account lane (ADR 0308 D8) — the **upgrade in
    /// place** lane: attach the managed person's own email to a managed account
    /// so it can become a standard resident. The caller gate (the managed
    /// account's guardian / a GlobalAdmin — ADR 0003 roles) is enforced here:
    /// the lane refuses anyone else with <see cref="UnauthorizedAccessException"/>.
    /// <para>
    /// Attaching stages the **standard** verification machinery (the same
    /// <c>KindVerify</c> token + <see cref="OutboxEmail"/> row the signup lane
    /// stages — no new verification channel): the account is still managed and
    /// still cannot sign in until the link is redeemed. The upgrade completes
    /// **on verify**, not on attach (the verify lanes complete it: same subject
    /// id, history preserved — ADR 0308 D8's "same id and history" contract,
    /// no delete-and-recreate): <c>Profile.IsManaged</c> flips to <c>false</c>
    /// and <b>every grant owned by the account is revoked</b> (the helpers no
    /// longer need a grant — the account is now a resident themself), each
    /// revocation audited through the grant seam. Past "· via" labels stay —
    /// they are history, not a defect.
    /// </para>
    /// <para>
    /// The attach step writes one <c>managed-account.upgrade</c> audit row (via:
    /// Guardian when the actor is the child's guardian, otherwise Admin) in the
    /// same Marten commit as the token + the staged mail (invariant C-3). The
    /// attach is idempotent per account: a second attach replaces the staged
    /// address and mints a fresh verify attempt (the
    /// <see cref="ResendVerificationEmailAsync"/> attempt shape).
    /// </para>
    /// </summary>
    /// <param name="managedId">The managed account's subject id (the account being upgraded — it must carry <see cref="UserInfo.Profile.IsManaged"/> = <c>true</c>).</param>
    /// <param name="email">The managed person's own email (the standard verification lane validates it: disposable domains and duplicate accounts are refused the same way the signup lane refuses them).</param>
    /// <param name="actorId">The acting actor's subject id — the managed account's guardian or a GlobalAdmin (the lane's caller gate).</param>
    /// <exception cref="ArgumentException">A required argument is blank.</exception>
    /// <exception cref="DisallowedEmailDomainException">The email's domain is on the instance's disposable blocklist (the signup lane's posture).</exception>
    /// <exception cref="UnauthorizedAccessException">The actor is neither the managed account's guardian nor a GlobalAdmin (the caller gate — the lane refuses anyone else).</exception>
    /// <exception cref="InvalidOperationException">The target is not a managed account, or its email is already held by another account.</exception>
    Task AttachEmailAsync(string managedId, string email, string actorId);

    /// <summary>
    /// Resend signup verification for an existing *unverified* account (the resident
    /// retries signup and gets the "account already exists" error — their email was
    /// lost or never arrived): mints a fresh <see cref="IdentityToken"/> (kind
    /// <see cref="IdentityToken.KindVerify"/>, idempotency <c>verify:{userId}:{attempt}</c>)
    /// and stages a new verification email (<see cref="OutboxEmail"/>) in one commit;
    /// prior attempts stay valid until their own expiry (VerificationOptions §6.2).
    /// Bound by <see cref="VerificationOptions.MaxVerifyAttempts"/> — a resident who
    /// exhausts the attempts gets a result directing them to the admin manual-verify
    /// valve, not an exception. A <c>false</c> result always carries a
    /// user-presentable <see cref="ResendVerificationResult.Reason"/>.
    /// </summary>
    Task<ResendVerificationResult> ResendVerificationEmailAsync(string email);

    /// <summary>
    /// GA (ADR 0038): resolve an email to a subject id (the assign
    /// form's one external identifier). A read — no audit row, no
    /// mutation. Returns the subject id, or null if the email has no
    /// account (the Web's user-presentable error surface — the ADR
    /// 0008 "a non-guardian learns nothing" shape: a null return, not
    /// an exception that names the email). ADR 0006-E compatible
    /// ADD — the M1 lifecycle ADD precedent (the
    /// <c>ResendVerificationEmailAsync</c> shape, a read over
    /// <c>userManager.FindByEmailAsync</c>).
    /// </summary>
    Task<string?> FindSubjectByEmailAsync(string email);

    /// <summary>
    /// C3-05 (ADR 0295) — load a single <see cref="IdentityToken"/> row by its
    /// primary key (the Web verify-link lane's read, moved off the
    /// <c>AccountController</c>'s own Marten session so the controller retires
    /// its store seam). Returns <c>null</c> when no such row exists. A pure read
    /// — the caller owns the usability decision (<see cref="IdentityToken
    /// .Kind"/> + <see cref="IdentityToken.IsUsableAt"/>), which is the Web's
    /// presentable-error concern, not the module's. ADR 0006-E compatible ADD
    /// (the <c>VerifyWithTokenAsync</c> lane already loads <c>IdentityToken</c>
    /// rows; this exposes the by-id read the verify link needs).
    /// </summary>
    Task<IdentityToken?> LoadVerifyTokenAsync(string tokenId);

    /// <summary>
    /// Consume a verification link (the resident clicked the link — the handoff ends
    /// on-platform): set <see cref="Profile.Verified"/>, mark the token consumed, audit
    /// (<c>via: Owner</c> — the resident verifying their own account).
    /// </summary>
    Task<Profile> VerifyWithTokenAsync(string tokenValue);

    /// <summary>
    /// ADR 0146 — consume a child-account verification link <b>and set the account's
    /// password</b> (the child sets their own credential at the handoff — the guardian
    /// never held it). Set the password, set <see cref="Profile.Verified"/>, mark the
    /// token consumed, audit (<c>via: Owner</c> — the resident activating their own
    /// account; the <c>password.change</c> lane's <c>via: Owner</c> shape), and rotate
    /// the security stamp. The account is now sign-in-ready. ADR 0006-E compatible ADD
    /// (the <c>VerifyWithTokenAsync</c> shape + the <c>ChangePasswordAsync</c> credential
    /// write).
    /// </summary>
    Task<Profile> VerifyAndSetPasswordAsync(string tokenValue, string password);

    /// <summary>
    /// The admin manual-verify valve (OPS §7 safety valve — the unverified-signup pile-up
    /// signal when verification emails dead-letter): a GlobalAdmin verifies an unverified
    /// account in-app; the account becomes usable immediately. Audited
    /// (<c>via: Admin</c>, target the account).
    /// </summary>
    Task<Profile> ManuallyVerifyAsync(string targetSubjectId, string adminSubjectId);

    /// <summary>
    /// Block a resident (the admin suspension lane): a GlobalAdmin marks the target
    /// <see cref="Profile.Blocked"/>; the account immediately loses all role standing
    /// (no <c>Member</c>/<c>Moderator</c>/<c>GlobalAdmin</c>, so it cannot act or be
    /// granted standing) until unblocked. The account and its documents are preserved
    /// (a reversible suspension, not a delete). Rotates the security stamp (existing
    /// sessions invalidate on their next re-mint) and appends an audit row
    /// (<c>via: Admin</c>, action <c>"block"</c>, target the account). Only a GlobalAdmin
    /// may call this.
    /// </summary>
    Task BlockAsync(string targetSubjectId, string adminSubjectId);

    /// <summary>
    /// Unblock a resident (the inverse of <see cref="BlockAsync"/>): restores the target's
    /// <see cref="Profile.Blocked"/> to false, so its standing (roles) is available again at
    /// next sign-in / re-mint. Rotates the security stamp and appends an audit row
    /// (<c>via: Admin</c>, action <c>"unblock"</c>, target the account). Only a GlobalAdmin
    /// may call this.
    /// </summary>
    Task UnblockAsync(string targetSubjectId, string adminSubjectId);

    /// <summary>
    /// Seed-admin bootstrap (OPS §2, FirstBootSeeder): the one-time setup token is
    /// consumed, invalidating it; the account is sign-in-ready (verified), a password set;
    /// a duplicate token use is rejected (single-use). Audited (<c>via: Admin</c>).
    /// </summary>
    Task<ThinPrincipal> CompleteSeedAdminSetupAsync(string email, string setupTokenValue, string newPassword);

    /// <summary>
    /// Whether the first-boot seed-admin setup (OPS §2) has been completed: <c>true</c>
    /// once the one-time setup <see cref="IdentityToken"/> (kind
    /// <see cref="IdentityToken.KindSetup"/>) has been consumed by
    /// <see cref="CompleteSeedAdminSetupAsync"/> (or has since expired). The Web's
    /// login page uses this to hide the "Received a first-boot setup token?" hint once
    /// there is no longer a live setup lane to complete — the account already signs in
    /// with a real password.
    /// </summary>
    Task<bool> IsFirstBootSetupCompleteAsync();

    /// <summary>
    /// Consume a break-glass <see cref="Authorization.AdminOverride"/> token (§4.5, OPS §9):
    /// the target account, in-app at <c>/admin/break-glass</c>, presents the token exactly
    /// once; the row's <see cref="Authorization.AdminOverride.ConsumedAt"/> is set (single-use);
    /// the elevation lasts until <see cref="Authorization.AdminOverride.ExpiresAt"/> — every
    /// subsequent privileged decision under it records <c>via: BreakGlass</c> (the
    /// AuthorizationModule's inline read, not an identity state).
    /// </summary>
    Task ConsumeBreakGlassAsync(string subjectId, string token);

    /// <summary>
    /// Role promote/demote + component-scope assignment (ADR 0003; the <c>Translator</c>
    /// lane is ADR 0021; **role independence** — any combination of elevated roles — is
    /// ADR 0030): a GlobalAdmin sets the target's **set** of elevated roles, <paramref
    /// name="roles"/> — any subset of <c>GlobalAdmin</c>, <c>Moderator</c>, and
    /// <c>Translator</c> (an account may hold more than one at once; e.g. a GlobalAdmin
    /// who also holds <c>Translator</c> to stand in for the community's translators).
    /// <c>Member</c> is the implicit verified-resident standing and is never carried in
    /// the set; an **empty** set means "no elevated role" (a plain Member). For a
    /// <c>Moderator</c>, <paramref name="componentIds"/> is the complete scope
    /// (null/empty clears it — the only standing-moderator path is
    /// <c>moderatorAccess</c>, invariant C5); a <c>Translator</c> holds no component
    /// scope, so <paramref name="componentIds"/> applies only when <c>Moderator</c> is
    /// in the set. Rotates the security stamp (invalidates existing sessions — a demoted
    /// account loses the standing immediately, not at cookie expiry, OPS §10). Appends
    /// an audit row <c>(via: Admin, action: "role")</c>. Only a GlobalAdmin may call
    /// this.
    /// </summary>
    Task SetRoleAsync(string targetSubjectId, string adminSubjectId,
        IReadOnlyCollection<string> roles, IReadOnlyList<string>? componentIds);

    /// <summary>
    /// Change password (self-serve, or a GlobalAdmin reset): rotates the security stamp
    /// so the account's existing sessions invalidate. Appends an audit row
    /// <c>(via: Owner | Admin)</c>.
    /// <para>
    /// <b>ADR 0138 — the sample-account guard.</b> The self-serve lane
    /// (<c>byAdmin: false</c>) is additionally subject to
    /// <see cref="IsChangePasswordLockedForAsync"/>: when a
    /// <c>SampleData__Enabled</c> instance has opted in to the lock (an admin
    /// flipped <see cref="SetSamplePasswordChangeLockedAsync"/>) and the subject
    /// is a non-admin sample account, this throws
    /// <see cref="UnauthorizedAccessException"/> <b>before</b> any write (no
    /// audit row for the blocked attempt — the fail-closed pin). The admin
    /// reset lane (<c>byAdmin: true</c>) is always allowed — an admin must be
    /// able to recover a demo credential they set.
    /// </para>
    /// </summary>
    Task ChangePasswordAsync(string subjectId, string newPassword, bool byAdmin);

    // ── Signup policy (ADR 0050 — the admin-managed open / invitation-only gate) ──

    /// <summary>
    /// Whether self-service sign-up is currently open on this instance (ADR 0050).
    /// The Web's <c>AccountController</c> reads this to hide the public <c>Sign up</c>
    /// surface and to deny the signup write when it is closed (the README's deferred
    /// "Invitation-only sign-up" item — the long-term default the community should
    /// run under once it widens beyond the development circle). A read (no audit
    /// row); the <c>false</c> floor — a missing singleton or a null value both yield
    /// <c>false</c>, so a fresh instance ships **invitation-only** (a GlobalAdmin
    /// sets up the platform before any resident can self-register, then opens the
    /// gate explicitly — the README *Deferred* / SECURITY.md §6 posture, amended
    /// 2026-10-05).
    /// </summary>
    Task<bool> IsSignupOpenAsync();

    /// <summary>
    /// Set whether self-service sign-up is open (ADR 0050): a GlobalAdmin flips the
    /// instance-wide gate — <c>true</c> opens the public <c>Sign up</c> surface
    /// (a fresh instance ships closed, so this is the explicit opt-in), <c>false</c>
    /// closes it (the invitation-only state — the fresh-instance default: existing
    /// residents are unaffected; only new self-service accounts are gated). Writes the <see cref="Kumunita.Core.Localization.LocaleSettings.IsSignupOpen"/>
    /// singleton and appends exactly one <c>AccessAudit</c> row
    /// (<c>via: Admin</c>, action <c>"signup.set-open"</c>, target "signup") in the
    /// same session (C3 — no silent, unaudited access). Only a GlobalAdmin may call
    /// this; the Web's <c>AdminSignupController</c> enforces the gate.
    /// </summary>
    Task SetSignupOpenAsync(bool open, string adminSubjectId);

    // ── Sample-data change-password lock (ADR 0138) ────────────────────────
    // A demo-instance guard: when the SampleData__Enabled instance is opted in
    // (an admin flips the LocaleSettings.SamplePasswordChangeLocked gate at
    // /admin/sample), a non-admin sample account (the closed
    // SampleDataSeeder.SampleAccountEmails set) is denied the self-serve
    // password change — so a visitor testing the demo can't break the shared
    // credentials. The sample GlobalAdmin and every real account are exempt.

    /// <summary>
    /// Whether the <c>SampleData__Enabled</c> flag is set on this instance
    /// (ADR 0138) — the gate that decides whether the sample-data surfaces
    /// (the <c>/admin/sample</c> change-password lock and the locked-account
    /// notice) exist at all. A read (no audit row); a real deployment never
    /// carries the flag, so this is <c>false</c> there and the surfaces are
    /// unreachable by construction (the ADR 0056 "unreachable by construction"
    /// shape).
    /// </summary>
    Task<bool> IsSampleDataEnabledAsync();

    /// <summary>
    /// Whether sample accounts are currently <b>locked out of changing their
    /// own password</b> (ADR 0138). The <c>false</c> floor — a missing
    /// singleton or an unset value both yield <c>false</c>, so a fresh or real
    /// instance never blocks a password change (the deliberate inverse of the
    /// codebase <c>true</c>-floor convention, the <see
    /// cref="Localization.LocaleSettings.MessagingEnabled"/> shape). A read
    /// (no audit row); the <see cref="IsSampleDataEnabledAsync"/> flag is NOT
    /// consulted here — the lock is a pure instance value, and the
    /// <see cref="IsChangePasswordLockedForAsync"/> decision combines it with
    /// the sample-account membership.
    /// </summary>
    Task<bool> IsSamplePasswordChangeLockedAsync();

    /// <summary>
    /// Set whether sample accounts are locked out of changing their own
    /// password (ADR 0138): a GlobalAdmin flips the instance-wide gate at
    /// <c>/admin/sample</c> — <c>true</c> locks the non-admin sample accounts
    /// (so a demo visitor can't break the shared credentials), <c>false</c>
    /// unlocks them. Writes the
    /// <see cref="Localization.LocaleSettings.SamplePasswordChangeLocked"/>
    /// singleton and appends exactly one <c>AccessAudit</c> row
    /// (<c>via: Admin</c>, action <c>"sample.set-password-lock"</c>, target
    /// "sample") in the same session (C3 — no silent, unaudited access). Only
    /// a GlobalAdmin may call this; the Web's <c>AdminSampleDataController</c>
    /// enforces the gate (and 404s when <c>SampleData__Enabled</c> is unset).
    /// </summary>
    Task SetSamplePasswordChangeLockedAsync(bool locked, string adminSubjectId);

    /// <summary>
    /// Whether the given <paramref name="subjectId"/>'s self-serve password
    /// change is currently <b>locked</b> (ADR 0138). Combines the three
    /// conditions into one decision (the single place the rule lives, so the
    /// resident's self-serve change-password surface (now on the Security tab,
    /// ADR 0280) and the <see cref="ChangePasswordAsync"/> enforcement guard
    /// agree):
    /// <see cref="IsSampleDataEnabledAsync"/> (the instance carries the closed
    /// set) <b>AND</b> <see cref="IsSamplePasswordChangeLockedAsync"/> (the
    /// admin opted in) <b>AND</b> the subject is a member of
    /// <see cref="Bootstrap.SampleDataSeeder.SampleAccountEmails"/> (a sample
    /// account) <b>AND NOT</b> a <c>GlobalAdmin</c> (the sample admin is
    /// exempt). Returns <c>false</c> for every real account and for the sample
    /// admin regardless of the gate.
    /// </summary>
    Task<bool> IsChangePasswordLockedForAsync(string subjectId);

    // ── Sample-data MFA lock (ADR 0194 — amends ADR 0138) ────────────────
    // The MFA (two-factor) settings surface is the MFA analog of the
    // change-password surface: a shared demo credential should never let one
    // visitor mint a TOTP secret / recovery codes that break the credential
    // for everyone else who signs in with the sample account. The same
    // four-conjunct decision as ADR 0138 (the `false` floor on the admin
    // gate, the closed set, the sample-admin exemption) is re-applied to
    // the MFA surface, with one extra seam the login path needs:
    // <see cref="IsSampleDataAccountAsync"/> (the sample-admin login-
    // enrollment exemption — conjuncts (1)+(3) only, so a locked instance
    // still lets the sample admin sign in with the shared password).

    /// <summary>
    /// Whether sample accounts are currently <b>locked out of the MFA
    /// (two-factor) settings surface</b> (ADR 0194). The <c>false</c> floor —
    /// a missing singleton or an unset value both yield <c>false</c>, so a
    /// fresh or real instance never blocks MFA (the exact ADR 0138
    /// <see cref="IsSamplePasswordChangeLockedAsync"/> shape, re-applied to
    /// the MFA surface). A read (no audit row); the
    /// <see cref="IsSampleDataEnabledAsync"/> flag is NOT consulted here —
    /// the lock is a pure instance value, and the
    /// <see cref="IsMfaLockedForAsync"/> decision combines it with the
    /// sample-account membership.
    /// </summary>
    Task<bool> IsSampleMfaLockedAsync();

    /// <summary>
    /// Set whether sample accounts are locked out of the MFA (two-factor)
    /// settings surface (ADR 0194): a GlobalAdmin flips the instance-wide
    /// gate at <c>/admin/sample</c> (the same page as the ADR 0138 password
    /// lock) — <c>true</c> locks the non-admin sample accounts out of MFA
    /// enrollment / recovery-rotation / disable (so a demo visitor can't
    /// mint a TOTP secret or recovery codes that break the shared
    /// credentials), <c>false</c> unlocks them. Writes the
    /// <see cref="Kumunita.Core.Localization.LocaleSettings.SampleMfaLocked"/>
    /// singleton and appends exactly one <c>AccessAudit</c> row
    /// (<c>via: Admin</c>, action <c>"sample.set-mfa-lock"</c>, target
    /// "sample") in the same session (C3 — no silent, unaudited access).
    /// Only a GlobalAdmin may call this; the Web's
    /// <c>AdminSampleDataController</c> enforces the gate (and 404s when
    /// <c>SampleData__Enabled</c> is unset).
    /// </summary>
    Task SetSampleMfaLockedAsync(bool locked, string adminSubjectId);

    /// <summary>
    /// Whether the given <paramref name="subjectId"/>'s MFA (two-factor)
    /// settings surface is currently <b>locked</b> (ADR 0194). Combines the
    /// same four conditions as <see cref="IsChangePasswordLockedForAsync"/>
    /// into one decision (the single place the rule lives, so the resident
    /// <c>/settings/security/mfa</c> surface and the MFA enrollment/rotation/
    /// disable enforcement guards agree):
    /// <see cref="IsSampleDataEnabledAsync"/> (the instance carries the
    /// closed set) <b>AND</b> <see cref="IsSampleMfaLockedAsync"/> (the
    /// admin opted in) <b>AND</b> the subject is a member of
    /// <see cref="Bootstrap.SampleDataSeeder.SampleAccountEmails"/> (a sample
    /// account) <b>AND NOT</b> a <c>GlobalAdmin</c> (the sample admin is
    /// exempt — it keeps its own MFA lane, exactly as it keeps its own
    /// password lane under ADR 0138). Returns <c>false</c> for every real
    /// account and for the sample admin regardless of the gate.
    /// </summary>
    Task<bool> IsMfaLockedForAsync(string subjectId);

    /// <summary>
    /// Whether the given <paramref name="subjectId"/> is a <b>sample account
    /// on a sample-data instance</b> (ADR 0194) — the two-conjunct read the
    /// login path (leg 1.5b) needs to exempt the sample admin from the
    /// forced-MFA enrollment redirect. Conjuncts: (1) the instance carries
    /// the <see cref="IsSampleDataEnabledAsync"/> flag AND (2) the subject's
    /// profile e-mail is a member of the closed
    /// <see cref="Bootstrap.SampleDataSeeder.SampleAccountEmails"/> set.
    /// <b>Deliberately</b> does NOT consult the admin-toggle gate (a locked
    /// instance still lets its admin sign in — that is the point of the
    /// exemption) and does NOT apply the GlobalAdmin exemption (the
    /// exemption the login path needs is *precisely for* the sample
    /// GlobalAdmin — a non-admin sample account never reaches leg 1.5b,
    /// since that leg is GlobalAdmin-only). Returns <c>false</c> for every
    /// real account and on every non-sample-data instance (the ADR 0056
    /// "unreachable by construction" shape). A read (no audit row).
    /// </summary>
    Task<bool> IsSampleDataAccountAsync(string subjectId);

    // ── Admin account notifications (ADR 0077 — the admin-lane signup/verify
    //    notify gate) ──

    /// <summary>
    /// Whether the account lane notifies the GlobalAdmins when a resident signs
    /// up and when a resident verifies their account (ADR 0077). A read (no audit
    /// row); the <c>true</c> floor — a missing singleton or an unset value both
    /// yield <c>true</c>, so a fresh instance ships with the admin notification
    /// on (the M6 lean-default posture, the <see cref="IsSignupOpenAsync"/>
    /// <c>true</c> floor).
    /// </summary>
    Task<bool> IsNotifyAdminsOnSignupAsync();

    /// <summary>
    /// ADR 0303 (IMPROVE-UX A05) — the **GlobalAdmin enumeration** read
    /// seam: the <c>SubjectId</c> of every account holding the
    /// <see cref="Roles.GlobalAdmin"/> role (the
    /// <see cref="Microsoft.AspNetCore.Identity.UserManager{TUser}.GetUsersInRoleAsync"/>
    /// shape, the <c>IdentityService.EmitAccountNotificationAsync</c>
    /// precedent, ADR 0077). A **read** (no audit row — the
    /// <see cref="IsSignupOpenAsync"/> plain-read shape). <c>userId</c>
    /// projection only — **no PII** (no email, no display name); the
    /// recipient is addressed by <c>SubjectId</c> in the notification
    /// emitter, which is the ADR 0077 admin-fan-out shape.
    /// <para>
    /// The <b>Identity</b> concern (role enumeration lives with the module
    /// that owns the role source of truth — the ADR 0006-E *compatible
    /// ADD*: a new method on the owning module's public surface, named
    /// here). It is the seam the <c>Moderation</c> bounded context
    /// (<see cref="Kumunita.Core.Moderation.ModerationService"/>'s three
    /// report-filing lanes, A05) resolves the **GlobalAdmin fallback
    /// recipient set** through, so a filed report reaches a GlobalAdmin
    /// when a component has no standing moderator (the A05 / E3 loop
    /// closer — the standing-moderator half is the
    /// <see cref="Kumunita.Core.Moderation.ModerationService
    /// .GetStandingModeratorsAsync"/> seam, this the GlobalAdmin half).
    /// <c>IUserInfoService</c> is deliberately untouched (ADR 0006 frozen
    /// profile/community seam; role enumeration is not a profile concern).
    /// </para>
    /// </summary>
    Task<IReadOnlyList<string>> ListGlobalAdminsAsync();

    /// <summary>
    /// Set whether the account lane notifies the GlobalAdmins on sign-up and
    /// verification (ADR 0077): a GlobalAdmin flips the instance-wide gate —
    /// <c>true</c> enables the <c>account.signup</c> / <c>account.verified</c>
    /// emitters, <c>false</c> disables them. Writes the
    /// <see cref="Kumunita.Core.Localization.LocaleSettings.NotifyAdminsOnSignup"/>
    /// singleton and appends exactly one <c>AccessAudit</c> row
    /// (<c>via: Admin</c>, action <c>"signup.set-notify"</c>, target "signup") in
    /// the same session (C3 — no silent, unaudited access). Only a GlobalAdmin
    /// may call this; the Web's <c>AdminSignupController</c> enforces the gate.
    /// </summary>
    Task SetNotifyAdminsOnSignupAsync(bool notify, string adminSubjectId);
    // ── Resident-invite mode (ADR 0304, amended 2026-11-11 for IMPROVE-UX A11) ──

    /// <summary>
    /// The **resident-invite mode** (ADR 0304, amended 2026-11-11 for
    /// IMPROVE-UX A11): the admin-settled posture for whether *residents* may
    /// invite neighbours (the A12 "Invite a neighbour" surface). A 3-state
    /// <see cref="ResidentInviteSetting"/> (the
    /// <see cref="Kumunita.Core.UserInfo.EventRsvpMode"/> 3-state posture shape
    /// — a code-owned closed set, not a stored string). A read (no audit
    /// row); the <c>Off</c> floor — a missing singleton or an unset value both
    /// yield <c>Off</c>, so a fresh instance ships with resident self-invite
    /// **off** (the opt-in posture a GlobalAdmin sets — the ADR 0304
    /// §Amendments A11 rule, the deliberate inverse of the codebase
    /// <c>true</c>-floor convention, like
    /// <see cref="IsSignupOpenAsync"/>'s <c>false</c> floor).
    /// </summary>
    Task<ResidentInviteSetting> GetResidentInviteSettingAsync();

    /// <summary>
    /// Set the resident-invite mode (ADR 0304, amended 2026-11-11 for
    /// IMPROVE-UX A11): a GlobalAdmin flips the instance-wide posture —
    /// <see cref="ResidentInviteSetting.Off"/> (the floor; a fresh instance
    /// ships here) disables the A12 "Invite a neighbour" surface,
    /// <see cref="ResidentInviteSetting.On"/> enables it (immediately
    /// usable), and <see cref="ResidentInviteSetting.OnWithApproval"/>
    /// enables it with the admin approval queue (A12 ships the row state
    /// + the approve lane — ADR 0304 D6 c). Writes the
    /// <see cref="Kumunita.Core.Localization.LocaleSettings
    /// .ResidentInviteSetting"/> singleton and appends exactly one
    /// <c>AccessAudit</c> row (<c>via: Admin</c>, action
    /// <c>"signup.set-resident-invite"</c>, target "signup") in the same
    /// session (C3 — no silent, unaudited access). Only a GlobalAdmin may
    /// call this; the Web's <c>AdminSignupController</c> enforces the gate.
    /// </summary>
    Task SetResidentInviteSettingAsync(ResidentInviteSetting mode, string adminSubjectId);
    // ── M19 guest standing (ADR 0120, D2 — the single audited write lane) ────

    /// <summary>
    /// The guest standing for a subject (ADR 0120, D2): the bounded window
    /// (D3) + the closed surface set (D4). A **read** (no audit row — the
    /// <see cref="IsSignupOpenAsync"/> plain-read shape). Returns <c>null</c> when the
    /// account has no settled standing yet — a guest with no allowance is a
    /// shell (C-M19·4, the empty floor). U02's claim mint and U04's admin
    /// surface both ride this read.
    /// </summary>
    Task<GuestAccess?> GetGuestAccessAsync(string subjectId);

    /// <summary>
    /// Set the guest standing for a subject (ADR 0120, D2): a GlobalAdmin
    /// settles the bounded window (D3) + the closed surface set (D4) + marks
    /// the account <see cref="Kumunita.Core.UserInfo.Profile.IsGuest"/>. Writes
    /// the <see cref="GuestAccess"/> document and appends exactly one
    /// <c>AccessAudit</c> row (<c>via: Admin</c>, action
    /// <c>"guest.set-standing"</c>, <c>TargetKind</c> "guest",
    /// <c>TargetId</c> "guest:{subjectId}") in the same session (C-M19·5 — no
    /// silent, unaudited access). This is the **single** write lane: the Web's
    /// <c>AdminGuestsController</c> (U04) enforces the GlobalAdmin standing and
    /// calls only this — a controller may not <c>IDocumentSession.Store</c> the
    /// document directly (C-M19·5, D2's *Forbids*).
    /// </summary>
    Task SetGuestAccessAsync(GuestAccess access, string adminSubjectId);

    // ── Account deletion (ADR 0142 — the resident-leave / admin-removal lane) ──

    /// <summary>
    /// ADR 0142 — <b>delete a resident's account</b> (the privacy lane the
    /// resident self-serve surface <c>POST /account/delete</c> and the
    /// GlobalAdmin surface <c>POST /admin/delete</c> both reach). The target
    /// loses every standing immediately: their
    /// <see cref="Kumunita.Core.Authorization.AccessAudit"/> rows are
    /// **pseudonymized** (the actor id replaced by a tombstone), their
    /// group/community memberships are removed (they leave the group and
    /// component membership rows), their
    /// <see cref="Kumunita.Core.UserInfo.Profile"/> row is removed, and the
    /// underlying ASP.NET Identity account is deleted (their password hash
    /// and roles are gone). The audit trail itself is preserved: the
    /// rows that were written *by* the target before this moment remain —
    /// their <c>ActorId</c> is rewritten to a deterministic
    /// <c>"deleted:{subjectId}"</c> tombstone, so an operator can prove
    /// what happened without retaining the identity (OPS.md §9 /
    /// ARCHITECTURE.md §5 "Deletion-of-account interaction").
    /// <para>
    /// **Two branches, one seam (the ADR 0138 self-serve/admin
    /// distinction):**
    /// </para>
    /// <list type="bullet">
    /// <item><b>Self-deletion</b> — <paramref name="adminSubjectId"/>
    /// equals <paramref name="targetSubjectId"/>: the resident is deleting
    /// *their own* account (the Web self-serve surface
    /// <c>POST /account/delete</c> invokes this shape, after verifying the
    /// resident's current password). **ADR 0301 D1 (amends 0142 D5):** the
    /// self-serve lane is open to <i>every</i> resident — the 0142 D5
    /// GlobalAdmin gate is removed, so a non-GlobalAdmin may self-delete;
    /// the only standing refusal that survives is the last-GlobalAdmin
    /// lockout pin (0142 D3), re-checked inside the shared body
    /// (<see cref="IdentityService"/>). The audit row is <c>Via: Owner</c>.</item>
    /// <item><b>Admin-initiated</b> — <paramref name="adminSubjectId"/>
    /// differs from <paramref name="targetSubjectId"/>: a GlobalAdmin is
    /// removing *another* resident (the Web admin surface
    /// <c>POST /admin/delete</c>). The <c>GlobalAdmin</c> gate applies
    /// (<see cref="BlockAsync"/> / <see cref="UnblockAsync"/> shape — the
    /// fail-closed pin); a non-admin invoking this branch throws
    /// <c>UnauthorizedAccessException</c>. The audit row is
    /// <c>Via: Admin</c>.</item>
    /// </list>
    /// <para>
    /// **Last-GlobalAdmin guard (the lockout pin, the ADR 0006-E
    /// precedent):** if the target holds the <c>GlobalAdmin</c> role and
    /// they are the *only* GlobalAdmin on the instance, the lane throws
    /// <see cref="InvalidOperationException"/> before any write — a
    /// single-admin instance cannot self-erase its last admin (the
    /// OPS.md §9 "Hand over admin" procedure is the recovery path).
    /// </para>
    /// <para>
    /// **Audit:** exactly one <c>AccessAudit</c> row (action
    /// <c>"account.delete"</c>, <c>TargetKind</c> "account",
    /// <c>TargetId</c> the subject, <c>Via: Admin</c>) written in the
    /// *same Marten session* as the pseudonymization + membership removal
    /// (C3 — no silent, unaudited access). The pseudonymization itself
    /// is not a per-row audit — the single <c>"account.delete"</c> row
    /// is the summary row, the way the purge job's
    /// <c>AuditPurgeSummary</c> summarizes the bulk delete (the same
    /// "one summary, many rows" shape).
    /// </para>
    /// <para>
    /// **Fail-closed / idempotency:** if the target account does not
    /// exist (already deleted, or never created), the lane throws
    /// <see cref="InvalidOperationException"/> before any write. A
    /// *second* call for the same subject (after a successful first
    /// call) throws the same <c>InvalidOperationException</c> (the
    /// Identity row is gone) — the lane is not a silent no-op.
    /// </para>
    /// </summary>
    /// <exception cref="UnauthorizedAccessException">The admin-initiated
    /// branch was invoked by a non-<c>GlobalAdmin</c> (the
    /// <see cref="BlockAsync"/> / <see cref="UnblockAsync"/> fail-closed
    /// pin). The self-serve branch is open to every resident (ADR 0301 D1
    /// amends 0142 D5 — the GlobalAdmin gate is removed); its surviving
    /// refusal is the last-GlobalAdmin lockout pin (0142 D3), which throws
    /// <see cref="InvalidOperationException"/>).</exception>
    /// <exception cref="InvalidOperationException">The target account does
    /// not exist, or the target is the last <c>GlobalAdmin</c> on the
    /// instance (the lockout pin — applies to <i>both</i> branches: a lone
    /// GlobalAdmin cannot self-delete).</exception>
    Task DeleteAccountAsync(string targetSubjectId, string adminSubjectId);

    // ── ADR 0143 — guardian delete-child (the GU standing over the ADR 0142 core) ──

    /// <summary>
    /// ADR 0143 — a **guardian** deletes a **child** account: the 6th GU
    /// supervisory action (ADR 0028's five + this), reusing the ADR 0142
    /// deletion core (<see cref="DeleteAccountAsync"/>'s shared body).
    /// <para>
    /// **Standing gate (G·2/G·3, live):** before any write, an <b>active</b>
    /// <see cref="Kumunita.Core.UserInfo.GuardianLink"/> with
    /// <c>GuardianId == <paramref name="guardianId"/></c> and
    /// <c>ChildId == <paramref name="childId"/></c> must exist, else
    /// <see cref="UnauthorizedAccessException"/> (the Web's 404 — the
    /// <c>GuardActiveLinkAsync</c> shape every other GU seam runs). No
    /// projection, no cache — a dissolve is live on the next read.
    /// </para>
    /// <para>
    /// **On success:** every <see cref="Kumunita.Core.UserInfo.GuardianLink"/>
    /// row for the child (any status) is dissolved in the same session (C·5 —
    /// no dangling standing; a co-guardian's row ends here, C4 strong
    /// consistency); then the ADR 0142 core runs — the child's audit rows are
    /// pseudonymized to a <c>deleted:{childId}</c> tombstone, their
    /// memberships + <see cref="Kumunita.Core.UserInfo.Profile"/> are removed,
    /// the Identity account is deleted, and exactly one
    /// <c>"account.delete"</c> summary audit row is written
    /// (<see cref="Authorization.AccessVia.Guardian"/>).
    /// </para>
    /// <para>
    /// **Not a silent no-op:** a second call for the same child after a
    /// successful first is refused — the standing gate runs first and the
    /// successful delete dissolved the link (so the gate now fails), surfacing
    /// <see cref="UnauthorizedAccessException"/> (the Web's 404). A repeat
    /// attempt cannot re-delete, and it errors rather than succeeding.
    /// </para>
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="childId"/> or
    /// <paramref name="guardianId"/> is null/whitespace.</exception>
    /// <exception cref="UnauthorizedAccessException">No active
    /// <see cref="Kumunita.Core.UserInfo.GuardianLink"/> for this
    /// (guardian, child) pair — the actor has no standing (deny-by-default,
    /// G·3; the Web surfaces a 404). This is also the failure for a second
    /// call after a successful delete (the link was dissolved).</exception>
    /// <exception cref="InvalidOperationException">The child account does
    /// not exist (defensive, after the standing gate passed), or the child is
    /// the last <c>GlobalAdmin</c> on the instance (the lockout pin — a child
    /// is never a GlobalAdmin, so this is a no-op in practice).</exception>
    Task DeleteChildAccountAsync(string childId, string guardianId);

    // ── IMPROVE-UX A14 — the resident "request more space" notify lane ──────

    /// <summary>
    /// IMPROVE-UX A14 — a resident's "request more space" (the
    /// <c>account.storage_remaining_note</c> promise now has a seam): the
    /// <c>POST /account/storage/request</c> surface calls this lane, which
    /// notifies **every <c>GlobalAdmin</c>** that a resident asked for a
    /// higher per-user storage quota, with a <c>linkPath</c> of
    /// <c>/admin/accounts/{subjectId}</c> (the account-detail surface the
    /// A15 per-resident quota override will extend).
    /// <para>
    /// <b>Best-effort, notify-only (the ADR 0077
    /// <see cref="IdentityService"/> <c>EmitAccountNotificationAsync</c> D5
    /// posture):</b> the request "was made" is the durable fact (the
    /// resident's confirmed action); a missing emitter, a fresh instance
    /// with no GlobalAdmin (a no-op — nothing to notify), or an emit error
    /// is swallowed and logged — the request never fails because the
    /// notification lane is unavailable. <b>No audit row</b> (a notify is
    /// not an access decision — the A12 <see cref="IInvitationService
    /// .ApproveAsync"/> notify precedent). One inbox row per GlobalAdmin
    /// (the ADR 0077 F10 per-recipient idempotency key
    /// <c>notification:storage.request:{subjectId}:{adminId} — a repeat
    /// click does not re-flood the admins); the body carries the requesting
    /// resident's display name / email (the admin knows *who* is asking),
    /// resolved via <see cref="IUserInfoService.GetProfileAsync"/>.
    /// <c>Kind = <see cref="Kumunita.Core.Notifications.NotificationKinds
    /// .StorageRequest"/></c>.
    /// </para>
    /// </summary>
    Task RequestStorageQuotaIncreaseAsync(string subjectId, CancellationToken ct = default);
}
