using System.Security.Claims;
using Kumunita.Core.Identity;
using Kumunita.Core.UserInfo;
using Kumunita.Web.Controllers;
using Kumunita.Web.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using NSubstitute;
using Xunit;

namespace Kumunita.Web.Tests.Identity;

/// <summary>
/// The <see cref="ManagedAccountsController"/> Web-boundary seam tests
/// (IMPROVE-SOCIETY I39 — the managed-account request lane, ADR 0308 D2: the
/// resident request form + the <c>/admin/managed-accounts</c> GlobalAdmin
/// queue). Mirrors <see cref="AdminGuestsControllerTests"/> exactly: the
/// <see cref="IManagedAccountService"/> seam is substituted with NSubstitute
/// (the controller delegates every write to the single Core lane — the audit
/// rows are the service's), and the controller is tested as the thin seam over
/// that lane. The pins: the request form's consent attestation is checked
/// explicitly (the <c>AddChildForm.GuardianConsent</c> precedent — a bare
/// <c>[Required]</c> on a bool accepts <c>false</c>), the requester id is
/// minted from the signed-in principal (never a form field), the queue's
/// approve / decline actions record the acting GlobalAdmin's id, the
/// GlobalAdmin gate is carried as <c>[Authorize(Roles = GlobalAdmin)]</c> on
/// the queue actions, and the resolved-row / bad-scope failures land on the
/// error surface, never a 500.
/// </summary>
public class ManagedAccountsControllerTests
{
    private const string Requester = "requester-001";
    private const string Admin = "admin-managed-001";

