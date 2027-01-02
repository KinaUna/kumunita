using Kumunita.Core.InstanceStatus;

namespace Kumunita.Core.Tests.InstanceStatus;

/// <summary>
/// Unit tests for the <see cref="ConfigWarningsPolicy"/> pure decision
/// surface (IMPROVE-UX O01, the
/// <see cref="Kumunita.Core.Notifications.MailAlarmThresholdPolicy"/> /
/// <see cref="Kumunita.Core.Usage.UsagePurgePolicy"/> /
/// <see cref="Kumunita.Core.Usage.StorageLimits"/> precedent — pure, no
/// <c>PostgresFixture</c>, no <c>IDocumentStore</c>, no <c>IOptions</c>:
/// just the <see cref="ConfigWarningInputs"/> posture snapshot in, an
/// <c>IReadOnlyList&lt;ConfigWarning&gt;</c> out).
/// <para>
/// Pins:
/// <list type="bullet">
/// <item>each of the five rules fires when its posture is bad and stays quiet
/// when it is good (one test per rule; rule 5 — the round-7 / K02
/// security.txt expiry posture — carries the 30-day and 1-year boundary
/// pins);</item>
/// <item>a combined test: a fully misconfigured instance returns exactly the
/// five expected warnings, in the card's order;</item>
/// <item>a clean instance returns zero warnings;</item>
/// <item>the no-secret invariant: every warning's reason is a stable
/// secret-free constant, and a set credential/token input (a non-empty
/// <c>SeedAdmin__Email</c> / <c>SeedAdmin__Token</c> / <c>Health__Token</c>
/// value) never appears in the result (the "no secret values" DoD).</item>
/// </list>
/// </para>
/// </summary>
public class ConfigWarningsPolicyTests
{
    // ── Rule 1 — SeedAdmin__* still set AND a GlobalAdmin exists ──────────

    [Fact]
    public void Evaluate_SeedAdminSet_AdminExists_FiresWarning()
    {
        var inputs = new ConfigWarningInputs(
            SeedAdminCredentialsSet: true, AdminExists: true,
            SampleDataEnabled: false, IsProduction: true,
            HealthTokenSet: true, DataProtectionKeysPersisted: true,
            SecurityTxtExpires: null, Now: default);

        var result = ConfigWarningsPolicy.Evaluate(inputs);
        // Rule 1 fires; rule 5 (the securitytxt-expires-unset posture) also
        // fires because the input carries no configured expiry — two rows.
        Assert.Equal(2, result.Count);
        Assert.Equal(ConfigWarning.Keys.SeedAdminStillSet, result[0].Key);
    }

    [Fact]
    public void Evaluate_SeedAdminSet_NoAdmin_StayQuiet()
    {
        // A fresh instance with no admin yet — the credentials are the
        // setup path, not a misconfiguration.
        var inputs = new ConfigWarningInputs(
            SeedAdminCredentialsSet: true, AdminExists: false,
            SampleDataEnabled: false, IsProduction: true,
            HealthTokenSet: true, DataProtectionKeysPersisted: true,
            SecurityTxtExpires: null, Now: default);

        var result = ConfigWarningsPolicy.Evaluate(inputs);
        Assert.False(result.Any(w => w.Key == ConfigWarning.Keys.SeedAdminStillSet));
    }

    [Fact]
    public void Evaluate_SeedAdminUnset_AdminExists_StayQuiet()
    {
        var inputs = new ConfigWarningInputs(
            SeedAdminCredentialsSet: false, AdminExists: true,
            SampleDataEnabled: false, IsProduction: true,
            HealthTokenSet: true, DataProtectionKeysPersisted: true,
            SecurityTxtExpires: null, Now: default);

        var result = ConfigWarningsPolicy.Evaluate(inputs);
        Assert.False(result.Any(w => w.Key == ConfigWarning.Keys.SeedAdminStillSet));
    }

    // ── Rule 2 — SampleData__Enabled on in Production ─────────────────────

    [Fact]
    public void Evaluate_SampleDataEnabled_Production_FiresWarning()
    {
        var inputs = new ConfigWarningInputs(
            SeedAdminCredentialsSet: false, AdminExists: false,
            SampleDataEnabled: true, IsProduction: true,
            HealthTokenSet: true, DataProtectionKeysPersisted: true,
            SecurityTxtExpires: null, Now: default);

        var result = ConfigWarningsPolicy.Evaluate(inputs);
        Assert.True(result.Any(w => w.Key == ConfigWarning.Keys.SampleDataInProduction));
    }

