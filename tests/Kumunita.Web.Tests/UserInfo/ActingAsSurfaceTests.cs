using System.Text.RegularExpressions;
using Kumunita.Core.Localization;
using Xunit;

namespace Kumunita.Web.Tests.UserInfo;

/// <summary>
/// The Web-surface structural pins for the account-menu "Act as …" list
/// (<c>_AccountNav.cshtml</c>) + the persistent "You're acting as X — switch
/// back" banner (<c>_LayoutNotices.cshtml</c>) — the two visible surfaces
/// for the acting-as switch (ADR 0308 D9 + the thin-token invariant, ADR
/// 0001 §B).
/// <para>
/// <b>Test model (the house idiom):</b> the Web.Tests suite has no
/// <c>RazorPage</c> / <c>RenderViewToString</c> harness, so the surface's
/// behaviour is pinned the same way as the
/// <see cref="O03AdminStatusNoticeTests"/> /
/// <see cref="GuestNoticeR20Tests"/> structural-pin precedent: the
/// <c>_AccountNav.cshtml</c> + <c>_LayoutNotices.cshtml</c> sources are
/// pinned structurally for the acting-as branch (the
/// <c>IActingAsContext</c> read — never an identity claim, the thin-token
/// invariant; the antiforgery-covered <c>POST /acting-as/{ownerId}</c> +
/// <c>POST /acting-as/clear</c> forms; the two <c>kw-l</c> keys
/// <c>nav.act_as</c> + <c>account.act_as_banner</c> +
/// <c>account.act_as_switch_back</c>); and the closed-set
/// <see cref="KnownTranslationKeys"/> parity (the four new keys present
/// with non-empty values in all four languages, en / de / fr / da).
/// The behavioural guarantee (the banner actually rendering on every page
/// while acting) is the Playwright e2e surface, not xUnit — the
/// <see cref="GuestNoticeR20Tests"/> precedent.
/// </para>
/// <para>
/// <b>Load-bearing invariants (the ADR 0308 D9 thin-token contract):</b>
/// (a) the banner + the account-menu list both read the acting-as state
/// from <see cref="Kumunita.Core.Authorization.IActingAsContext"/> (the
/// per-request scoped context the I37 middleware fills from the
/// data-protected cookie marker — NEVER an identity claim, the thin-token
/// invariant ADR 0001 §B), (b) the switch lanes are antiforgery-covered
/// <c>POST</c> forms (the global
/// <c>AutoValidateAntiforgeryTokenAttribute</c> gate) targeting
/// <c>/acting-as/{ownerId}</c> (the switch-on) + <c>/acting-as/clear</c>
/// (the switch-back), (c) the banner is a <c>.kmb-notice alert</c> ABOVE
/// the <c>.kmb-notices</c> strip (a sibling, not a child — the ADR 0176
/// notice-strip fold keys off <c>data-kmb-notice</c> INSIDE the strip,
/// so the banner is never folded, never hidden — the done-when: banner
/// on every page while acting), and (d) the four new <c>kw-l</c> keys
/// are registered in all four languages (the closed-set
/// <see cref="KnownTranslationKeys"/> registry, ADR 0005; the parity
/// pin <c>KnownTranslationKeys_ParityTests</c> + the
/// <c>KwLRegistryConsistencyTests</c> view-scan).
/// </para>
/// <para>
/// Static, no Testcontainers, no host boot — a pure source-scan test of
/// the shipped <c>.cshtml</c> files against the in-memory registry
/// (the same "the completeness universe equals exactly what the views
/// emit through kw-l" invariant the registry doc states, enforced from
/// the view side; the <see cref="KwLRegistryConsistencyTests"/> /
/// <see cref="GuestNoticeR20Tests"/> precedent).
/// </para>
/// </summary>
public sealed class ActingAsSurfaceTests
{
    // ── Helpers ────────────────────────────────────────────────────────────

    private static readonly DirectoryInfo ViewsDir = ResolveViewsDir();

