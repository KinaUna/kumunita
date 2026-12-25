using Kumunita.Core.UserInfo;
using Kumunita.Web.Views.Shared;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Xunit;

namespace Kumunita.Web.Tests.Byline;

/// <summary>
/// G15 (item 4) — the no-id / no-"via"-label contract proven against
/// <b>actual rendered HTML</b>, not source-level view-model pins.
/// <para>
/// The G09a <c>ViaHelperLabelPartialTests</c> pins are source-only (the Web
/// suite has no render harness — its house idiom, recorded there). This class
/// renders the real <c>_ViaHelper.cshtml</c> (the compiled
/// <c>RazorPage&lt;ViaHelperLabelModel&gt;</c> the <c>Kumunita.Web</c> assembly
/// carries) to an HTML string and asserts on it:
/// </para>
/// <list type="number">
/// <item><b>Resolved helper → the name, not the id.</b> A resolved profile
///       renders the helper's display name; the raw subject id never appears
///       in the HTML.</item>
/// <item><b>No profile → no label AND no id.</b> The GD4 / ADR 0308 D1
///       erasure case: the <c>ActedById</c> id has no resolvable profile row
///       (e.g. tombstoned to <c>deleted:…</c>), so the HTML carries <b>neither</b>
///       a raw id <b>nor</b> a "via" label — the text of the row (rendered by
///       the calling surface, not this partial) is the only thing kept.</item>
/// <item><b>No acting-as → no label.</b> The common path (<c>ActedById</c>
///       null) renders nothing — byte-identical to the pre-label shape.</item>
/// </list>
/// <para>
/// This is the rendered-page verification the plan's G09a done-when asked for
/// (the ADR 0308 D4 render-test shape — "render the helper's label, no raw id"),
/// now honoured against real HTML rather than the source pins that stand in for it.
/// </para>
/// </summary>
public sealed class ViaHelperRenderedHtmlTests
{
    // ── The minimal render harness ───────────────────────────────────────────
    // Renders the compiled _ViaHelper RazorPage<ViaHelperLabelModel> to an HTML
    // string. The partial is pure (a gate + one GetProfileAsync read + a
    // conditional span), so it needs no host: only the [HtmlInject] IUserInfoService
    // (set directly — the framework's @inject resolution is what we are
    // deliberately not depending on) and the RazorPage base services.

    private static Type FindViaHelperPageType()
    {
        var pageType = typeof(ViaHelperLabelModel).Assembly.GetTypes()
            .FirstOrDefault(t => t.IsSubclassOf(typeof(RazorPage<ViaHelperLabelModel>)));
        Assert.True(pageType is not null, "the compiled _ViaHelper RazorPage<ViaHelperLabelModel> was not found in the Kumunita.Web assembly.");
        return pageType!;
    }

    private static async Task<string> RenderViaHelperHtmlAsync(
        ViaHelperLabelModel model,
        IUserInfoService userInfo)
    {
        var pageType = FindViaHelperPageType();
        var page = (RazorPage<ViaHelperLabelModel>)Activator.CreateInstance(pageType, nonPublic: true)!;

        // A minimal DI provider so the partial's only [HtmlInject] dependency
        // (IUserInfoService) resolves — via the ViewContext's HttpContext (the
        // framework's @inject resolution source).
        // AddControllersWithViews registers the real IModelMetadataProvider
        // (DataAnnotations) that the ViewDataDictionary.Model setter needs, and
        // gives the partial's @inject IUserInfoService a resolution source.
        var services = new ServiceCollection();
        services.AddSingleton<IUserInfoService>(userInfo);
        services.AddControllersWithViews();
        var provider = services.BuildServiceProvider();

        using var writer = new StringWriter();
        var mdProvider = provider.GetRequiredService<Microsoft.AspNetCore.Mvc.ModelBinding.IModelMetadataProvider>();
        var viewData = new ViewDataDictionary<ViaHelperLabelModel>(mdProvider, new ModelStateDictionary());
        viewData.Model = model;
        var httpContext = new DefaultHttpContext();
        httpContext.RequestServices = provider;
        // A partial is not an IView (ViewContext.View is for full pages and is
        // not required for a partial) — set only Writer / ViewData / HttpContext.
        var viewContext = new ViewContext
        {
            Writer = writer,
            ViewData = viewData,
            HttpContext = httpContext,
        };

        // RazorPageBase.ViewData / ViewContext / HtmlEncoder are settable (the
        // generated RazorPage's members are internal/protected — reflected).
        // Set BOTH ViewData and ViewContext: the partial's get_Model() reads
        // RazorPageBase.ViewData, not ViewContext.ViewData.
        var vdProp = FindProp(pageType, "ViewData");
        if (vdProp is not null && vdProp.CanWrite) { vdProp.SetValue(page, viewData); }
        var vcProp = FindProp(pageType, "ViewContext");
        if (vcProp is not null && vcProp.CanWrite) { vcProp.SetValue(page, viewContext); }
        var encProp = FindProp(pageType, "HtmlEncoder");
        if (encProp is not null && encProp.CanWrite) { encProp.SetValue(page, System.Text.Encodings.Web.HtmlEncoder.Default); }
        // The @inject IUserInfoService (the partial's only injected dependency) —
        // also set directly, in case the generated code reads the property rather
        // than resolving it from HttpContext.
        var userProp = FindProp(pageType, "UserInfo");
        if (userProp is not null && userProp.CanWrite) { userProp.SetValue(page, userInfo); }

        await page.ExecuteAsync();
        return writer.ToString();
    }

