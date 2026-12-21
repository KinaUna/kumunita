using System.Reflection;
using System.Security.Claims;
using Kumunita.Core.Authorization;
using Kumunita.Core.Identity;
using Kumunita.Core.UserInfo;
using Kumunita.Web.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using NSubstitute;
using Xunit;

namespace Kumunita.Web.Tests.Identity;

/// <summary>
/// The admin queue's form actions, taken <b>as rendered in the view</b>
/// (ADR 0308 D2 — the GlobalAdmin queue). The Web.Tests suite has no Razor
/// render harness, so "as rendered" means the <c>action="..."</c> attribute
/// parsed from <c>Views/ManagedAccounts/AdminManagedAccounts.cshtml</c>,
/// Razor placeholder and all. Each action is resolved against the
/// <see cref="ManagedAccountsController"/>'s actual route templates
/// (class-level <c>[Route]</c> + method-level <c>[HttpPost]</c>) — a form
/// posting to a path with no matching template would 405 in production —
/// and the resolved action is invoked against a substituted Core seam,
/// asserting the write lands (the approve / decline / data-request
/// completion). A hand-built POST to a hand-typed URL does not count: the
/// path under test is the view's own.
/// </summary>
public sealed class ManagedAccountsQueueFormRoutingTests
{
    private const string Admin = "admin-managed-queue-001";
    private const string ProbeId = "req-probe-1";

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