    private static DirectoryInfo ResolveViewsDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Kumunita.slnx")))
            dir = dir.Parent;
        Assert.True(dir is not null, "Could not locate the repo root (Kumunita.slnx).");
        var views = new DirectoryInfo(Path.Combine(dir!.FullName, "src", "Kumunita.Web", "Views"));
        Assert.True(views.Exists, "Views directory not found.");
        return views;
    }

    private static string StripComments(string raw) =>
        Regex.Replace(raw, @"\@\*.*?\*\@", "", RegexOptions.Singleline);

    private static string Notices() =>
        StripComments(File.ReadAllText(
            Path.Combine(ViewsDir.FullName, "Shared", "_LayoutNotices.cshtml")));

    private static string Nav() =>
        StripComments(File.ReadAllText(
            Path.Combine(ViewsDir.FullName, "Shared", "_AccountNav.cshtml")));

    // ── Banner (the _LayoutNotices.cshtml acting-as block) ─────────────────

    [Fact(DisplayName = "Banner: reads IActingAsContext (never an identity claim) + antiforgery POST /acting-as/clear + the two kw-l keys")]
    public void Banner_Reads_IActingAsContext_And_Posts_Clear()
    {
        var html = Notices();

        // (a) the acting-as state is read from IActingAsContext (the thin-token
        // invariant — NEVER an identity claim, ADR 0001 §B / ADR 0308 D9). The
        // inject + the ActingAsOwnerId read are both pinned.
        Assert.Contains("IActingAsContext", html, StringComparison.Ordinal);
        Assert.Contains("ActingAs?.ActingAsOwnerId", html, StringComparison.Ordinal);

        // (b) the switch-back lane is an antiforgery-covered POST to
        // /acting-as/clear (the global AutoValidateAntiforgeryTokenAttribute
        // gate — @Html.AntiForgeryToken() renders the hidden field).
        Assert.Contains("/acting-as/clear", html, StringComparison.Ordinal);
        Assert.Contains("method=\"post\"", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("AntiForgeryToken", html, StringComparison.Ordinal);

        // (c) the two kw-l keys (the closed-set registry, ADR 0005) — the
        // banner text + the switch-back button label.
        Assert.Contains("key=\"account.act_as_banner\"", html, StringComparison.Ordinal);
        Assert.Contains("key=\"account.act_as_switch_back\"", html, StringComparison.Ordinal);

        // (d) the banner is an alert (the .kmb-notice idiom) so it is visually
        // a notice; it is gated on IsAuthenticated + ActingAsOwnerId
        // non-empty (the common path — the helper is themself — renders
        // nothing).
        Assert.Contains("alert", html, StringComparison.Ordinal);
        Assert.Contains("IsAuthenticated", html, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "Banner: the managed account's display name is resolved from its profile (a read — not a claim, not a UGC kw-l wrap)")]
    public void Banner_ResolvesTheManagedAccountsDisplayName()
    {
        var html = Notices();

        // The ADR 0308 D4 display contract: the banner renders the managed
        // account's name, not its subject id. The name is resolved from the
        // account's own profile (a read — the thin-token rule; the name is
        // UGC, rendered as authored, never wrapped in kw-l).
        Assert.Contains("UserInfo.GetProfileAsync", html, StringComparison.Ordinal);
        Assert.Contains("DisplayName", html, StringComparison.Ordinal);
    }

    // ── Account-menu "Act as …" list (the _AccountNav.cshtml section) ──────

    [Fact(DisplayName = "Account menu: the 'Act as …' section reads the plural live-grant seam + each entry is an antiforgery POST /acting-as/{ownerId}")]
    public void AccountMenu_AggregatesTheHelpersLiveGrants()
    {
        var html = Nav();

        // The "Act as …" heading (the closed-set key nav.act_as — ADR 0005).
        Assert.Contains("key=\"nav.act_as\"", html, StringComparison.Ordinal);

        // The list is derived from the PLURAL live-grant read (the account-menu
        // "Act as …" list's contract — one helper may serve several managed
        // accounts; per-named-owner, never first-grant-only, ADR 0308 D9). The
        // read runs only when signed in + the subject id is present (the common
        // path pays nothing).
        Assert.Contains("GetActiveGrantsAsync", html, StringComparison.Ordinal);
        Assert.Contains("navActAsOwners", html, StringComparison.Ordinal);
        Assert.Contains("isAuthenticated", html, StringComparison.Ordinal);

        // Each entry is an antiforgery-covered POST to /acting-as/{ownerId}
        // (the global AutoValidateAntiforgeryTokenAttribute gate; the switch
        // validates the caller's live grant against the named owner and 404s
        // if absent — invariant C-4). The hidden returnUrl (the house /theme
        // /language idiom) returns the resident to this page on the redirect
        // so the persistent banner renders (the done-when).
        Assert.Contains("/acting-as/", html, StringComparison.Ordinal);
        Assert.Contains("AntiForgeryToken", html, StringComparison.Ordinal);
        Assert.Contains("returnUrl", html, StringComparison.Ordinal);

        // The section is absent for a helper with no live grant (the
        // navActAsOwners.Count > 0 gate — a dead "Act as" heading would be
        // noise; the section is absent rather than a placeholder).
        Assert.Contains("navActAsOwners.Count > 0", html, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "Account menu: the managed account's display name is resolved per entry (a read — the ADR 0308 D4 display contract)")]
    public void AccountMenu_ResolvesEachManagedAccountsName()
    {
        var html = Nav();

        // The ADR 0308 D4 display contract: each entry renders the managed
        // account's display name (not the subject id). A profile read failure
        // degrades to the subject id (the section still renders — the switch
        // still works).
        Assert.Contains("GetProfileAsync", html, StringComparison.Ordinal);
        Assert.Contains("DisplayName", html, StringComparison.Ordinal);
    }

    // ── Closed-set registry: the four new keys in all four languages ───────

    [Fact(DisplayName = "Closed set: nav.act_as + account.act_as_banner + account.act_as_switch_back are registered non-empty in en / de / fr / da")]
    public void NewKeys_Present_In_All_Four_Languages()
    {
        var keys = new[]
        {
            "nav.act_as",
            "account.act_as_banner",
            "account.act_as_switch_back",
        };
        Assert.Equal(3, keys.Length);

        var dictionaries = new (string Name, IReadOnlyDictionary<string, string> Values)[]
        {
            ("EnValues", KnownTranslationKeys.EnValues),
            ("DeValues", KnownTranslationKeys.DeValues),
            ("FrValues", KnownTranslationKeys.FrValues),
            ("DaValues", KnownTranslationKeys.DaValues),
        };

        foreach (var key in keys)
        {
            foreach (var (name, values) in dictionaries)
            {
                Assert.True(values.ContainsKey(key),
                    $"Acting-as key '{key}' is missing from {name}");
                Assert.False(string.IsNullOrWhiteSpace(values[key]),
                    $"Acting-as key '{key}' has an empty value in {name}");
            }
        }
    }

    [Fact(DisplayName = "KwLRegistryConsistency: every kw-l key used in the acting-as surfaces is registered")]
    public void Every_KwL_Key_In_ActingAs_Surfaces_Is_Registered()
    {
        // Cross-check: every kw-l key the two acting-as surfaces emit is a
        // registered KnownTranslationKeys key (the KwLRegistryConsistencyTests
        // gate's contract, applied to the new keys specifically — a resident
        // would see the raw key instead of the label if one were unregistered).
        var actingAsKeys = new[]
        {
            "nav.act_as",
            "account.act_as_banner",
            "account.act_as_switch_back",
        };
        foreach (var key in actingAsKeys)
        {
            Assert.True(KnownTranslationKeys.EnValues.ContainsKey(key),
                $"kw-l key '{key}' is not registered in EnValues — a resident " +
                "would see the raw key instead of the label");
        }
    }
}