    private static System.Reflection.PropertyInfo? FindProp(Type type, string name)
    {
        // Both Public and NonPublic: ViewContext/HtmlEncoder/UserInfo are
        // declared with mixed accessibility across the RazorPage hierarchy.
        for (var t = type; t is not null; t = t.BaseType)
        {
            var p = t.GetProperty(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (p is not null) return p;
        }
        return null;
    }

    private static IUserInfoService UserInfoReturning(Profile? profile)
    {
        var userInfo = Substitute.For<IUserInfoService>();
        userInfo.GetProfileAsync(Arg.Any<string>()).Returns(profile);
        return userInfo;
    }

    private static Profile Profile(string displayName) =>
        new() { SubjectId = "u-helper", DisplayName = displayName };

    // ── The three rendered-HTML contracts ─────────────────────────────────────

    [Fact(DisplayName = "G15: rendered — a resolved helper renders its NAME, and the raw subject id is never in the HTML")]
    public async Task Rendered_ResolvesName_NotTheId()
    {
        var model = new ViaHelperLabelModel("u-author", "u-helper");
        var html = await RenderViaHelperHtmlAsync(model, UserInfoReturning(Profile("Per Hansen")));

        // The label renders the resolved display name…
        Assert.Contains("via", html);
        Assert.Contains("Per Hansen", html);
        // …and the raw subject id (the helper's own id) is NOT in the HTML.
        Assert.DoesNotContain("u-helper", html);
        Assert.DoesNotContain("u-author", html);
    }

    [Fact(DisplayName = "G15: rendered — no profile row means NO 'via' label and NO raw id in the HTML (the erasure/no-id claim)")]
    public async Task Rendered_NoProfile_NoLabelAndNoId()
    {
        // The GD4 / ADR 0308 D1 erasure case: the ActedById id has no resolvable
        // profile row (e.g. tombstoned to "deleted:…"), so the partial renders
        // nothing — neither the raw id nor a "via" label.
        var model = new ViaHelperLabelModel("u-author", "u-tombstoned-helper");
        var html = await RenderViaHelperHtmlAsync(model, UserInfoReturning(null));

        Assert.DoesNotContain("via", html, System.StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("u-tombstoned-helper", html);
        Assert.DoesNotContain("u-author", html);
        Assert.DoesNotContain("deleted:", html);
    }

    [Fact(DisplayName = "G15: rendered — a blank display name (resolved but empty) still renders no label and no id")]
    public async Task Rendered_BlankName_NoLabelAndNoId()
    {
        var model = new ViaHelperLabelModel("u-author", "u-helper");
        var html = await RenderViaHelperHtmlAsync(model, UserInfoReturning(Profile("   ")));

        Assert.DoesNotContain("via", html, System.StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("u-helper", html);
        Assert.DoesNotContain("u-author", html);
    }

    [Fact(DisplayName = "G15: rendered — the common path (ActedById null) renders nothing: no label, no id")]
    public async Task Rendered_NoActingAs_NoLabel()
    {
        var model = new ViaHelperLabelModel("u-author", null);
        var html = await RenderViaHelperHtmlAsync(model, UserInfoReturning(null));

        Assert.DoesNotContain("via", html, System.StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("u-author", html);
    }

    [Fact(DisplayName = "G15: rendered — ActedById equal to the author's own id (self-acting) renders nothing")]
    public async Task Rendered_SelfActing_NoLabel()
    {
        // ViaHelperLabel.IsViaHelper is false when ActedById == the author's id
        // (the author is themself, ADR 0308 D9) — the partial renders nothing.
        var model = new ViaHelperLabelModel("u-author", "u-author");
        var html = await RenderViaHelperHtmlAsync(model, UserInfoReturning(Profile("Ingrid")));

        Assert.DoesNotContain("via", html, System.StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("u-author", html);
        Assert.DoesNotContain("Ingrid", html);
    }
}
