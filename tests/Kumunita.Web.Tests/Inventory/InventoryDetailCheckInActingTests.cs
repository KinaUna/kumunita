using System.Security.Claims;
using Kumunita.Core;
using Kumunita.Core.Authorization;
using Kumunita.Core.Identity;
using Kumunita.Core.Inventory;
using Kumunita.Core.UserInfo;
using Kumunita.Web.Controllers;
using Kumunita.Web.Models;
using Kumunita.Web.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using NSubstitute;
using Xunit;
using ClaimTypes = Kumunita.Core.Identity.ClaimTypes;

namespace Kumunita.Web.Tests.Inventory;

/// <summary>
/// H01b (IMPROVE-SOCIETY round 5, HD1) — the inventory detail page's
/// check-in (Return) affordance while acting: the controller resolves the
/// editor through the one shared <see cref="EditorSubject"/> helper (never a
/// per-controller copy) and the view's <see cref="InventoryDetailViewModel.CanCheckIn"/>
/// flag drives the Return form. Pins: acting as Ingrid with a live
/// <c>inventory.checkout</c> grant, her open loan shows Return; not acting,
/// the helper does not see Return on Ingrid's loan.
/// </summary>
public sealed class InventoryDetailCheckInActingTests
{
    // ── 1 — acting as Ingrid, her loan shows Return ──────────────────────

    [Fact(DisplayName = "Detail: acting as Ingrid, her open loan shows the Return action")]
    public async Task Detail_ActingAsIngrid_HerLoanShowsReturn()
    {
        var (controller, _) = Build(actingAs: "subj-ingrid");

        var result = await controller.Detail("inv-item-1");
        var view = Assert.IsType<ViewResult>(result);
        var vm = Assert.IsType<InventoryDetailViewModel>(view.ViewData.Model);

        Assert.True(vm.CanCheckIn);
    }

    // ── 2 — not acting, the helper can't return Ingrid's loan ────────────

    [Fact(DisplayName = "Detail: not acting, the helper does not see Return on Ingrid's loan")]
    public async Task Detail_NotActing_HelperDoesNotSeeReturn()
    {
        var (controller, _) = Build(actingAs: null);

        var result = await controller.Detail("inv-item-1");
        var view = Assert.IsType<ViewResult>(result);
        var vm = Assert.IsType<InventoryDetailViewModel>(view.ViewData.Model);

        Assert.False(vm.CanCheckIn);
    }

    // ── harness ──────────────────────────────────────────────────────────

    /// <summary>
    /// Builds the controller over NSubstitute seams: the item is held by
    /// Ingrid (the open loan's recorded borrower), the helper's grant carries
    /// <c>inventory.checkout</c> (the scope-enforcing <see
    /// cref="IActingAuthorship.ResolveAsync"/> path resolves in scope while
    /// acting), and the acting-as marker is the shared
    /// <see cref="ActingAsContext"/>.
    /// </summary>
    private static (InventoryController Controller, ActingAsContext Ctx) Build(string? actingAs)
    {
        var inventory = Substitute.For<IInventoryService>();
        var item = new InventoryItem
        {
            Id = "inv-item-1",
            Name = "Ladder",
            OwnerKind = "community",
            AuthorId = "subj-ingrid",
            CurrentHolderId = "subj-ingrid",
            Created = new DateTimeOffset(2026, 9, 1, 9, 0, 0, TimeSpan.Zero),
        };
        inventory.GetItemAsync("inv-item-1", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(item);
        inventory.GetHistoryAsync("inv-item-1", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new List<InventoryCheckout>
            {
                new()
                {
                    Id = "co-1",
                    ItemId = "inv-item-1",
                    BorrowerId = "subj-ingrid",
                    CheckedOutAt = new DateTimeOffset(2026, 9, 2, 9, 0, 0, TimeSpan.Zero),
                    CheckedInAt = null,
                },
            });

        var userInfo = Substitute.For<IUserInfoService>();
        userInfo.GetProfileAsync(Arg.Any<string>()).Returns((Profile?)null);
        // The live grant carries inventory.checkout — the scope-enforcing
        // render path (ForAsync → ResolveAsync → CanActForAsync) resolves in
        // scope while acting.
        userInfo.CanActForAsync("subj-helper", "subj-ingrid", Arg.Any<string>()).Returns(true);

        var profileSettings = Substitute.For<IProfileSettingsService>();
        profileSettings.GetComponentsAsync(true).Returns(new List<Component>());

        var ctx = new ActingAsContext();
        ctx.SetActingAs(actingAs);
        var editorSubject = new EditorSubject(new ActingAuthorship(ctx, userInfo), ctx);

        var controller = new InventoryController(inventory, userInfo, profileSettings, editorSubject);
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var claims = new List<Claim>
        {
            new(ClaimTypes.Subject, "subj-helper"),
        };
        controller.ControllerContext.HttpContext.User =
            new ClaimsPrincipal(new ClaimsIdentity(claims, authenticationType: "test"));

        controller.TempData = new TempDataDictionary(new DefaultHttpContext(), new NoOpTempDataProvider());
        return (controller, ctx);
    }

    private sealed class NoOpTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object?> LoadTempData(HttpContext context) => new Dictionary<string, object?>();
        public void SaveTempData(HttpContext context, IDictionary<string, object?> values) { }
    }
}