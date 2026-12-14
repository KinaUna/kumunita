using System.Text.RegularExpressions;
using Kumunita.Core.Localization;
using Xunit;

namespace Kumunita.Web.Tests.Identity;

/// <summary>
/// The Web-surface structural pins for the managed-account request lane's two
/// views (IMPROVE-SOCIETY I39 — ADR 0308 D2): <c>Views/ManagedAccounts/
/// RequestForm.cshtml</c> (the resident's request form — the name + the consent
/// attestation checkbox) and <c>Views/ManagedAccounts/
/// AdminManagedAccounts.cshtml</c> (the <c>/admin/managed-accounts</c> queue —
/// the pending rows, the narrowable scope checkboxes, the decline forms, the
/// helpers + renewal-dates table).
/// <para>
/// <b>Test model (the house idiom):</b> the Web.Tests suite has no
/// <c>RazorPage</c> / <c>RenderViewToString</c> harness, so the surfaces'
/// behaviour is pinned structurally (the <see cref="ActingAsSurfaceTests"/> /
/// <c>AdminGuestsControllerTests</c> precedent): the consent checkbox is a
/// real <c>name="ConsentAttested"</c> input (the <c>AddChildForm.GuardianConsent</c>
/// precedent — the controller checks it explicitly), the approve / decline forms
/// are antiforgery-covered POSTs targeting the queue's actions, and the
/// closed-set <see cref="KnownTranslationKeys"/> parity (the <c>managed.*</c>
/// keys present with non-empty values in all four languages).
/// </para>
/// </summary>
public sealed class ManagedAccountsSurfaceTests
{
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

    private static string RequestForm() =>
        StripComments(File.ReadAllText(
            Path.Combine(ViewsDir.FullName, "ManagedAccounts", "RequestForm.cshtml")));

    private static string AdminQueue() =>
        StripComments(File.ReadAllText(
            Path.Combine(ViewsDir.FullName, "ManagedAccounts", "AdminManagedAccounts.cshtml")));

    [Fact(DisplayName = "Request form: the consent attestation checkbox + the antiforgery POST to the request lane")]
    public void Request_Form_Carries_The_Consent_Checkbox_And_Antiforgery()
    {
        var html = RequestForm();

        // The consent attestation is a real checkbox input (the controller
        // checks it explicitly — the AddChildForm.GuardianConsent precedent).
        Assert.Contains("name=\"ConsentAttested\"", html, StringComparison.Ordinal);
        Assert.Contains("type=\"checkbox\"", html, StringComparison.OrdinalIgnoreCase);

        // The form is antiforgery-covered and posts to the request lane.
        Assert.Contains("AntiForgeryToken", html, StringComparison.Ordinal);
        Assert.Contains("/managed-accounts/request", html, StringComparison.Ordinal);

        // The closed-set keys the form binds (the registry parity below closes
        // the loop — these are the view-side bindings).
        Assert.Contains("key=\"managed.request.title\"", html, StringComparison.Ordinal);
        Assert.Contains("key=\"managed.request.consent_checkbox\"", html, StringComparison.Ordinal);
        Assert.Contains("key=\"managed.request.submit\"", html, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "Admin queue: the approve scope checkboxes + the decline form + the helpers table")]
    public void Admin_Queue_Carries_The_Approve_Checkboxes_Decline_And_Helpers_Table()
    {
        var html = AdminQueue();

        // The approve form posts the scope checkboxes (the narrowable lever —
        // each checkbox's value is the closed helper vocabulary's action id).
        Assert.Contains("name=\"scope\"", html, StringComparison.Ordinal);
        Assert.Contains("/admin/managed-accounts/", html, StringComparison.Ordinal);
        Assert.Contains("AntiForgeryToken", html, StringComparison.Ordinal);

        // The decline form + the helpers table (the renewal-date column).
        Assert.Contains("managed.admin.decline", html, StringComparison.Ordinal);
        Assert.Contains("managed.admin.helpers_renewal", html, StringComparison.Ordinal);
        Assert.Contains("managed.admin.approve", html, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "The managed.* closed kw-l set is present, non-empty, in en/de/fr/da")]
    public void Managed_Keys_ArePresent_NonEmpty_In_All_Four_Languages()
    {
        // The closed set the two views bind (the request form + the admin
        // queue) — the registry must carry every key, non-empty, in all four
        // languages (the KwLRegistryConsistencyTests view-scan closes the loop
        // from the view side; this pin closes it from the registry side).
        var keys = new[]
        {
            "managed.request.title",
            "managed.request.lede",
            "managed.request.name_label",
            "managed.request.name_hint",
            "managed.request.consent_checkbox",
            "managed.request.submit",
            "managed.request.submitted",
            "managed.request.guide_link",
            "managed.admin.title",
            "managed.admin.lede",
            "managed.admin.empty",
            "managed.admin.requested_person",
            "managed.admin.requested_by",
            "managed.admin.approve",
            "managed.admin.decline",
            "managed.admin.helpers_title",
            "managed.admin.helpers_lede",
            "managed.admin.helpers_empty",
            "managed.admin.helpers_owner",
            "managed.admin.helpers_renewal",
            "managed.admin.helpers_scope",
            "managed.scope.read",
            "managed.scope.rsvp",
            "managed.scope.post",
            "managed.scope.reply",
            "managed.scope.comment",
            "managed.scope.react",
            "managed.scope.message",
            "managed.scope.inventory_checkout",
            "managed.scope.unknown",
            "validation.managed_consent",
            "validation.signin_managed_request",
        };

        var registries = new (string Name, IReadOnlyDictionary<string, string> Dict)[]
        {
            ("en", KnownTranslationKeys.EnValues),
            ("de", KnownTranslationKeys.DeValues),
            ("fr", KnownTranslationKeys.FrValues),
            ("da", KnownTranslationKeys.DaValues),
        };

        foreach (var (name, dict) in registries)
        {
            foreach (var key in keys)
            {
                Assert.True(dict.ContainsKey(key), $"'{name}' registry missing '{key}'.");
                Assert.False(string.IsNullOrWhiteSpace(dict[key]), $"The '{key}' value in '{name}' must be non-empty.");
            }
        }
    }
}