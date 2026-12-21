using Kumunita.Core;
using Kumunita.Core.Authorization;
using Kumunita.Core.Events;
using Kumunita.Core.UserInfo;
using Marten;
using Xunit;
using IActingAuthorship = Kumunita.Core.Authorization.IActingAuthorship;

namespace Kumunita.Core.Tests.Events;

/// <summary>
/// The <see cref="EventRsvpGuardianService.RsvpAsync"/> **update** branch
/// while acting (ADR 0308 D4 — the last-write-wins upsert's existing-row
/// path). The create branch resolves the acting-as pair through the shared
/// <see cref="IActingAuthorship"/> seam; the update branch must too: the
/// upsert's <c>(EventId, UserId)</c> business key is the resolved author,
/// so a helper RSVPing for a managed account whose own row already exists
/// updates the <b>managed account's</b> row with the FD2 pair
/// (<c>UserId</c> = managed, <c>ActedById</c> = helper), not the helper's
/// own row. The seam-crossing pin: the helper's pre-existing row for the
/// same event stays the helper's, and a fresh query finds exactly one
/// managed-account row for the event.
/// </summary>
public class EventRsvpGuardianActingUpdateTests(PostgresFixture fixture)
{
    private const string Helper = "u-helper-rsvp-update";
    private const string Managed = "u-acting-managed-rsvp-update";
    private const string EventId = "rsvp-update-event";

    private static IActingAuthorship NewSeam(IDocumentStore store, string? actingAsOwnerId)
        => new Kumunita.Core.Authorization.ActingAuthorship(
            new MutableActingAsContext(actingAsOwnerId), new UserInfoService(store));

    private async Task<IDocumentStore> BootStoreAsync()
    {
        var conn = await fixture.NewDatabaseAsync(TestContext.Current.CancellationToken);
        var store = DocumentStore.For(opts =>
        {
            opts.Connection(conn);
            opts.DatabaseSchemaName = "mt";
            opts.Storage.Add<KumunitaFeature>();
            opts.Storage.Add<AuthorizationFeature>();
            CoreDocTypes.Configure(opts);
            PostDocTypes.Configure(opts);
            EventDocTypes.Configure(opts);
        });
        await store.Storage.Database.ApplyAllConfiguredChangesToDatabaseAsync(
            null, null, TestContext.Current.CancellationToken);
        return store;
    }

    private static async Task Plant(IDocumentStore store, object document)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var w = store.OpenSession(new Marten.Services.SessionOptions());
        w.Store(document);
        await w.SaveChangesAsync(ct);
    }

    private sealed class MutableActingAsContext(string? actingAsOwnerId) : IActingAsContext
    {
        public string? ActingAsOwnerId { get; set; } = actingAsOwnerId;

        public void SetActingAs(string? ownerId) => ActingAsOwnerId = ownerId;
    }

    [Fact(DisplayName = "RsvpAsync update branch: acting RSVP on an existing helper row lands on the managed account's row")]
    public async Task RsvpAsync_UpdateBranch_WhileActing_MovesTheWriteToTheManagedAccount()
    {
        var store = await BootStoreAsync();
        var userInfo = new UserInfoService(store);
        // The acting write seam needs a live grant carrying `rsvp` — otherwise
        // the write lane refuses (the seam re-checks the grant per call).
        await userInfo.CreateGrantAsync(Managed, Helper, actorId: Managed);
        var svc = new EventRsvpGuardianService(store, userInfo,
            actingAs: new MutableActingAsContext(Managed),
            actingAuthorship: NewSeam(store, Managed));
        await Plant(store, new Event
        {
            Id = EventId, Title = "t", Body = "b", AuthorId = Managed,
            Start = DateTimeOffset.UtcNow, End = DateTimeOffset.UtcNow.AddHours(1), IsDraft = false
        });
        // The helper's own pre-existing RSVP for the same event — the row the
        // old update branch mutated in place, writing the helper's row as the
        // managed account's RSVP.
        await Plant(store, new EventRsvp
        {
            Id = "helper-rsvp", EventId = EventId, UserId = Helper,
            Status = RsvpStatus.Going, At = DateTimeOffset.UtcNow.AddDays(-1)
        });

        var rsvp = await svc.RsvpAsync(EventId, Helper, RsvpStatus.No, TestContext.Current.CancellationToken);

        // The FD2 pair (ADR 0308 D4): UserId = the managed account (the
        // attendee IS the managed person), ActedById = the helper.
        Assert.Equal(Managed, rsvp.UserId);
        Assert.Equal(Helper, rsvp.ActedById);
        Assert.Equal(RsvpStatus.No, rsvp.Status);

        var ct = TestContext.Current.CancellationToken;
        await using var read = store.QuerySession();
        var managedRows = await read.Query<EventRsvp>()
            .Where(r => r.EventId == EventId && r.UserId == Managed)
            .ToListAsync(ct);
        var helperRows = await read.Query<EventRsvp>()
            .Where(r => r.EventId == EventId && r.UserId == Helper)
            .ToListAsync(ct);
        var allRows = await read.Query<EventRsvp>()
            .Where(r => r.EventId == EventId)
            .ToListAsync(ct);

        // Exactly one managed-account row, carrying the new status + pair.
        var managedRow = Assert.Single(managedRows);
        Assert.Equal(RsvpStatus.No, managedRow.Status);
        Assert.Equal(Helper, managedRow.ActedById);
        // The helper's own row is untouched — still their own, still Going.
        var helperRow = Assert.Single(helperRows);
        Assert.Equal(RsvpStatus.Going, helperRow.Status);
        Assert.Null(helperRow.ActedById);
        Assert.Equal(2, allRows.Count);
    }
}
