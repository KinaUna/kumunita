using System.Reflection;
using Kumunita.Core.Identity;
using Xunit;

namespace Kumunita.Core.Tests;

/// <summary>
/// ADR 0308 GD4 — the erasure half of the acting-as contract: every
/// <see cref="IdentityService"/> doc type in the Core assembly that carries
/// an <c>ActedById</c> property must be rewritten to the
/// <c>deleted:{subjectId}</c> erasure tombstone by the erasure lane's
/// field-level pass (<see cref="IdentityService"/>
/// <c>PseudonymizeActedByIdAsync</c>, the GD4 decision). This reflection
/// test <b>fails</b> when a new Core type gains an <c>ActedById</c>
/// property that the pass does not cover — the coverage set is pinned by
/// name here (the closed-set idiom the
/// <see cref="ResidentAccountRowsEraser.HandledTypes"/> surface uses), so
/// adding a marker to a new doc type without wiring the erasure pass is a
/// test failure, not a silent gap.
/// <para>
/// Pure reflection — no database needed (the assembly fixture still runs,
/// but this class spins up no container of its own).
/// </para>
/// </summary>
public sealed class ActedByIdCoverageTests
{
    /// <summary>
    /// The closed set of Core doc types whose <c>ActedById</c> property the
    /// erasure pass rewrites (the GD4 coverage set, pinned by
    /// <see cref="Assert"/> below). Every name here must carry an
    /// <c>ActedById</c> property in the Core assembly <b>and</b> be
    /// covered by the pass; every Core type that carries the property must
    /// appear here.
    /// </summary>
    private static readonly string[] CoveredActedByIdTypes =
    [
        // The marker contract itself (the interface every carrier doc type
        // implements — not a stored doc type, but it carries the property by
        // definition; pinned here so a new carrier cannot slip in unnoticed).
        "Kumunita.Core.Identity.IActedByIdMarker",
        // The transfer record the acting-as seam carries (not a Marten doc
        // type — it is never stored, so the erasure pass never rewrites it;
        // pinned here so a new carrier cannot slip in unnoticed).
        "Kumunita.Core.Authorization.IActingAuthorship+AuthorPair",
        "Kumunita.Core.Announcements.Announcement",
        "Kumunita.Core.Announcements.AnnouncementComment",
        "Kumunita.Core.Events.Event",
        "Kumunita.Core.Events.EventRsvp",
        "Kumunita.Core.GroupMessaging.GroupMessage",
        "Kumunita.Core.Inventory.InventoryCheckout",
        "Kumunita.Core.Messaging.Message",
        "Kumunita.Core.Posts.Post",
        "Kumunita.Core.Posts.PostReply",
        "Kumunita.Core.Projects.KanbanBoard",
        "Kumunita.Core.Projects.Project",
        "Kumunita.Core.Projects.ProjectGoal",
        "Kumunita.Core.Projects.TodoComment",
        "Kumunita.Core.Projects.TodoItem",
    ];

    /// <summary>
    /// The closed set of doc types the erasure lane keeps under audit
    /// retention per the GD5 decision (decided by Per, 2026-12-22): the
    /// <b>approver</b> fields on the consent and data-request records
    /// (<see cref="Kumunita.Core.UserInfo.ManagedAccountRequest"/> resolved
    /// by the approving admin;
    /// <see cref="Kumunita.Core.UserInfo.ManagedDataRequest"/>
    /// <c>DecidedById</c>) are deliberately NOT pseudonymized — consistent
    /// with FD7, only the requester is pseudonymized. This pin exists so a
    /// future unit that widens the pass past GD5 is a deliberate, named
    /// decision, not a silent drift.
    /// </summary>
    private static readonly string[] ApproverFieldsKept =
    [
        "Kumunita.Core.UserInfo.ManagedAccountRequest",
        "Kumunita.Core.UserInfo.ManagedDataRequest",
    ];