    private sealed class NoOpTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object?> LoadTempData(HttpContext context) =>
            new Dictionary<string, object?>();
        public void SaveTempData(HttpContext context, IDictionary<string, object?> values)
        {
            // no-op — the assertion target is the redirect / the call log, not the bag
        }
    }

    private static (ManagedAccountsController controller, IManagedAccountService managed, IUserInfoService userInfo) Build(
        string? subjectId = Requester)
    {
        var managed = Substitute.For<IManagedAccountService>();
        var userInfo = Substitute.For<IUserInfoService>();
        userInfo.GetProfileAsync(Arg.Any<string>()).Returns((Kumunita.Core.UserInfo.Profile?)null);

        var controller = new ManagedAccountsController(managed, userInfo);

        var httpContext = new DefaultHttpContext();
        if (subjectId is not null)
        {
            httpContext.User = new ClaimsPrincipal(
                new ClaimsIdentity(
                    new[]
                    {
                        new Claim(Kumunita.Core.Identity.ClaimTypes.Subject, subjectId),
                        new Claim(Kumunita.Core.Identity.ClaimTypes.Role, Roles.GlobalAdmin),
                    },
                    authenticationType: "test"));
        }
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
        controller.TempData = new TempDataDictionary(httpContext, new NoOpTempDataProvider());
        return (controller, managed, userInfo);
    }

    // ── The resident request form (the consent attestation + the principal) ──

    /// <summary>
    /// <c>POST /managed-accounts/request</c> with the consent attestation
    /// ticked: <see cref="IManagedAccountService.RequestAsync"/> is called
    /// exactly once with the <b>signed-in principal's</b> subject id as the
    /// <c>requesterId</c> (never a form field — the thin-token posture), the
    /// trimmed display name, and a consent timestamp. The request stages nothing
    /// outward (the "never mailed" contract, ADR 0308 D1) — the controller
    /// writes nothing itself.
    /// </summary>
    [Fact]
    public async Task Request_With_Consent_Calls_RequestAsync_With_The_Principals_Id()
    {
        var (controller, managed, _) = Build();

        var result = await controller.Request(new ManagedAccountRequestForm
        {
            DisplayName = "  Ingrid Hansen  ",
            ConsentAttested = true
        });

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(ManagedAccountsController.RequestForm), redirect.ActionName);
        await managed.Received(1).RequestAsync(
            Requester,
            "Ingrid Hansen",
            Arg.Any<DateTimeOffset>());
    }

    /// <summary>
    /// The <c>AddChildForm.GuardianConsent</c> precedent: a bare <c>[Required]</c>
    /// on a bool accepts <c>false</c>, so the controller checks it explicitly —
    /// an unticked consent attestation is refused (<see
    /// cref="IManagedAccountService.RequestAsync"/> is never called) and the
    /// form re-renders with the error.
    /// </summary>
    [Fact]
    public async Task Request_Without_Consent_Is_Refused_And_RequestAsync_Is_Never_Called()
    {
        var (controller, managed, _) = Build();

        var result = await controller.Request(new ManagedAccountRequestForm
        {
            DisplayName = "Ingrid Hansen",
            ConsentAttested = false
        });

        var view = Assert.IsType<ViewResult>(result);
        Assert.IsType<ManagedAccountRequestForm>(view.Model);
        await managed.DidNotReceive().RequestAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<DateTimeOffset>());
    }

    /// <summary>
    /// A blank display name is refused at the boundary (the same explicit guard
    /// the <c>GuardianController.AddChild</c> lane uses) — <see
    /// cref="IManagedAccountService.RequestAsync"/> is never called.
    /// </summary>
    [Fact]
    public async Task Request_With_Blank_Name_Is_Refused()
    {
        var (controller, managed, _) = Build();

        var result = await controller.Request(new ManagedAccountRequestForm
        {
            DisplayName = "   ",
            ConsentAttested = true
        });

        Assert.IsType<ViewResult>(result);
        await managed.DidNotReceive().RequestAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<DateTimeOffset>());
    }

    // ── The admin queue (approve / decline record the acting admin) ────────

    /// <summary>
    /// <c>GET /admin/managed-accounts</c>: the queue seeds from the Core seam
    /// reads — the pending rows + the live helper grants — and every action
    /// carries the acting GlobalAdmin's subject id (the seam records it; the
    /// controller never verifies the standing itself — the Web gate is the
    /// boundary, the ADR 0050 split).
    /// </summary>
    [Fact]
    public async Task AdminIndex_Sees_The_Pending_Rows_And_The_Grant_List()
    {
        var (controller, managed, _) = Build(Admin);
        managed.GetPendingRequestsAsync(Admin).Returns(
            new[]
            {
                new ManagedAccountRequest
                {
                    Id = "req-1",
                    RequesterId = Requester,
                    DisplayName = "Ingrid Hansen",
                    Status = ManagedAccountRequestStatus.Pending,
                    RequestedAt = DateTimeOffset.UtcNow
                }
            });
        managed.ListHelperGrantsAsync(Admin).Returns(
            new[]
            {
                new HelperGrantSummary("owner-1", "Ingrid Hansen", DateTimeOffset.UtcNow.AddMonths(6), 8)
            });

        var result = await controller.AdminIndex();

        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<ManagedAccountsAdminViewModel>(view.Model);
        Assert.Single(model.PendingRequests);
        Assert.Equal("req-1", model.PendingRequests[0].Id);
        Assert.Equal("Ingrid Hansen", model.PendingRequests[0].DisplayName);
        // The requester display name falls back to the subject id when the
        // profile seam resolves nothing (the harness stubs it null).
        Assert.Equal(Requester, model.PendingRequests[0].RequesterDisplayName);
        Assert.Single(model.HelperGrants);
        // The approve form's scope vocabulary is the closed preset (8 ids).
        Assert.Equal(HelperScope.Preset.Count, model.ScopeOptions.Count);
    }

    /// <summary>
    /// <c>POST /admin/managed-accounts/{id}/approve</c>: <see
    /// cref="IManagedAccountService.ApproveAsync"/> is called exactly once with
    /// the row id + the acting GlobalAdmin's subject id + the posted scope (the
    /// narrowable checkboxes — the <see cref="HelperScope.Narrow"/> removes-only
    /// lever). Success redirects back to the queue.
    /// </summary>
    [Fact]
    public async Task Approve_Delegates_To_The_Core_Lane_With_The_Acting_Admin()
    {
        var (controller, managed, _) = Build(Admin);
        managed.ApproveAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyCollection<string>?>())
            .Returns(Task.CompletedTask);

        var result = await controller.Approve("req-1", new[] { HelperScope.HelperActionId.Message });

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(ManagedAccountsController.AdminIndex), redirect.ActionName);
        await managed.Received(1).ApproveAsync(
            "req-1",
            Admin,
            Arg.Any<IReadOnlyCollection<string>?>());
    }

    /// <summary>
    /// The resolved-row failure shape (ADR 0308 D2 — the state machine): a
    /// resolved request row throws <see cref="InvalidOperationException"/> from
    /// the Core seam; the controller maps it to the queue's error surface
    /// (<c>TempData["error"]</c>), never a 500.
    /// </summary>
    [Fact]
    public async Task Approve_Of_A_Resolved_Row_Lands_On_The_Error_Surface()
    {
        var (controller, managed, _) = Build(Admin);
        managed.When(x => x.ApproveAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyCollection<string>?>()))
            .Throw(new InvalidOperationException("The managed-account request 'req-1' is already Approved."));

        var result = await controller.Approve("req-1", null);

        Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("The managed-account request 'req-1' is already Approved.", controller.TempData["error"] as string);
    }

    /// <summary>
    /// A scope the closed helper vocabulary cannot express throws
    /// <see cref="ArgumentException"/> from the grant seam (the grant seam's
    /// own validation, ADR 0308 D3); the controller maps it to the queue's
    /// error surface, never a 500.
    /// </summary>
    [Fact]
    public async Task Approve_With_An_Unknown_Scope_Entry_Lands_On_The_Error_Surface()
    {
        var (controller, managed, _) = Build(Admin);
        managed.When(x => x.ApproveAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyCollection<string>?>()))
            .Throw(new ArgumentException("Scope entry 'teleport' is not part of the closed helper vocabulary."));

        var result = await controller.Approve("req-1", new[] { "teleport" });

        Assert.IsType<RedirectToActionResult>(result);
        Assert.IsType<string>(controller.TempData["error"]);
    }

    /// <summary>
    /// <c>POST /admin/managed-accounts/{id}/decline</c>: <see
    /// cref="IManagedAccountService.DeclineAsync"/> is called exactly once with
    /// the row id + the acting GlobalAdmin's subject id. Decline creates
    /// nothing — the controller writes nothing itself.
    /// </summary>
    [Fact]
    public async Task Decline_Delegates_To_The_Core_Lane_With_The_Acting_Admin()
    {
        var (controller, managed, _) = Build(Admin);
        managed.DeclineAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(Task.CompletedTask);

        var result = await controller.Decline("req-1");

        Assert.IsType<RedirectToActionResult>(result);
        await managed.Received(1).DeclineAsync("req-1", Admin);
    }

    // ── The gate shape (the AdminGuestsController boundary idiom) ─────────

    /// <summary>
    /// The queue's three actions carry <c>[Authorize(Roles = GlobalAdmin)]</c>
    /// (the <c>AdminGuestsController</c> gate shape — the Web owns the standing
    /// check; the Core seam records the admin id, it does not verify it). The
    /// resident request form is for any signed-in resident (no role gate — the
    /// request is their action, ADR 0308 D2).
    /// </summary>
    [Fact]
    public void Queue_Actions_Carry_The_GlobalAdmin_Role_Gate()
    {
        var approve = typeof(ManagedAccountsController).GetMethod(nameof(ManagedAccountsController.Approve))!;
        var decline = typeof(ManagedAccountsController).GetMethod(nameof(ManagedAccountsController.Decline))!;
        var adminIndex = typeof(ManagedAccountsController).GetMethod(nameof(ManagedAccountsController.AdminIndex))!;
        var requestForm = typeof(ManagedAccountsController).GetMethod(nameof(ManagedAccountsController.RequestForm))!;

        foreach (var method in new[] { approve, decline, adminIndex })
        {
            var attrs = method.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), inherit: false);
            Assert.Single(attrs);
            var authorize = (Microsoft.AspNetCore.Authorization.AuthorizeAttribute)attrs[0];
            Assert.Equal(Roles.GlobalAdmin, authorize.Roles);
        }

        // The request form carries the plain [Authorize] (any signed-in
        // resident) — no role restriction.
        var requestAttrs = requestForm.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), inherit: false);
        Assert.Single(requestAttrs);
        var plainAuthorize = (Microsoft.AspNetCore.Authorization.AuthorizeAttribute)requestAttrs[0];
        Assert.Null(plainAuthorize.Roles);
    }
}