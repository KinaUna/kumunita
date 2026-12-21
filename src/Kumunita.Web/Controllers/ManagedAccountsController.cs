using Kumunita.Core.Authorization;
using Kumunita.Core.Identity;
using Kumunita.Core.UserInfo;
using Kumunita.Web.Models;
using Kumunita.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kumunita.Web.Controllers;

/// <summary>
/// The <b>managed-account request lane</b> (ADR 0308 D2) — the three surfaces
/// of one Core lane (<see cref="IManagedAccountService"/>):
/// <list type="bullet">
/// <item><c>GET /managed-accounts/request</c> + <c>POST</c> — the resident
/// "Request a managed account for someone" form (the requested person's name +
/// the consent attestation checkbox). The <b>requester</b> is never form-bound
/// — it is minted by the Web layer from
/// <c>KumunitaPrincipal.SubjectId(User)</c> (the single identity source, the
/// <c>AddChildForm</c> precedent) and passed as the <c>requesterId</c> argument
/// to <see cref="IManagedAccountService.RequestAsync"/>. Any signed-in resident
/// may request (the request is their action; the standing check — who may
/// approve — lives with the admin's queue gate below).</item>
/// <item><c>/admin/managed-accounts</c> — the GlobalAdmin's queue
/// (<c>[Authorize(Roles = Roles.GlobalAdmin)]</c>, the
/// <c>AdminGuestsController</c> shape): list the pending requests, approve
/// (with the narrowable scope checkboxes — the <see cref="HelperScope.Narrow"/>
/// removes-only lever), decline. The approve / decline actions record the acting
/// GlobalAdmin's id (the Core seam records it; the controller never verifies the
/// standing itself — the Web gate is the boundary, the ADR 0050 split).</item>
/// <item><c>POST /managed-accounts/data-request</c> — the acting-as banner's
/// data-rights ask (ADR 0308 FD7 part 3): a helper or guardian acting as a
/// managed account asks for an export or a deletion. The owner is the
/// <see cref="IActingAsContext"/> marker, never a form field (ADR 0308 D9);
/// <see cref="IManagedAccountService.RequestDataActionAsync"/> decides the
/// standing (the helper/guardian gate) and audits the ask.</item>
/// <item><c>POST /managed-accounts/admin/managed-accounts/data-requests/{id}/export</c> and
/// <c>/delete</c> — the GlobalAdmin completes a pending data-rights request
/// (<see cref="IManagedAccountService.CompleteDataActionAsync"/>): the export
/// streams the managed account's archive as a <c>*.kumunita</c> download; the
/// delete runs the deletion. The seam's GlobalAdmin gate is defense in depth
/// behind the <c>[Authorize(Roles = Roles.GlobalAdmin)]</c> gate.</item>
/// </list>
/// <para>
/// <b>Thin controller (ADR 0006-D):</b> every write + standing decision is
/// delegated to the Core seam. The <b>failure shape</b> is the lane's:
/// <see cref="InvalidOperationException"/> from a resolved request row (an
/// invalid transition — the state machine, ADR 0308 D2) → the queue's error
/// surface (<c>TempData["error"]</c>), never a 500; a scope the closed helper
/// vocabulary cannot express (<see cref="ArgumentException"/> from the grant
/// seam) → the approve form's error surface, never a 500.
/// </para>
/// </summary>
[Route("managed-accounts")]
public sealed class ManagedAccountsController(
    IManagedAccountService managedAccounts,
    IUserInfoService userInfo,
    IActingAsContext actingAs) : Controller
{
    private static string? SubjectId(System.Security.Claims.ClaimsPrincipal user) =>
        KumunitaPrincipal.SubjectId(user);

    /// <summary>
    /// <c>GET /managed-accounts/request</c> — the resident's request form
    /// (the name + the consent attestation). Any signed-in resident sees it
    /// (the request is their action, ADR 0308 D2); the standing check — who may
    /// approve — lives with the <c>/admin/managed-accounts</c> gate.
    /// </summary>
    [HttpGet("request")]
    [Authorize]
    public IActionResult RequestForm()
    {
        return View(new ManagedAccountRequestForm());
    }

    /// <summary>
    /// <c>POST /managed-accounts/request</c> — the resident's request lane:
    /// <see cref="IManagedAccountService.RequestAsync"/> lands the Pending
    /// request row + its <c>managed-account.request</c> audit row (the Core
    /// seam records the requester — minted from the signed-in principal, never a
    /// form field). <b>No account, no grant, no mail</b> — the request stages
    /// nothing outward (the "never mailed" contract, ADR 0308 D1); the approval
    /// is the GlobalAdmin's action on the admin queue.
    /// </summary>
    [HttpPost("request")]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Request(ManagedAccountRequestForm form)
    {
        if (!ModelState.IsValid)
            return View(nameof(RequestForm), form);

        var subject = SubjectId(User);
        if (string.IsNullOrEmpty(subject))
        {
            // An authenticated principal always carries a subject id — this is a
            // fail-closed guard, not a reachable path.
            ModelState.AddModelError(string.Empty, await this.FlashAsync("validation.signin_managed_request", "You must sign in to request a managed account."));
            return View(nameof(RequestForm), form);
        }

        var displayName = (form.DisplayName ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(displayName))
        {
            ModelState.AddModelError(nameof(ManagedAccountRequestForm.DisplayName), await this.FlashAsync("validation.display_name_required", "A display name is required."));
            return View(nameof(RequestForm), form);
        }

        // The consent attestation: [Required] can't reject a non-nullable bool
        // of false, so the guard is explicit — the AddChildForm.GuardianConsent
        // precedent (the request is refused until the requester attests the
        // managed person consented, ADR 0308 D2).
        if (!form.ConsentAttested)
        {
            ModelState.AddModelError(nameof(ManagedAccountRequestForm.ConsentAttested), await this.FlashAsync("validation.managed_consent", "You must attest that the person consents to the managed account before requesting."));
            return View(nameof(RequestForm), form);
        }

        try
        {
            // The Core lane (ADR 0308 D2): the Pending row + its audit row, one
            // commit (invariant C-3). The requester is the signed-in principal.
            await managedAccounts.RequestAsync(subject, displayName, DateTimeOffset.UtcNow);
        }
        catch (ArgumentException ex)
        {
            // A blank-argument refusal — user-presentable, never a 500.
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(nameof(RequestForm), form);
        }

        TempData["info"] = await this.FlashAsync("managed.request.submitted", "Your request was sent to the admins. A community admin will review it.");
        return RedirectToAction(nameof(RequestForm));
    }

    /// <summary>
    /// <c>GET /admin/managed-accounts</c> — the GlobalAdmin's queue: the pending
    /// request rows + the live helper grants (expiry ascending — the renewal
    /// window opening first) + the approve form's closed helper vocabulary (the
    /// narrowable checkboxes). GlobalAdmin-only (the <c>AdminGuestsController</c>
    /// gate shape); the standing check — who may approve — is the gate itself.
    /// </summary>
    [HttpGet("admin/managed-accounts")]
    [Authorize(Roles = Roles.GlobalAdmin)]
    public async Task<IActionResult> AdminIndex()
    {
        var adminId = SubjectId(User);
        if (string.IsNullOrEmpty(adminId))
            return Unauthorized();

        // The queue's reads (the Core seam records the acting admin's id; the
        // standing check lives with the gate — the seam records, it does not
        // verify, the same posture as the grant write seams).
        var pending = await managedAccounts.GetPendingRequestsAsync(adminId);
        var rows = new List<ManagedAccountRequestRow>(pending.Count);
        foreach (var row in pending)
        {
            var requesterProfile = await userInfo.GetProfileAsync(row.RequesterId);
            rows.Add(new ManagedAccountRequestRow(
                row.Id,
                row.RequesterId,
                requesterProfile?.DisplayName ?? row.RequesterId,
                row.DisplayName,
                row.RequestedAt.ToString("O")));
        }

        var grants = await managedAccounts.ListHelperGrantsAsync(adminId);

        // The pending data-rights requests (ADR 0308 FD7 part 3 — the
        // completion queue): the helper/guardian asked, the admin carries it
        // out. Display names resolve at read time (the ADR 0308 D4 display
        // contract renders the name, not the subject id); a profile read that
        // resolves nothing falls back to the subject id.
        var pendingData = await managedAccounts.GetPendingDataRequestsAsync(adminId);
        var dataRows = new List<ManagedDataRequestRow>(pendingData.Count);
        foreach (var row in pendingData)
        {
            var ownerProfile = await userInfo.GetProfileAsync(row.ManagedAccountId);
            var requesterProfile = await userInfo.GetProfileAsync(row.RequestedById);
            dataRows.Add(new ManagedDataRequestRow(
                row.Id,
                row.Kind,
                row.ManagedAccountId,
                ownerProfile?.DisplayName ?? row.ManagedAccountId,
                row.RequestedById,
                requesterProfile?.DisplayName ?? row.RequestedById,
                row.RequestedAt.ToString("O")));
        }

        // The approve form's scope vocabulary: the fixed preset's action ids,
        // presented as narrowable checkboxes (the narrowable-only rule, ADR
        // 0308 D3 — Narrow removes, never widens). Each id resolves through its
        // own kw-l key (the closed registry — never a raw string in the view).
        var scopeOptions = HelperScope.Preset
            .Select(id => new HelperScopeOption(id, ScopeLabelKey(id)))
            .ToList();

        return View("AdminManagedAccounts", new ManagedAccountsAdminViewModel
        {
            PendingRequests = rows,
            HelperGrants = grants,
            ScopeOptions = scopeOptions,
            PendingDataRequests = dataRows
        });
    }

    /// <summary>
    /// <c>POST /managed-accounts/admin/managed-accounts/{id}/approve</c> — the GlobalAdmin
    /// approves: <see cref="IManagedAccountService.ApproveAsync"/> creates the
    /// managed account + the preset-scoped helper grant (scope = the preset
    /// narrowed by the approver's lever) and flips the row to Approved. The
    /// acting admin's id is recorded by the Core seam. A scope the closed helper
    /// vocabulary cannot express (<see cref="ArgumentException"/> from the grant
    /// seam) lands on the queue's error surface, never a 500.
    /// </summary>
    [HttpPost("admin/managed-accounts/{id}/approve")]
    [Authorize(Roles = Roles.GlobalAdmin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(string id, IReadOnlyCollection<string>? scope)
    {
        var adminId = SubjectId(User);
        if (string.IsNullOrEmpty(adminId))
            return Unauthorized();

        try
        {
            // The form posts the actions that stay; the Core seam's scope
            // argument is the ids to remove (the preset minus the posted set,
            // the NarrowGrant shape) — passing the posted set straight through
            // would narrow away exactly the actions the approver kept.
            var removed = HelperScope.Preset
                .Where(actionId => scope is null || !scope.Contains(actionId, StringComparer.Ordinal))
                .ToArray();
            await managedAccounts.ApproveAsync(id, adminId, removed);
        }
        catch (InvalidOperationException ex)
        {
            // The request row is already resolved (an invalid transition — the
            // state machine, ADR 0308 D2). Surfaced on the queue's error
            // surface, never a 500 (the lane's failure shape).
            TempData["error"] = ex.Message;
        }
        catch (ArgumentException ex)
        {
            // A scope the closed helper vocabulary cannot express (the grant
            // seam's own validation) — the form's error surface, never a 500.
            TempData["error"] = ex.Message;
        }

        return RedirectToAction(nameof(AdminIndex));
    }

    /// <summary>
    /// <c>POST /managed-accounts/admin/managed-accounts/{id}/decline</c> — the GlobalAdmin
    /// declines: <see cref="IManagedAccountService.DeclineAsync"/> flips the row
    /// to Declined. <b>Creates no account, no grant</b> (the done-when: decline
    /// creates nothing).
    /// </summary>
    [HttpPost("admin/managed-accounts/{id}/decline")]
    [Authorize(Roles = Roles.GlobalAdmin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Decline(string id)
    {
        var adminId = SubjectId(User);
        if (string.IsNullOrEmpty(adminId))
            return Unauthorized();

        try
        {
            await managedAccounts.DeclineAsync(id, adminId);
        }
        catch (InvalidOperationException ex)
        {
            // The request row is already resolved (an invalid transition — the
            // state machine, ADR 0308 D2). Surfaced on the queue's error
            // surface, never a 500.
            TempData["error"] = ex.Message;
        }

        return RedirectToAction(nameof(AdminIndex));
    }

    /// <summary>
    /// <c>POST /managed-accounts/admin/managed-accounts/grants/{grantId}/narrow</c>
    /// — the GlobalAdmin narrows a <b>live</b> helper grant's scope (ADR 0308
    /// D3 — the removes-only lever, after approval): the Active helpers
    /// table's scope editor posts the still-checked action ids; unchecked ids
    /// are absent from the post, so the narrowed scope is always a subset of
    /// the preset (<see cref="HelperScope.Narrow"/> removes, never widens).
    /// Delegates to <see cref="IUserInfoService.NarrowGrantAsync"/> (the
    /// <c>delegation.narrow</c> audit row is the seam's); a narrowed-out
    /// action refuses on the next attempt with the
    /// <c>delegation.resolve</c> deny row (the live-grant re-check, invariant
    /// C-4). A missing grant lands on the queue's error surface, never a 500.
    /// </summary>
    [HttpPost("admin/managed-accounts/grants/{grantId}/narrow")]
    [Authorize(Roles = Roles.GlobalAdmin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> NarrowGrant(string grantId, IReadOnlyCollection<string>? scope)
    {
        var adminId = SubjectId(User);
        if (string.IsNullOrEmpty(adminId))
            return Unauthorized();

        try
        {
            // The posted set is the actions that stay; NarrowGrantAsync
            // computes the removed ids as the preset minus the posted set.
            // A null post (no checkbox ticked) narrows to the empty scope.
            var removed = HelperScope.Preset
                .Where(id => scope is null || !scope.Contains(id, StringComparer.Ordinal))
                .ToArray();
            await userInfo.NarrowGrantAsync(grantId, adminId, removed);
        }
        catch (InvalidOperationException ex)
        {
            TempData["error"] = ex.Message;
        }

        return RedirectToAction(nameof(AdminIndex));
    }

    /// <summary>
    /// <c>POST /managed-accounts/admin/managed-accounts/grants/{grantId}/revoke</c>
    /// — the GlobalAdmin revokes a <b>live</b> helper grant (ADR 0308 D3).
    /// Delegates to <see cref="IUserInfoService.RevokeGrantAsync"/> (the
    /// <c>delegation.revoke</c> audit row is the seam's; the grant row is
    /// kept as history, and a second revoke is a no-op). A missing grant
    /// lands on the queue's error surface, never a 500.
    /// </summary>
    [HttpPost("admin/managed-accounts/grants/{grantId}/revoke")]
    [Authorize(Roles = Roles.GlobalAdmin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RevokeGrant(string grantId)
    {
        var adminId = SubjectId(User);
        if (string.IsNullOrEmpty(adminId))
            return Unauthorized();

        try
        {
            await userInfo.RevokeGrantAsync(grantId, adminId);
        }
        catch (InvalidOperationException ex)
        {
            TempData["error"] = ex.Message;
        }

        return RedirectToAction(nameof(AdminIndex));
    }

    /// <summary>
    /// <c>POST /managed-accounts/data-request</c> — the acting-as banner's
    /// data-rights ask (ADR 0308 FD7 part 3): the helper or guardian acting as
    /// a managed account asks a GlobalAdmin to export or delete its data.
    /// The owner is the <see cref="IActingAsContext"/> marker — <b>never a
    /// form field</b> (ADR 0308 D9: the banner is the acting surface) — and
    /// the requester is the signed-in principal (the thin-token posture).
    /// <see cref="IManagedAccountService.RequestDataActionAsync"/> decides the
    /// standing (the helper/guardian gate) and audits the ask; a refusal
    /// (e.g. the acting-as standing went stale) flashes an error, never a 500.
    /// </summary>
    [HttpPost("data-request")]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestDataAction(string kind, string? returnUrl = null)
    {
        // The returnUrl guard (the house /theme /language idiom — open-redirect
        // safe): only a local url redirects back; a null Url helper (a bare
        // test harness with no routing pipeline) falls back to the form.
        IActionResult redirect =
            string.IsNullOrWhiteSpace(returnUrl) || Url is null || !Url.IsLocalUrl(returnUrl)
                ? RedirectToAction(nameof(RequestForm))
                : Redirect(returnUrl);

        var requesterId = SubjectId(User);
        var ownerId = actingAs.ActingAsOwnerId;
        if (string.IsNullOrWhiteSpace(requesterId) || string.IsNullOrWhiteSpace(ownerId))
        {
            // No acting-as marker ⇒ no grant (ADR 0308 D9) — the banner is the
            // only surface, so a marker-less post is a stale page, not a
            // standing. The Core lane is never reached.
            TempData["error"] = await this.FlashAsync(
                "managed.data_request.not_acting",
                "You are not acting as anyone right now, so no data request was made.");
            return redirect;
        }

        ManagedDataRequestKind? parsedKind = kind?.Trim().ToLowerInvariant() switch
        {
            "export" => ManagedDataRequestKind.Export,
            "delete" => ManagedDataRequestKind.Delete,
            _ => null
        };
        if (parsedKind is null)
        {
            TempData["error"] = await this.FlashAsync(
                "managed.data_request.unknown_kind", "Choose a data request type.");
            return redirect;
        }

        try
        {
            // The Core lane (ADR 0308 FD7 part 1): the Pending row + its
            // managed-account.data-action.request audit row, one commit (C-3).
            // No export, no deletion — a GlobalAdmin carries it out.
            await managedAccounts.RequestDataActionAsync(requesterId, ownerId, parsedKind.Value);
        }
        catch (UnauthorizedAccessException)
        {
            // A stale acting-as standing (the grant was revoked between the
            // switch and the ask) — user-presentable, never a 500.
            TempData["error"] = await this.FlashAsync(
                "managed.data_request.requested_refused",
                "Your standing to act for this account has ended, so no data request was made.");
            return redirect;
        }

        TempData["info"] = await this.FlashAsync(
            "managed.data_request.requested",
            "Your request was sent to the admins. A community admin will carry it out.");
        return redirect;
    }

    /// <summary>
    /// <c>POST /managed-accounts/admin/managed-accounts/data-requests/{id}/export</c> — the
    /// GlobalAdmin completes a pending Export request:
    /// <see cref="IManagedAccountService.CompleteDataActionAsync"/> runs the
    /// managed account's resident export and returns its archive, served here
    /// as a <c>*.kumunita</c> download (the <c>UserPortabilityController.Export</c>
    /// header shape). GlobalAdmin-only (the <c>[Authorize(Roles = Roles.GlobalAdmin)]</c>
    /// gate; the seam's own GlobalAdmin gate is defense in depth). An invalid
    /// transition flashes an error, never a 500.
    /// </summary>
    [HttpPost("admin/managed-accounts/data-requests/{id}/export")]
    [Authorize(Roles = Roles.GlobalAdmin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CompleteDataActionExport(string id)
    {
        var adminId = SubjectId(User);
        if (string.IsNullOrEmpty(adminId))
            return Unauthorized();

        try
        {
            var completion = await managedAccounts.CompleteDataActionAsync(id, adminId);
            if (completion.Kind != ManagedDataRequestKind.Export || completion.Archive is null)
            {
                TempData["error"] = await this.FlashAsync(
                    "managed.data_request.unknown_kind",
                    "This data request is not a pending export.");
                return RedirectToAction(nameof(AdminIndex));
            }

            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers["Content-Disposition"] =
                $"attachment; filename=\"{id}.kumunita\"";
            return File(completion.Archive, "application/octet-stream", $"{id}.kumunita");
        }
        catch (InvalidOperationException ex)
        {
            // A missing / already-resolved row (an invalid transition — the
            // state machine, ADR 0308 FD7). The queue's error surface, never a 500.
            TempData["error"] = ex.Message;
            return RedirectToAction(nameof(AdminIndex));
        }
        catch (UnauthorizedAccessException)
        {
            // The seam's GlobalAdmin gate (defense in depth behind the Web gate).
            TempData["error"] = await this.FlashAsync(
                "managed.data_request.requested_refused",
                "You do not have permission to complete data requests.");
            return RedirectToAction(nameof(AdminIndex));
        }
    }

    /// <summary>
    /// <c>POST /managed-accounts/admin/managed-accounts/data-requests/{id}/delete</c> — the
    /// GlobalAdmin completes a pending Delete request:
    /// <see cref="IManagedAccountService.CompleteDataActionAsync"/> runs the
    /// managed account's deletion (the audit trail is the Core lane's). The
    /// view puts a confirm step on the form; the controller adds none (the
    /// resident-delete confirm precedent). GlobalAdmin-only. An invalid
    /// transition flashes an error, never a 500.
    /// </summary>
    [HttpPost("admin/managed-accounts/data-requests/{id}/delete")]
    [Authorize(Roles = Roles.GlobalAdmin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CompleteDataActionDelete(string id)
    {
        var adminId = SubjectId(User);
        if (string.IsNullOrEmpty(adminId))
            return Unauthorized();

        try
        {
            var completion = await managedAccounts.CompleteDataActionAsync(id, adminId);
            if (completion.Kind != ManagedDataRequestKind.Delete)
            {
                TempData["error"] = await this.FlashAsync(
                    "managed.data_request.unknown_kind",
                    "This data request is not a pending deletion.");
                return RedirectToAction(nameof(AdminIndex));
            }

            TempData["info"] = await this.FlashAsync(
                "managed.data_request.completed_delete",
                "The managed account's data has been deleted.");
        }
        catch (InvalidOperationException ex)
        {
            TempData["error"] = ex.Message;
        }
        catch (UnauthorizedAccessException)
        {
            TempData["error"] = await this.FlashAsync(
                "managed.data_request.requested_refused",
                "You do not have permission to complete data requests.");
        }

        return RedirectToAction(nameof(AdminIndex));
    }

    /// <summary>
    /// The <c>kw-l</c> key the approve form's scope checkbox renders its label
    /// through (the closed registry — one key per preset action id, ADR 0308
    /// D3). The vocabulary is closed, so the mapping is total over the preset;
    /// an id outside it would be rejected by the grant seam before it ever
    /// reached the form.
    /// </summary>
    private static string ScopeLabelKey(string actionId) => actionId switch
    {
        HelperScope.HelperActionId.Read => "managed.scope.read",
        HelperScope.HelperActionId.Rsvp => "managed.scope.rsvp",
        HelperScope.HelperActionId.Post => "managed.scope.post",
        HelperScope.HelperActionId.Reply => "managed.scope.reply",
        HelperScope.HelperActionId.Comment => "managed.scope.comment",
        HelperScope.HelperActionId.React => "managed.scope.react",
        HelperScope.HelperActionId.Message => "managed.scope.message",
        HelperScope.HelperActionId.InventoryCheckout => "managed.scope.inventory_checkout",
        _ => "managed.scope.unknown"
    };
}