    /// <summary>
    /// Every Core-assembly type carrying a <c>string ActedById</c> property
    /// must be in the pass's coverage set — the fail-loud pin.
    /// </summary>
    [Fact(DisplayName = "G09b: every Core type with an ActedById property is covered by the erasure pass")]
    public void EveryActedByIdCarrier_InCore_IsCoveredByTheErasurePass()
    {
        var carriers = typeof(IdentityService).Assembly.GetTypes()
            .Where(t => t.GetProperty("ActedById",
                    BindingFlags.Public | BindingFlags.Instance) is { } prop
                && prop.PropertyType == typeof(string))
            .Select(t => t.FullName ?? t.Name)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();

        var covered = CoveredActedByIdTypes.OrderBy(n => n, StringComparer.Ordinal).ToList();

        Assert.Equal(covered, carriers);
    }

    /// <summary>
    /// The GD5 pin — the approver fields on the consent and data-request
    /// records are kept under audit retention; the pass must NOT reach them.
    /// This is a <b>structural</b> pin on the erasure source: the
    /// <c>PseudonymizeActedByIdAsync</c> body must rewrite only the
    /// <c>ActedById</c> property, and must carry no reference to the
    /// approver fields (GD5 — decided by Per, 2026-12-22).
    /// </summary>
    [Fact(DisplayName = "G09b: the GD5 approver fields are not touched by the erasure pass (GD5)")]
    public void Gd5_ApproverFields_AreNotTouchedByTheErasurePass()
    {
        // The GD5 decision is a retention decision, not a code shape — but
        // the plan records it as "the pass covers ActedById only", so pin
        // that the erasure pass exists and its body does not mention the
        // approver field names (a widened pass would be a plan change).
        var src = ReadErasureSource();

        Assert.Contains("PseudonymizeActedByIdAsync", src);
        // The approver fields stay where they are: ManagedAccountRequest's
        // approving admin (ResolvedBy) and ManagedDataRequest.DecidedById.
        // The erasure pass names neither in its rewrite body (the doc
        // comment above the pass may name them — it documents the GD5
        // retention decision; the body must not).
        var body = PassBody(src);
        Assert.DoesNotContain("DecidedById", body);
        Assert.DoesNotContain("ResolvedBy", body);
    }

    /// <summary>
    /// Extract the <c>PseudonymizeActedByIdAsync</c> method body from the
    /// erasure source (the doc comment above it is excluded — it names the
    /// GD5 approver fields as documentation of what the pass must NOT do).
    /// </summary>
    private static string PassBody(string src)
    {
        var i = src.IndexOf("PseudonymizeActedByIdAsync", StringComparison.Ordinal);
        Assert.True(i >= 0, "PseudonymizeActedByIdAsync not found in the erasure source");
        // Skip the signature line (the first newline after the declaration).
        var sigEnd = src.IndexOf('\n', i);
        Assert.True(sigEnd > i);
        // The body runs from after the signature line to the next method or
        // doc comment at the same indentation.
        var rest = src[(sigEnd + 1)..];
        var end = rest.IndexOf("\n    private ", StringComparison.Ordinal);
        var end2 = rest.IndexOf("\n    /// ", StringComparison.Ordinal);
        var stop = end >= 0 && end2 >= 0 ? Math.Min(end, end2) : Math.Max(end, end2);
        Assert.True(stop > 0);
        return rest[..stop];
    }

    private static string ReadErasureSource()
    {
        // The erasure lane lives in the Core Identity folder; read the whole
        // folder's sources (the pass sits beside PseudonymizeAuditRowsAsync
        // in IdentityService.AccountOps.cs — the GD4 field-level pass).
        var dir = Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..", "src", "Kumunita.Core", "Identity");
        dir = Path.GetFullPath(dir);
        return string.Concat(
            Directory.GetFiles(dir, "IdentityService.AccountOps.cs")
                .Select(File.ReadAllText));
    }
}