using Kumunita.Core;
using Kumunita.Web.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Xunit;

namespace Kumunita.Web.Tests;

/// <summary>
/// Renamed from F13U2_SecurityTxtTests (F13.U2): the previous lane-coded file/class name, kept so a search for it still lands.
/// F13 (OPS-05: <c>/.well-known/security.txt</c> + VDP) — **U2**, the LAST
/// unit of F13. The single pinned test <c>SecurityTxt_ReturnsValidFields</c>
/// (F13.U1 pin, <c>WellKnownController</c> doc-comment + handoff note
/// F13.U1 "Pinned test name" section).
/// <para>
/// F13.U1 landed the <see cref="WellKnownController"/> route (the RFC 9116
/// <c>security.txt</c> body built inline from <see cref="CommunityOptions"/>)
/// + the VDP prose (<c>docs/SECURITY-VDP.md</c>). This unit is **test-only**
/// (≤1 file, Web.Tests): it pins the **contract** — the action returns a
/// <see cref="ContentResult"/> with **200** + <c>text/plain</c> and the five
/// RFC 9116 fields (<c>Contact</c> non-empty <c>mailto:</c>, <c>Expires</c>
/// an RFC 3339 date-time, <c>Preferred-Languages: en</c>, <c>Policy</c> a full
/// URL ending <c>/.well-known/security.txt</c>, <c>Hints</c> non-empty). The
/// pin fixes the **contract**, not the **access path** — per the F13.U1 handoff
/// note the harness is the direct-action-call idiom (the F3.U5 /
/// <c>KioskControllerTests</c> <c>ActionContext</c>/stubbed-<c>Request</c>
/// precedent), **not** a <c>TestServer</c>.
/// </para>
/// <para>
/// <b>Round 7 / KD1 (2027-01-01):</b> leg-3 was rewritten. Round 5's H04 fix
/// served <c>UtcNow + 13 months</c> as a bare date to satisfy a "> 12 months"
/// pin — an honest-design replacement: the served <c>Expires</c> is now the
/// operator-configured date-time (<see cref="CommunityOptions.SecurityTxtExpires"/>),
/// served as RFC 3339 UTC (<c>yyyy-MM-ddTHH:mm:ssZ</c>). The test now pins the
/// RFC 9116 contract shape — format, in the future, ≤ 1 year away — not a
/// rolling date. RFC 9116 §2.5.5 (the <c>Expires</c> field) names the
/// requirement level: its ABNF <c>date-time = year 2DIGIT "-" 2DIGIT "-" 2DIGIT
/// "T" time hour minute [second] [fraction] offset</c> makes the RFC 3339
/// date-time shape a <b>MUST</b> (the syntax is normative — a bare <c>yyyy-MM-dd</c>
/// date is not it), while "expires sooner rather than later" is the field's
/// <b>RECOMMENDED</b> guidance; KD1's ≤ 1 year rule is the deployment's choice
/// inside that guidance.
/// </para>
/// <para>
/// <b>Legs (per the F13.U1 pin, verbatim):</b>
/// <list type="number">
/// <item><b>leg-1</b> — the result is a <see cref="ContentResult"/> with
/// <see cref="ContentResult.StatusCode"/> <c>== 200</c> and a
/// <see cref="ContentResult.ContentType"/> containing <c>text/plain</c>.</item>
/// <item><b>leg-2</b> — the body carries a <c>Contact:</c> line whose value
/// starts <c>mailto:</c>; for the stubbed config it equals
/// <c>mailto:support@examplium.com</c>.</item>
/// <item><b>leg-3 (KD1 — rewritten 2027-01-01)</b> — the <c>Expires:</c>
/// value is an RFC 3339 UTC date-time (<c>yyyy-MM-ddTHH:mm:ssZ</c>, RFC 9116
/// §2.5.5 — see the class comment), <b>in the future</b> and <b>≤ 1 year
/// away</b>, and equals the configured value served as RFC 3339 UTC.</item>
/// <item><b>leg-4</b> — the <c>Policy:</c> value is a full URL ending
/// <c>/.well-known/security.txt</c> (the stubbed <c>Request</c> origin
/// <c>http://localhost</c>).</item>
/// <item><b>leg-5</b> — <c>Preferred-Languages: en</c> is present.</item>
/// <item><b>leg-6</b> — the <c>Hints:</c> value is non-empty.</item>
/// </list>
/// </para>
/// <para>
/// <b>No <c>src/**</c> change, no <c>PackageReference</c>, no migration,
/// no <c>.slnx</c> change</b> (a test-only unit; <c>WellKnownController</c> +
/// <c>SECURITY-VDP.md</c> from F13.U1 are **untouched**).
/// </para>
/// </summary>
public sealed class SecurityTxtResponseTests
{
    private const string SupportEmail = "support@examplium.com";
    private const string PolicySuffix = "/.well-known/security.txt";