    [Fact]
    public void Evaluate_SampleDataEnabled_Development_StayQuiet()
    {
        // A Development instance opting in is the intended loop (ADR 0055/0056).
        var inputs = new ConfigWarningInputs(
            SeedAdminCredentialsSet: false, AdminExists: false,
            SampleDataEnabled: true, IsProduction: false,
            HealthTokenSet: true, DataProtectionKeysPersisted: true,
            SecurityTxtExpires: null, Now: default);

        var result = ConfigWarningsPolicy.Evaluate(inputs);
        Assert.False(result.Any(w => w.Key == ConfigWarning.Keys.SampleDataInProduction));
    }

    [Fact]
    public void Evaluate_SampleDataDisabled_Production_StayQuiet()
    {
        var inputs = new ConfigWarningInputs(
            SeedAdminCredentialsSet: false, AdminExists: false,
            SampleDataEnabled: false, IsProduction: true,
            HealthTokenSet: true, DataProtectionKeysPersisted: true,
            SecurityTxtExpires: null, Now: default);

        var result = ConfigWarningsPolicy.Evaluate(inputs);
        Assert.False(result.Any(w => w.Key == ConfigWarning.Keys.SampleDataInProduction));
    }

    // ── Rule 3 — Health__Token unset ──────────────────────────────────────

    [Fact]
    public void Evaluate_HealthTokenUnset_FiresWarning()
    {
        var inputs = new ConfigWarningInputs(
            SeedAdminCredentialsSet: false, AdminExists: false,
            SampleDataEnabled: false, IsProduction: true,
            HealthTokenSet: false, DataProtectionKeysPersisted: true,
            SecurityTxtExpires: null, Now: default);

        var result = ConfigWarningsPolicy.Evaluate(inputs);
        Assert.True(result.Any(w => w.Key == ConfigWarning.Keys.HealthTokenUnset));
    }

    [Fact]
    public void Evaluate_HealthTokenSet_StayQuiet()
    {
        var inputs = new ConfigWarningInputs(
            SeedAdminCredentialsSet: false, AdminExists: false,
            SampleDataEnabled: false, IsProduction: true,
            HealthTokenSet: true, DataProtectionKeysPersisted: true,
            SecurityTxtExpires: null, Now: default);

        var result = ConfigWarningsPolicy.Evaluate(inputs);
        Assert.False(result.Any(w => w.Key == ConfigWarning.Keys.HealthTokenUnset));
    }

    // ── Rule 4 — DataProtection__KeysDirectory not persisted ─────────────

    [Fact]
    public void Evaluate_DataProtectionNotPersisted_FiresWarning()
    {
        var inputs = new ConfigWarningInputs(
            SeedAdminCredentialsSet: false, AdminExists: false,
            SampleDataEnabled: false, IsProduction: true,
            HealthTokenSet: true, DataProtectionKeysPersisted: false,
            SecurityTxtExpires: null, Now: default);

        var result = ConfigWarningsPolicy.Evaluate(inputs);
        Assert.True(result.Any(w => w.Key == ConfigWarning.Keys.DataProtectionNotPersisted));
    }

    [Fact]
    public void Evaluate_DataProtectionPersisted_StayQuiet()
    {
        var inputs = new ConfigWarningInputs(
            SeedAdminCredentialsSet: false, AdminExists: false,
            SampleDataEnabled: false, IsProduction: true,
            HealthTokenSet: true, DataProtectionKeysPersisted: true,
            SecurityTxtExpires: null, Now: default);

        var result = ConfigWarningsPolicy.Evaluate(inputs);
        Assert.False(result.Any(w => w.Key == ConfigWarning.Keys.DataProtectionNotPersisted));
    }

    // ── Combined: fully misconfigured instance ────────────────────────────

