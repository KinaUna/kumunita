using System.Security.Claims;
using Kumunita.Core.Authorization;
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

    private static (ManagedAccountsController controller, IManagedAccountService managed, IUserInfoService userInfo, IActingAsContext actingAs) Build(
        string? subjectId = Requester, string? actingAsOwnerId = null)
    {
        var managed = Substitute.For<IManagedAccountService>();
        var userInfo = Substitute.For<IUserInfoService>();
        userInfo.GetProfileAsync(Arg.Any<string>()).Returns((Kumunita.Core.UserInfo.Profile?)null);
        var actingAs = Substitute.For<IActingAsContext>();
        actingAs.ActingAsOwnerId.Returns(actingAsOwnerId);

        var controller = new ManagedAccountsController(managed, userInfo, actingAs);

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
        return (controller, managed, userInfo, actingAs);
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
        var (controller, managed, _, _) = Build();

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
        var (controller, managed, _, _) = Build();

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
        var (controller, managed, _, _) = Build();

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
        var (controller, managed, _, _) = Build(Admin);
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
                new HelperGrantSummary("owner-1", "Ingrid Hansen", DateTimeOffset.UtcNow.AddMonths(6), 8, "grant-1", HelperScope.Preset)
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
    /// the row id + the acting GlobalAdmin's subject id + the ids to remove
    /// (the preset minus the posted, still-checked scope — the Core seam's
    /// scope argument is the removed set, so posting only `message` narrows
    /// away the other seven). Success redirects back to the queue.
    /// </summary>
    [Fact]
    public async Task Approve_Delegates_To_The_Core_Lane_With_The_Acting_Admin()
    {
        var (controller, managed, _, _) = Build(Admin);
        managed.ApproveAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyCollection<string>?>())
            .Returns(Task.CompletedTask);

        var result = await controller.Approve("req-1", new[] { HelperScope.HelperActionId.Message });

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(ManagedAccountsController.AdminIndex), redirect.ActionName);
        await managed.Received(1).ApproveAsync(
            "req-1",
            Admin,
            Arg.Is<IReadOnlyCollection<string>?>(removed => removed != null
                && removed.Count == HelperScope.Preset.Count - 1
                && !removed.Contains(HelperScope.HelperActionId.Message)));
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
        var (controller, managed, _, _) = Build(Admin);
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
        var (controller, managed, _, _) = Build(Admin);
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
        var (controller, managed, _, _) = Build(Admin);
        managed.DeclineAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(Task.CompletedTask);

        var result = await controller.Decline("req-1");

        Assert.IsType<RedirectToActionResult>(result);
        await managed.Received(1).DeclineAsync("req-1", Admin);
    }

    // ── The banner data-request lane (ADR 0308 FD7 part 3 — the helper asks) ──

    /// <summary>
    /// <c>POST /managed-accounts/data-request</c> while acting as a managed
    /// account: <see cref="IManagedAccountService.RequestDataActionAsync"/> is
    /// called once with the signed-in principal as the requester and the
    /// <b>acting-as owner</b> as the managed account (never a form field —
    /// the owner is the banner's context, ADR 0308 D9). Success flashes
    /// <c>info</c> and redirects back to the local return URL.
    /// </summary>
    [Fact]
    public async Task RequestDataAction_Acting_Calls_The_Core_Lane_With_The_Acting_As_Owner()
    {
        var (controller, managed, _, _) = Build(Requester, actingAsOwnerId: "owner-1");
        managed.RequestDataActionAsync(Requester, "owner-1", ManagedDataRequestKind.Export)
            .Returns(Task.FromResult("dr-1"));

        var result = await controller.RequestDataAction("export", "/home");

        // The bare harness has no Url helper, so the returnUrl guard falls
        // back to the form (the local-url guard itself is the house idiom).
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(ManagedAccountsController.RequestForm), redirect.ActionName);
        Assert.IsType<string>(controller.TempData["info"]);
        await managed.Received(1).RequestDataActionAsync(Requester, "owner-1", ManagedDataRequestKind.Export);
    }

    /// <summary>
    /// Not acting as anyone (no marker — no grant, ADR 0308 D9): the banner
    /// action refuses before the Core lane is reached and flashes an error,
    /// never a 500.
    /// </summary>
    [Fact]
    public async Task RequestDataAction_NotActing_Is_Refused_And_The_Core_Lane_Is_Never_Called()
    {
        var (controller, managed, _, _) = Build(Requester, actingAsOwnerId: null);

        var result = await controller.RequestDataAction("export", "/home");

        Assert.IsType<RedirectToActionResult>(result);
        Assert.IsType<string>(controller.TempData["error"]);
        await managed.DidNotReceive().RequestDataActionAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<ManagedDataRequestKind>());
    }

    /// <summary>
    /// A stale acting-as standing (the grant went away between switch-on and
    /// the ask) throws <see cref="UnauthorizedAccessException"/> from the Core
    /// lane: the controller maps it to the error flash, never a 500.
    /// </summary>
    [Fact]
    public async Task RequestDataAction_StaleStanding_Flashes_Error_Never_A_500()
    {
        var (controller, managed, _, _) = Build(Requester, actingAsOwnerId: "owner-1");
        managed.When(x => x.RequestDataActionAsync(
                Arg.Any<string>(), Arg.Any<string>(), Arg.Any<ManagedDataRequestKind>()))
            .Throw(new UnauthorizedAccessException("Account is neither an active helper of nor the guardian of the managed account."));

        var result = await controller.RequestDataAction("delete", "/home");

        Assert.IsType<RedirectToActionResult>(result);
        Assert.IsType<string>(controller.TempData["error"]);
        await managed.Received(1).RequestDataActionAsync(Requester, "owner-1", ManagedDataRequestKind.Delete);
    }

    /// <summary>
    /// An unknown kind value is refused at the boundary (the closed
    /// <see cref="ManagedDataRequestKind"/> vocabulary) — the Core lane is
    /// never called and the error flash lands.
    /// </summary>
    [Fact]
    public async Task RequestDataAction_UnknownKind_Is_Refused_At_The_Boundary()
    {
        var (controller, managed, _, _) = Build(Requester, actingAsOwnerId: "owner-1");

        var result = await controller.RequestDataAction("teleport", "/home");

        Assert.IsType<RedirectToActionResult>(result);
        Assert.IsType<string>(controller.TempData["error"]);
        await managed.DidNotReceive().RequestDataActionAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<ManagedDataRequestKind>());
    }

    // ── The data-request queue (the GlobalAdmin completes) ──────────────────

    /// <summary>
    /// <c>GET /admin/managed-accounts</c> also seeds the <b>pending data
    /// requests</b> (ADR 0308 FD7 part 3): the view model carries the Pending
    /// rows with the managed account's display name resolved (falling back to
    /// the subject id) alongside the existing request + grant lists.
    /// </summary>
    [Fact]
    public async Task AdminIndex_Includes_The_Pending_Data_Requests()
    {
        var (controller, managed, _, _) = Build(Admin);
        managed.GetPendingRequestsAsync(Admin).Returns(Array.Empty<ManagedAccountRequest>());
        managed.ListHelperGrantsAsync(Admin).Returns(Array.Empty<HelperGrantSummary>());
        managed.GetPendingDataRequestsAsync(Admin).Returns(new[]
        {
            new ManagedDataRequest
            {
                Id = "dr-1",
                Kind = ManagedDataRequestKind.Export,
                ManagedAccountId = "owner-1",
                RequestedById = Requester,
                Status = ManagedDataRequestStatus.Pending,
                RequestedAt = DateTimeOffset.UtcNow
            }
        });

        var result = await controller.AdminIndex();

        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<ManagedAccountsAdminViewModel>(view.Model);
        var row = Assert.Single(model.PendingDataRequests);
        Assert.Equal("dr-1", row.Id);
        Assert.Equal(ManagedDataRequestKind.Export, row.Kind);
        Assert.Equal("owner-1", row.ManagedAccountId);
        // The harness stubs profiles null → the subject id is the fallback.
        Assert.Equal("owner-1", row.ManagedAccountDisplayName);
        Assert.Equal(Requester, row.RequesterDisplayName);
    }

    /// <summary>
    /// <c>POST /admin/managed-accounts/data-requests/{id}/export</c>: the Core
    /// completion's <c>Archive</c> stream is served as a <c>*.kumunita</c>
    /// download (the <c>UserPortabilityController.Export</c> header shape) —
    /// the admin carries it out; the controller writes nothing itself.
    /// </summary>
    [Fact]
    public async Task CompleteDataActionExport_Serves_The_Archive_As_A_Kumunita_Download()
    {
        var (controller, managed, _, _) = Build(Admin);
        var archive = new MemoryStream(new byte[] { 0x50, 0x4B, 0x03, 0x04, 1, 2, 3 });
        managed.CompleteDataActionAsync("dr-1", Admin)
            .Returns(Task.FromResult(new ManagedDataRequestCompletion(ManagedDataRequestKind.Export, archive)));

        var result = await controller.CompleteDataActionExport("dr-1");

        var file = Assert.IsType<FileStreamResult>(result);
        Assert.Same(archive, file.FileStream);
        Assert.Equal("application/octet-stream", file.ContentType);
        Assert.EndsWith(".kumunita", file.FileDownloadName);
        await managed.Received(1).CompleteDataActionAsync("dr-1", Admin);
    }

    /// <summary>
    /// <c>POST /admin/managed-accounts/data-requests/{id}/delete</c>: the Core
    /// completion runs the deletion (no stream) and the queue redirects back —
    /// the account is gone, the audit trail is the Core lane's.
    /// </summary>
    [Fact]
    public async Task CompleteDataActionDelete_Delegates_To_The_Core_Lane_And_Redirects_Back()
    {
        var (controller, managed, _, _) = Build(Admin);
        managed.CompleteDataActionAsync("dr-2", Admin)
            .Returns(Task.FromResult(new ManagedDataRequestCompletion(ManagedDataRequestKind.Delete, null)));

        var result = await controller.CompleteDataActionDelete("dr-2");

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(ManagedAccountsController.AdminIndex), redirect.ActionName);
        await managed.Received(1).CompleteDataActionAsync("dr-2", Admin);
    }

    /// <summary>
    /// The invalid-transition shape (ADR 0308 FD7 — a resolved request cannot
    /// be completed again): <see cref="InvalidOperationException"/> from the
    /// Core lane lands on the queue's error surface, never a 500.
    /// </summary>
    [Fact]
    public async Task CompleteDataAction_Of_A_Resolved_Request_Lands_On_The_Error_Surface()
    {
        var (controller, managed, _, _) = Build(Admin);
        managed.When(x => x.CompleteDataActionAsync(Arg.Any<string>(), Arg.Any<string>()))
            .Throw(new InvalidOperationException("The managed-data request 'dr-1' is already Completed; only a Pending request can be completed."));

        var result = await controller.CompleteDataActionExport("dr-1");

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(ManagedAccountsController.AdminIndex), redirect.ActionName);
        Assert.Equal(
            "The managed-data request 'dr-1' is already Completed; only a Pending request can be completed.",
            controller.TempData["error"] as string);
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
        var completeExport = typeof(ManagedAccountsController).GetMethod(nameof(ManagedAccountsController.CompleteDataActionExport))!;
        var completeDelete = typeof(ManagedAccountsController).GetMethod(nameof(ManagedAccountsController.CompleteDataActionDelete))!;

        foreach (var method in new[] { approve, decline, adminIndex, completeExport, completeDelete })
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

        // The banner data-request lane is for any signed-in resident acting as
        // someone — the Core lane's helper/guardian standing is the real gate
        // (ADR 0308 FD7), so the Web action carries the plain [Authorize] only.
        var bannerAttrs = typeof(ManagedAccountsController)
            .GetMethod(nameof(ManagedAccountsController.RequestDataAction))!
            .GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), inherit: false);
        Assert.Single(bannerAttrs);
        Assert.Null(((Microsoft.AspNetCore.Authorization.AuthorizeAttribute)bannerAttrs[0]).Roles);
    }
}