    /// <summary>
/// Renamed from F13U2_SecurityTxtTests (F13.U2): the previous lane-coded file/class name, kept so a search for it still lands.
    /// The pinned <c>SecurityTxt_ReturnsValidFields</c> — the action returns
    /// **200** + <c>text/plain</c> with the five RFC 9116 fields (the six legs
    /// above). Harness: a hand-rolled <see cref="WellKnownController"/> with a
    /// stubbed <see cref="IOptions{CommunityOptions}"/> (<c>SupportEmail</c>
    /// set — leg-2's exact-match config) and a stubbed
    /// <see cref="Microsoft.AspNetCore.Http.HttpContext"/> (the
    /// <c>KioskControllerTests</c> <c>DefaultHttpContext</c>
    /// <c>Scheme</c>/<c>Host</c> precedent — so the <c>Policy</c> origin
    /// builds), asserting on the <see cref="ContentResult"/> directly.
    /// </summary>
    [Fact]
    public void SecurityTxt_ReturnsValidFields()
    {
        // ── leg-3 (KD1 — rewritten 2027-01-01): the configured date-time is
        //      served exactly as RFC 3339 UTC (RFC 9116 §2.5.5 — the ABNF
        //      date-time = year 2DIGIT "-" 2DIGIT "-" 2DIGIT "T" time hour
        //      minute [second] [fraction] offset makes the RFC 3339 shape a
        //      MUST; a bare yyyy-MM-dd date does not satisfy it) ────────────
        // Relative to the clock, whole seconds, +02:00 offset: never a calendar
        // literal, which would go red on its own when the date passes.
        var nowUtc = DateTimeOffset.UtcNow;
        var configured = new DateTimeOffset(nowUtc.Year, nowUtc.Month, nowUtc.Day, nowUtc.Hour, nowUtc.Minute, nowUtc.Second, TimeSpan.Zero)
            .AddMonths(6).ToOffset(TimeSpan.FromHours(2));
        var controller = Build(configured);

        var result = controller.SecurityTxt();

        // ── leg-1: 200 + text/plain ────────────────────────────────────────
        var content = Assert.IsType<ContentResult>(result);
        // The <c>Content(body, "text/plain")</c> helper produces a
        // <see cref="ContentResult"/> whose <c>StatusCode</c> is the ASP.NET
        // Core "use the framework default" sentinel (<c>null</c>) — which the
        // <c>ContentResultExecutor</c> resolves to **200** (the route is a
        // 200; the helper does not stamp an explicit <c>StatusCode</c>). Pin
        // the semantic contract (200 OK = null-or-200), not the literal 200:
        Assert.True(
            content.StatusCode is null || content.StatusCode == 200,
            $"the security.txt route must be a 200 OK (StatusCode '{(content.StatusCode?.ToString() ?? "(null = framework default)")}'); expected null (the framework default) or 200.");
        Assert.NotNull(content.ContentType);
        Assert.Contains("text/plain", content.ContentType);

        // The action shape (the <c>Content(body, "text/plain")</c> contract):
        Assert.NotNull(content.Content);
        var body = content.Content;
        Assert.False(string.IsNullOrWhiteSpace(body), "the security.txt body must not be blank (RFC 9116).");

        // ── leg-2: Contact: a non-empty mailto: (exact match for the config) ─
        var contactLine = Field(body, "Contact");
        Assert.StartsWith("mailto:", contactLine);
        Assert.Equal($"mailto:{SupportEmail}", contactLine);

        // ── leg-3 (KD1 — rewritten 2027-01-01): the configured date-time is
        //      served exactly as RFC 3339 UTC (RFC 9116 §2.5.5 — the ABNF
        //      date-time = year 2DIGIT "-" 2DIGIT "-" 2DIGIT "T" time hour
        //      minute [second] [fraction] offset makes the RFC 3339 shape a
        //      MUST; a bare yyyy-MM-dd date does not satisfy it) ────────────
        var expiresLine = Field(body, "Expires");
        // RFC 3339 UTC shape, exactly — the configured instant with a +02:00
        // offset must be served shifted to Z.
        Assert.Equal(
            configured.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss'Z'", System.Globalization.CultureInfo.InvariantCulture),
            expiresLine);
        var parsed = DateTimeOffset.TryParse(expiresLine, out var expires);
        Assert.True(parsed, $"the Expires value '{expiresLine}' must parse as an RFC 3339 date-time (RFC 9116 §2.5.5).");
        Assert.True(
            expires > DateTimeOffset.UtcNow,
            $"the Expires value '{expiresLine}' must be in the future (RFC 9116 §2.5.5 recommends an expiry that is not already past).");
        Assert.True(
            expires <= DateTimeOffset.UtcNow.AddYears(1),
            $"the Expires value '{expiresLine}' must be ≤ 1 year away (KD1 — the deployment's choice inside RFC 9116 §2.5.5's 'sooner rather than later' RECOMMENDED guidance).");

        // ── leg-4: Policy: a full URL ending /.well-known/security.txt ────
        var policyLine = Field(body, "Policy");
        // the Policy is built from the request origin (the stubbed http://localhost):
        Assert.StartsWith("http://localhost", policyLine);
        Assert.EndsWith(PolicySuffix, policyLine);

        // ── leg-5: Preferred-Languages: en ─────────────────────────────────
        Assert.Equal("en", Field(body, "Preferred-Languages"));

        // ── leg-6: Hints: non-empty ────────────────────────────────────────
        var hintsLine = Field(body, "Hints");
        Assert.False(string.IsNullOrWhiteSpace(hintsLine), "the Hints field must be non-empty.");
    }

