using System.Text.RegularExpressions;
using Kumunita.Core.Localization;
using Xunit;

namespace Kumunita.Web.Tests.Notifications;

/// <summary>
/// The inbox's helper-copy surface (ADR 0308, FD6): a notification written
/// as a copy for a helper of a managed account's inbound row carries
/// <see cref="Kumunita.Core.Notifications.Notification.OnBehalfOfId"/> =
/// the managed account. The inbox row must say "for {name}" (the managed
/// account's display name, resolved at read time) and offer a "Switch to
/// {name}" action posting to <c>/acting-as/{ownerId}</c> with a return URL
/// to the item; a row without <see cref="Kumunita.Core.Notifications.Notification.OnBehalfOfId"/>
/// renders exactly as before.
/// <para>
/// <b>Test model:</b> the Web.Tests suite has no Razor render harness, so
/// the view is pinned structurally (the <c>ActingAsSurfaceTests</c> idiom):
/// the comment-stripped <c>Views/Notifications/Index.cshtml</c> source is
/// pinned for the <c>OnBehalfOfId</c> gate, the two server-resolved
/// <c>notifications.for</c> / <c>notifications.switch_to</c> templates, the
/// antiforgery-covered POST form to <c>/acting-as/{ownerId}</c> with a
/// <c>returnUrl</c> to the item's <c>LinkPath</c>, and that the managed
/// account's display name — never its subject id — is interpolated into
/// the label. The controller's name-map enrichment is pinned separately
/// against the real-store <see cref="NotificationsControllerTests"/>
/// harness.
/// </para>
/// </summary>
public sealed class OnBehalfOfInboxTests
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

    private static string InboxView() =>
        StripComments(File.ReadAllText(
            Path.Combine(ViewsDir.FullName, "Notifications", "Index.cshtml")));

    [Fact(DisplayName = "Inbox: a helper-copy row (OnBehalfOfId) shows 'for {name}' with the resolved display name, never the subject id")]
    public void HelperCopyRow_Shows_For_Name_From_The_Name_Map()
    {
        var html = InboxView();

        // The gate: the label renders only for a helper-copy row.
        Assert.Contains("n.OnBehalfOfId", html, StringComparison.Ordinal);

        // The display name comes from the controller's read-time name map
        // (the todo.assign enrichment precedent — the view never resolves
        // names itself), and the label renders the resolved name only: the
        // {0} substitution reads onBehalfOfName, never the raw subject id.
        // (The id itself is legitimate only as the /acting-as/{ownerId}
        // URL segment — an address, not a label.)
        Assert.Contains("Model.OnBehalfOfDisplayNames", html, StringComparison.Ordinal);
        Assert.Contains(".Replace(\"{0}\", onBehalfOfName)", html, StringComparison.Ordinal);

        // The "for {name}" template is server-resolved in the viewer's
        // language (the kw-l TagHelper can't substitute a {0} slot) from
        // the closed-set key.
        Assert.Contains("notifications.for", html, StringComparison.Ordinal);
        Assert.Contains("GetAsync(\"notifications.for\"", html, StringComparison.Ordinal);

        // The label degrades to nothing when the name could not be
        // resolved (a missing profile is a display gap, never a raw id).
        Assert.Contains("TryGetValue", html, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "Inbox: a helper-copy row offers a Switch-to action posting to /acting-as/{ownerId} with a returnUrl to the item")]
    public void HelperCopyRow_Offers_Switch_To_Action_To_The_Item()
    {
        var html = InboxView();

        // The switch-on lane (ADR 0308 D9): an antiforgery-covered POST to
        // /acting-as/{ownerId} carrying the owner id + a returnUrl — the
        // switch re-validates the live grant, so no new authorization is
        // needed on this form.
        Assert.Contains("/acting-as/", html, StringComparison.Ordinal);
        Assert.Contains("method=\"post\"", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("AntiForgeryToken", html, StringComparison.Ordinal);
        Assert.Contains("returnUrl", html, StringComparison.Ordinal);
        Assert.Contains("name=\"returnUrl\"", html, StringComparison.Ordinal);

        // The return URL lands the helper back on the item the row is
        // about — the stored LinkPath (a same-origin relative path).
        Assert.Contains("n.LinkPath", html, StringComparison.Ordinal);

        // The button label is the server-resolved closed-set template with
        // the display name substituted.
        Assert.Contains("notifications.switch_to", html, StringComparison.Ordinal);
        Assert.Contains("GetAsync(\"notifications.switch_to\"", html, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "Closed set: notifications.for + notifications.switch_to are registered non-empty in en / de / fr / da")]
    public void NewKeys_Present_In_All_Four_Languages()
    {
        var keys = new[]
        {
            "notifications.for",
            "notifications.switch_to",
        };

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
                    $"Helper-copy inbox key '{key}' is missing from {name}");
                Assert.False(string.IsNullOrWhiteSpace(values[key]),
                    $"Helper-copy inbox key '{key}' has an empty value in {name}");
                // The {0} slot carries the managed account's display name —
                // every language's value must keep the placeholder.
                Assert.Contains("{0}", values[key], StringComparison.Ordinal);
            }
        }
    }
}