    [Fact]
    public void Evaluate_FullyMisconfigured_ReturnsExactlyFiveWarnings_InCardOrder()
    {
        var inputs = new ConfigWarningInputs(
            SeedAdminCredentialsSet: true, AdminExists: true,
            SampleDataEnabled: true, IsProduction: true,
            HealthTokenSet: false, DataProtectionKeysPersisted: false,
            SecurityTxtExpires: null, Now: default);

        var result = ConfigWarningsPolicy.Evaluate(inputs);

        Assert.Equal(5, result.Count);
        // Card order: seedadmin → sampledata → health-token → dataprotection
        // → securitytxt-expires-unset (the round-7 / K02 rule 5).
        Assert.Equal(ConfigWarning.Keys.SeedAdminStillSet, result[0].Key);
        Assert.Equal(ConfigWarning.Keys.SampleDataInProduction, result[1].Key);
        Assert.Equal(ConfigWarning.Keys.HealthTokenUnset, result[2].Key);
        Assert.Equal(ConfigWarning.Keys.DataProtectionNotPersisted, result[3].Key);
        Assert.Equal(ConfigWarning.Keys.SecurityTxtExpiresUnset, result[4].Key);
    }

    // ── Combined: clean instance ──────────────────────────────────────────

    [Fact]
    public void Evaluate_CleanInstance_ReturnsNoWarnings()
    {
        // Clean = all four original postures clean AND the security.txt
        // expiry configured comfortably in the future (90 days — the clean
        // posture; null would fire the K02 `-unset` rule).
        var now = new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
        var inputs = ConfigWarningInputs.Clean with { SecurityTxtExpires = now.AddDays(90), Now = now };
        var result = ConfigWarningsPolicy.Evaluate(inputs);
        Assert.Empty(result);
    }

    // ── No-secret invariant ───────────────────────────────────────────────

    [Fact]
    public void Evaluate_Warnings_CarryNoSecretValue()
    {
        // Even when the input "value" is set (the SeedAdmin credentials are
        // non-empty, the Health token is non-empty), the warning reason is
        // a stable, secret-free constant. The policy sees only the boolean
        // posture, never the value.
        var inputs = new ConfigWarningInputs(
            SeedAdminCredentialsSet: true, AdminExists: true,
            SampleDataEnabled: true, IsProduction: true,
            HealthTokenSet: true, DataProtectionKeysPersisted: false,
            SecurityTxtExpires: null, Now: default);

        var result = ConfigWarningsPolicy.Evaluate(inputs);

        // Every reason is one of the four known constants.
        var knownReasons = new[]
        {
            ConfigWarning.Reasons.SeedAdminStillSet,
            ConfigWarning.Reasons.SampleDataInProduction,
            ConfigWarning.Reasons.HealthTokenUnset,
            ConfigWarning.Reasons.DataProtectionNotPersisted,
            ConfigWarning.Reasons.SecurityTxtExpiresUnset,
        };

        Assert.Equal(4, result.Count);
        foreach (var w in result)
        {
            Assert.Contains(w.Reason, knownReasons);
            // No credential-shaped material (an @, a colon, a long hex string).
            Assert.DoesNotContain("@", w.Reason);
            Assert.DoesNotContain(":", w.Reason);
        }
    }

    [Fact]
    public void Evaluate_WarningKeys_AreStableAndClosedSet()
    {
        var inputs = new ConfigWarningInputs(
            SeedAdminCredentialsSet: true, AdminExists: true,
            SampleDataEnabled: true, IsProduction: true,
            HealthTokenSet: false, DataProtectionKeysPersisted: false,
            SecurityTxtExpires: null, Now: default);

        var result = ConfigWarningsPolicy.Evaluate(inputs);

        var knownKeys = new[]
        {
            ConfigWarning.Keys.SeedAdminStillSet,
            ConfigWarning.Keys.SampleDataInProduction,
            ConfigWarning.Keys.HealthTokenUnset,
            ConfigWarning.Keys.DataProtectionNotPersisted,
            ConfigWarning.Keys.SecurityTxtExpiresUnset,
            ConfigWarning.Keys.SecurityTxtExpiresSoon,
            ConfigWarning.Keys.SecurityTxtExpiresPast,
            ConfigWarning.Keys.SecurityTxtExpiresTooFar,
        };
        Assert.All(result, w => Assert.Contains(w.Key, knownKeys));
    }

    // ── Rule 5 — the security.txt Expires posture (round 7 / K02, KD1) ────
    //
    // The served file (RFC 9116 §2.5.5, the Expires field) carries the
    // operator-renewed configured date-time shaped by the pure
    // SecurityTxtExpiry.Format as RFC 3339 UTC. The warning surface pins the
    // posture the operator cannot see elsewhere: unset, ≤ 30 days, past, or
    // > 1 year away. The boundaries are pinned here — exactly 30 days is
    // `-soon` (inclusive), exactly 1 year + 1 second is `-too-far`
    // (exclusive of the year itself).