    /// <summary>
    /// Per's decision (revised 2027-01-02): with <c>SecurityTxtExpires</c> unset, the
    /// served file still carries exactly one <c>Expires</c> line (RFC 9116
    /// §2.5.5: the field MUST always be present and MUST NOT appear more than
    /// once), and its value is already stale — not after now.
    /// </summary>
    [Fact]
    public void SecurityTxt_Unset_ServesOneStaleExpires()
    {
        var controller = Build(securityTxtExpires: null);

        var body = Assert.IsType<ContentResult>(controller.SecurityTxt()).Content!;

        var lines = body.Split('\n').Where(l => l.StartsWith("Expires:", StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.Single(lines);
        var value = Field(body, "Expires");
        Assert.Matches(@"^\d{4}-\d{2}-\d{2}T00:00:00Z$", value);
        Assert.True(DateTimeOffset.Parse(value) <= DateTimeOffset.UtcNow,
            $"the unset Expires '{value}' must already be stale.");
    }

    // ── Harness ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Build the <see cref="WellKnownController"/> with a hand-rolled
    /// <see cref="IOptions{CommunityOptions}"/> (<c>SupportEmail</c> set to
    /// the leg-2 stub, <c>SecurityTxtExpires</c> per the leg-3 stub) and a
    /// stubbed <see cref="HttpContext"/> (Scheme <c>http</c> + Host
    /// <c>localhost</c> — the <c>KioskControllerTests</c>
    /// <c>DefaultHttpContext</c> precedent — so the action's <c>Policy</c>
    /// origin builds).
    /// </summary>
    private static WellKnownController Build(DateTimeOffset? securityTxtExpires = null)
    {
        var controller = new WellKnownController(
            Options.Create(new CommunityOptions
            {
                SupportEmail = SupportEmail,
                SecurityTxtExpires = securityTxtExpires,
            }),
            new ConfigurationBuilder().Build()); // WellKnown__BaseUrl unset → Request.Host origin

        var httpContext = new DefaultHttpContext
        {
            Request =
            {
                Scheme = "http",
                Host   = new HostString("localhost"),
            },
        };
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

        return controller;
    }

    /// <summary>
/// Renamed from F13U2_SecurityTxtTests (F13.U2): the previous lane-coded file/class name, kept so a search for it still lands.
    /// Extract the value of an RFC 9116 <c>Field: value</c> line from the
    /// body. Fails the test (via <see cref="Assert.False"/>) if the field is
    /// absent — the five pinned fields are all mandatory here.
    /// </summary>
    private static string Field(string body, string name)
    {
        foreach (var line in body.Split('\n'))
        {
            var trimmed = line.TrimEnd('\r');
            if (trimmed.StartsWith($"{name}: ", StringComparison.Ordinal))
                return trimmed.Substring(name.Length + 2).Trim();
        }
        Assert.Fail($"the RFC 9116 '{name}' field is missing from the security.txt body.");
        return string.Empty; // unreachable — Assert.Fail throws
    }
}