    private sealed class NoOpTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object?> LoadTempData(HttpContext context) =>
            new Dictionary<string, object?>();
        public void SaveTempData(HttpContext context, IDictionary<string, object?> values)
        {
            // no-op — the assertion target is the Core seam call log, not the bag
        }
    }

    private static (ManagedAccountsController controller, IManagedAccountService managed) Build()
    {
        var managed = Substitute.For<IManagedAccountService>();
        var userInfo = Substitute.For<IUserInfoService>();
        userInfo.GetProfileAsync(Arg.Any<string>()).Returns((Profile?)null);
        var actingAs = Substitute.For<IActingAsContext>();
        actingAs.ActingAsOwnerId.Returns((string?)null);

        var controller = new ManagedAccountsController(managed, userInfo, actingAs);
        var httpContext = new DefaultHttpContext();
        httpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
            new[]
            {
                new Claim(Kumunita.Core.Identity.ClaimTypes.Subject, Admin),
                new Claim(Kumunita.Core.Identity.ClaimTypes.Role, Roles.GlobalAdmin),
            },
            authenticationType: "test"));
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
        controller.TempData = new TempDataDictionary(httpContext, new NoOpTempDataProvider());
        return (controller, managed);
    }

    /// <summary>
    /// Every POST form in the queue view, in source order, with its
    /// <c>action</c> attribute verbatim (Razor <c>@row.Id</c> placeholders
    /// intact) and the preceding <c>@kw-l</c> submit label that identifies it.
    /// </summary>
    private static IReadOnlyList<string> RenderedFormActions()
    {
        var raw = File.ReadAllText(Path.Combine(ViewsDir.FullName, "ManagedAccounts", "AdminManagedAccounts.cshtml"));
        var stripped = System.Text.RegularExpressions.Regex.Replace(raw, @"\@\*.*?\*\@", "", System.Text.RegularExpressions.RegexOptions.Singleline);
        var matches = System.Text.RegularExpressions.Regex.Matches(
            stripped, "<form\\s[^>]*?method=\"post\"[^>]*?action=\"([^\"]+)\"",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        Assert.NotEmpty(matches);
        return matches.Cast<System.Text.RegularExpressions.Match>().Select(m => m.Groups[1].Value).ToArray();
    }

    /// <summary>
    /// Resolves a concrete form action path against the controller's route
    /// templates, returning the method it would dispatch to (or null — the
    /// 405 case). The class-level <c>[Route]</c> prefix composes with the
    /// method-level <c>[HttpPost]</c> template, exactly as the router does.
    /// </summary>
    private static MethodInfo? ResolvePostAction(string concretePath)
    {
        var prefix = typeof(ManagedAccountsController)
            .GetCustomAttribute<RouteAttribute>()?.Template ?? string.Empty;
        foreach (var method in typeof(ManagedAccountsController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
        {
            var httpPost = method.GetCustomAttribute<HttpPostAttribute>();
            if (httpPost is null)
                continue;
            var template = string.Concat(prefix, "/", httpPost.Template).Trim('/');
            var segments = template.Split('/');
            var actual = concretePath.Trim('/').Split('/');
            if (segments.Length != actual.Length)
                continue;
            var matches = true;
            foreach (var (want, got) in System.Linq.Enumerable.Zip(segments, actual))
            {
                if (want.StartsWith("{") && want.EndsWith("}"))
                    continue; // route parameter — any single segment
                if (!string.Equals(want, got, StringComparison.OrdinalIgnoreCase))
                {
                    matches = false;
                    break;
                }
            }
            if (matches)
                return method;
        }
        return null;
    }

    private static string Concrete(string action) => action.Replace("@row.Id", ProbeId, StringComparison.Ordinal);

    /// <summary>
    /// The approve form as rendered (the first POST in the view) resolves to
    /// <see cref="ManagedAccountsController.Approve"/> and, submitted with
    /// the scope the checkboxes carry, lands the write on the Core seam —
    /// the account + grant the approve creates (ADR 0308 D2).
    /// </summary>
    [Fact]
    public async Task Rendered_Approve_Form_Resolves_And_Lands_The_Approve()
    {
        var (controller, managed) = Build();
        managed.ApproveAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyCollection<string>?>())
            .Returns(Task.CompletedTask);

        var actions = RenderedFormActions();
        var action = Assert.Single(actions, a => a.EndsWith("/approve", StringComparison.Ordinal));
        var method = ResolvePostAction(Concrete(action));
        Assert.NotNull(method);
        Assert.Equal(nameof(ManagedAccountsController.Approve), method.Name);

        var result = await (Task<IActionResult>)method.Invoke(controller, new object?[] { ProbeId, new[] { HelperScope.HelperActionId.Message } })!;
        Assert.IsType<RedirectToActionResult>(result);
        // The controller translates the posted (kept) set to the Core seam's
        // removed set: preset minus `message`.
        await managed.Received(1).ApproveAsync(
            ProbeId, Admin, Arg.Is<IReadOnlyCollection<string>?>(removed => removed != null
                && removed.Count == HelperScope.Preset.Count - 1
                && !removed.Contains(HelperScope.HelperActionId.Message)));
    }

    /// <summary>
    /// The decline form as rendered resolves to
    /// <see cref="ManagedAccountsController.Decline"/> and lands the write on
    /// the Core seam (decline creates nothing — the seam's own contract).
    /// </summary>
    [Fact]
    public async Task Rendered_Decline_Form_Resolves_And_Lands_The_Decline()
    {
        var (controller, managed) = Build();
        managed.DeclineAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(Task.CompletedTask);

        var action = Assert.Single(RenderedFormActions(), a => a.EndsWith("/decline", StringComparison.Ordinal));
        var method = ResolvePostAction(Concrete(action));
        Assert.NotNull(method);
        Assert.Equal(nameof(ManagedAccountsController.Decline), method.Name);

        var result = await (Task<IActionResult>)method.Invoke(controller, new object?[] { ProbeId })!;
        Assert.IsType<RedirectToActionResult>(result);
        await managed.Received(1).DeclineAsync(ProbeId, Admin);
    }

    /// <summary>
    /// The data-request export form as rendered resolves to
    /// <see cref="ManagedAccountsController.CompleteDataActionExport"/> and
    /// serves the archive the Core completion returns.
    /// </summary>
    [Fact]
    public async Task Rendered_DataRequest_Export_Form_Resolves_And_Serves_The_Archive()
    {
        var (controller, managed) = Build();
        var archive = new MemoryStream(new byte[] { 0x50, 0x4B, 0x03, 0x04 });
        managed.CompleteDataActionAsync(ProbeId, Admin)
            .Returns(Task.FromResult(new ManagedDataRequestCompletion(ManagedDataRequestKind.Export, archive)));

        var action = Assert.Single(RenderedFormActions(), a => a.EndsWith("/export", StringComparison.Ordinal));
        var method = ResolvePostAction(Concrete(action));
        Assert.NotNull(method);
        Assert.Equal(nameof(ManagedAccountsController.CompleteDataActionExport), method.Name);

        var result = await (Task<IActionResult>)method.Invoke(controller, new object?[] { ProbeId })!;
        Assert.IsType<FileStreamResult>(result);
        await managed.Received(1).CompleteDataActionAsync(ProbeId, Admin);
    }

    /// <summary>
    /// The data-request delete form as rendered resolves to
    /// <see cref="ManagedAccountsController.CompleteDataActionDelete"/> and
    /// lands the completion on the Core seam.
    /// </summary>
    [Fact]
    public async Task Rendered_DataRequest_Delete_Form_Resolves_And_Lands_The_Completion()
    {
        var (controller, managed) = Build();
        managed.CompleteDataActionAsync(ProbeId, Admin)
            .Returns(Task.FromResult(new ManagedDataRequestCompletion(ManagedDataRequestKind.Delete, null)));

        var action = Assert.Single(RenderedFormActions(), a => a.EndsWith("/delete", StringComparison.Ordinal));
        var method = ResolvePostAction(Concrete(action));
        Assert.NotNull(method);
        Assert.Equal(nameof(ManagedAccountsController.CompleteDataActionDelete), method.Name);

        var result = await (Task<IActionResult>)method.Invoke(controller, new object?[] { ProbeId })!;
        Assert.IsType<RedirectToActionResult>(result);
        await managed.Received(1).CompleteDataActionAsync(ProbeId, Admin);
    }
}