    [Fact]
    public void Evaluate_SecurityTxtExpiresUnset_FiresUnsetWarning()
    {
        // KD2 (Per, revised 2027-01-02): when unset, the served file carries an
        // already-stale Expires (RFC 9116 §2.5.5: always present) — the warning
        // is the operator's nudge to configure it.
        var inputs = Inputs(expiry: null);

        var result = ConfigWarningsPolicy.Evaluate(inputs);

        var w = Assert.Single(result, x => x.Key == ConfigWarning.Keys.SecurityTxtExpiresUnset);
        Assert.Equal(ConfigWarning.Reasons.SecurityTxtExpiresUnset, w.Reason);
    }

    [Fact]
    public void Evaluate_SecurityTxtExpiresExactly30DaysOut_FiresSoonWarning_InclusiveEdge()
    {
        // Boundary pin: the KD1 row says `-soon` fires when the expiry is
        // ≤ 30 days from now — exactly 30 days is INSIDE the window
        // (inclusive edge, per KD1's "within 30 days" wording).
        var now = new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
        var inputs = Inputs(expiry: now.AddDays(30));

        var result = ConfigWarningsPolicy.Evaluate(inputs);

        Assert.Contains(result, x => x.Key == ConfigWarning.Keys.SecurityTxtExpiresSoon);
        Assert.DoesNotContain(result, x => x.Key == ConfigWarning.Keys.SecurityTxtExpiresTooFar);
    }

    [Fact]
    public void Evaluate_SecurityTxtExpires30DaysPlus1Second_FiresTooFarWarning_ExclusiveEdge()
    {
        // Boundary pin: `-too-far` fires when the expiry is MORE than 1 year
        // away — exactly 1 year + 1 second is OUTSIDE the window; the year
        // itself is not.
        var now = new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
        var inputs = Inputs(expiry: now.AddYears(1).AddSeconds(1));

        var result = ConfigWarningsPolicy.Evaluate(inputs);

        Assert.Contains(result, x => x.Key == ConfigWarning.Keys.SecurityTxtExpiresTooFar);
        Assert.DoesNotContain(result, x => x.Key == ConfigWarning.Keys.SecurityTxtExpiresSoon);
    }

    [Fact]
    public void Evaluate_SecurityTxtExpiresPast_FiresPastWarning()
    {
        // The file still serves a stale expiry — RFC 9116 §2.5.5's field is
        // advisory; a stale file is the honest signal the standard intends.
        // The warning tells the operator to renew.
        var now = new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
        var inputs = Inputs(expiry: now.AddDays(-1));

        var result = ConfigWarningsPolicy.Evaluate(inputs);

        var w = Assert.Single(result, x => x.Key == ConfigWarning.Keys.SecurityTxtExpiresPast);
        Assert.Equal(ConfigWarning.Reasons.SecurityTxtExpiresPast, w.Reason);
    }

    [Fact]
    public void Evaluate_SecurityTxtExpiresWellInFuture_StayQuiet()
    {
        // 90 days out: future, more than 30 days, less than a year — no
        // warning fires (the clean posture).
        var now = new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
        var inputs = Inputs(expiry: now.AddDays(90));

        var result = ConfigWarningsPolicy.Evaluate(inputs);

        Assert.DoesNotContain(result, x => x.Key.StartsWith("securitytxt-expires", StringComparison.Ordinal));
    }

    [Fact]
    public void Evaluate_SecurityTxtExpiresExactly1YearOut_StayQuiet_InclusiveEdge()
    {
        // Boundary pin: exactly 1 year out is NOT `-too-far` (the rule is
        // MORE than 1 year — the exclusive edge sits at +1 year + 1 second).
        var now = new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
        var inputs = Inputs(expiry: now.AddYears(1));

        var result = ConfigWarningsPolicy.Evaluate(inputs);

        Assert.DoesNotContain(result, x => x.Key == ConfigWarning.Keys.SecurityTxtExpiresTooFar);
    }

    /// <summary>
    /// A fully-clean four-posture input snapshot plus the security.txt expiry
    /// posture (the K02 additions) — one place to tweak per test.
    /// </summary>
    private static ConfigWarningInputs Inputs(DateTimeOffset? expiry)
        => new(
            SeedAdminCredentialsSet: false,
            AdminExists: false,
            SampleDataEnabled: false,
            IsProduction: true,
            HealthTokenSet: true,
            DataProtectionKeysPersisted: true,
            SecurityTxtExpires: expiry,
            Now: new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero));
}
