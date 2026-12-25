using Kumunita.Core;
using Kumunita.Core.Authorization;
using Kumunita.Core.Events;
using Kumunita.Core.Identity;
using Kumunita.Core.Localization;
using Kumunita.Core.Notifications;
using Kumunita.Core.UserInfo;
using Kumunita.Web.SideEffects;
using Marten;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace Kumunita.Web.Tests;

/// <summary>
/// G14 (IMPROVE-SOCIETY round 4, ADR 0308 D4) — the <see cref="EventReminderHandler"/>
/// adapter pin tests. The G08 service-level tests (<c>EventReminderServiceTests</c>,
/// Core.Tests) prove the business logic; these prove the <b>Web-host adapter</b> —
/// the thin <c>Wolverine → service</c> seam that the scheduled
/// <see cref="EventReminderTick"/> dispatches through.
/// <para>
/// The defect this unit resolves (D4, the open investigation): the
/// <c>INotificationEmitter</c> param the adapter forwards was missing from the
/// <c>AlwaysUseServiceLocationFor</c> opt-in list in <c>Program.cs</c>, so
/// <see cref="EventReminderHandler.Handle"/> dead-lettered on every dispatch
/// (26 rows in <c>wolverine_dead_letters</c>, all three
/// <c>INotificationEmitter</c>-injecting ticks) before the service logic ever
/// ran. These pins guard the adapter's forwarding contract and the opt-in itself.
/// </para>
/// <list type="number">
/// <item><b>Adapter forwards the helper redirect</b> — a managed recipient's
///       reminder reaches each active helper (the <c>INotificationEmitter</c> +
///       <c>IUserInfoService</c> the adapter passes), and the handler
///       self-reschedules (returns one <see cref="EventReminderTick"/>).</item>
/// <item><b>No-op still re-schedules</b> — nothing in the window: the handler
///       returns exactly one tick, stages nothing (the recurring cadence holds).</item>
/// <item><b>The opt-in regression pin</b> — <c>Program.cs</c> carries the
///       <c>INotificationEmitter</c> <c>AlwaysUseServiceLocationFor</c> line;
///       remove it and this fails (the D4 defect).</item>
/// </list>
/// </summary>
public class EventReminderHandlerTests(PostgresFixture fixture)
{
    // ── Pin 1 — the adapter forwards the INotificationEmitter + IUserInfoService
    //    the service needs for the G08 helper redirect, and self-reschedules ──

    [Fact]
    public async Task Handle_ManagedRsvp_ForwardsToHelpers_And_Reschedules()
    {
        var (store, userInfo) = await BootManagedStoreAsync();
        var now = DateTimeOffset.UtcNow;
        var (mailer, staged) = RecordingMailer();

        const string managed = "u-g14-ingrid";
        const string helperA = "u-g14-helper-a";
        const string helperB = "u-g14-helper-b";
        // The managed recipient carries the `.invalid` placeholder address the
        // ADR 0308 D1 mail guard refuses to mail — the adapter must redirect to
        // the helpers, not stage to it.
        await PlantProfile(store, managed, "ingrid-g14@invalid", isManaged: true);
        await PlantProfile(store, helperA, "g14-a@kumunita");
        await PlantProfile(store, helperB, "g14-b@kumunita");
        await userInfo.CreateGrantAsync(managed, helperA, actorId: managed);
        await userInfo.CreateGrantAsync(managed, helperB, actorId: managed);

        await PlantEvent(store, "g14-ev", managed, now.AddHours(8));
        await PlantRsvp(store, "g14-ev", managed, RsvpStatus.Going);

        // The REAL NotificationService (implements INotificationEmitter) — the
        // exact seam the adapter forwards. The defect (D4) was that this param
        // was service-location-forbidden at dispatch; the adapter must pass it.
        var notifications = new NotificationService(store, userInfo, RecordingTranslator(), mailer);
        var localization = Localization();

        var result = await EventReminderHandler.Handle(
            new EventReminderTick(), store, Options.Create(new EventReminderOptions()),
            mailer, localization, RecordingTranslator(), notifications, userInfo);

        // NOTHING is staged for the managed recipient itself (the `.invalid`
        // guard, ADR 0308 D1) — the redirect reached the helpers.
        Assert.DoesNotContain(staged, s => s.Recipient == "ingrid-g14@invalid");
        Assert.DoesNotContain(staged, s => s.Key == $"remind:g14-ev:{managed}");
        // One reminder per active helper, keyed `:for:{helperId}` (the FD6 shape).
        Assert.Contains(staged, s => s.Key == $"remind:g14-ev:{managed}:for:{helperA}");
        Assert.Contains(staged, s => s.Key == $"remind:g14-ev:{managed}:for:{helperB}");
        Assert.Equal(2, staged.Count);

        // The adapter self-reschedules: exactly one re-yielded tick (the recurring
        // cadence — without it the reminders would stop after first boot).
        Assert.Single(result);
        Assert.IsType<EventReminderTick>(result.Single());
    }

    // ── Pin 2 — no-op still re-schedules (the recurring cadence holds) ─────

    [Fact]
    public async Task Handle_No_Candidates_Still_Reschedules_StagesNothing()
    {
        var store = await BootStoreAsync();
        var (mailer, staged) = RecordingMailer();
        var notifications = new NotificationService(store, new UserInfoService(store), RecordingTranslator(), mailer);

        var result = await EventReminderHandler.Handle(
            new EventReminderTick(), store, Options.Create(new EventReminderOptions()),
            mailer, Localization(), RecordingTranslator(), notifications,
            new UserInfoService(store));

        // The job continues: exactly one re-schedule tick.
        Assert.Single(result);
        Assert.IsType<EventReminderTick>(result.Single());
        // Nothing was staged (no events in the window).
        Assert.Empty(staged);
    }

    // ── Pin 3 — the opt-in regression pin (the D4 defect) ──────────────────

    [Fact]
    public void Program_Cs_Contains_NotificationEmitter_ServiceLocation_OptIn()
    {
        var repoRoot = FindRepoRoot();
        var programPath = Path.Combine(repoRoot, "src", "Kumunita.Web", "Program.cs");
        Assert.True(File.Exists(programPath), $"Program.cs not found at {programPath}");

        var source = File.ReadAllText(programPath);
        // The missing line that dead-lettered EventReminderTick / MailAlarmsTick /
        // HelperRenewalTick (the D4 finding). Removing it re-breaks all three.
        Assert.Contains(
            "AlwaysUseServiceLocationFor<Kumunita.Core.Notifications.INotificationEmitter>()",
            source);
    }

    // ── Helpers ────────────────────────────────────────────────────────────

    private async Task<IDocumentStore> BootStoreAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        var conn = await fixture.NewDatabaseAsync(ct);
        var store = DocumentStore.For(opts =>
        {
            opts.Connection(conn);
            opts.DatabaseSchemaName = "mt";
            opts.Storage.Add<KumunitaFeature>();
            opts.Storage.Add<AuthorizationFeature>();
            CoreDocTypes.Configure(opts);
            PostDocTypes.Configure(opts);
            EventDocTypes.Configure(opts);
            NotificationDocTypes.Configure(opts);   // the Notification table (the inbox-row complement)
        });
        await store.Storage.Database.ApplyAllConfiguredChangesToDatabaseAsync(null, null, ct);
        return store;
    }

    private async Task<(IDocumentStore store, UserInfoService userInfo)> BootManagedStoreAsync()
    {
        var store = await BootStoreAsync();
        return (store, new UserInfoService(store));
    }

    /// <summary>A <b>frozen</b> <see cref="IMailerStage"/> stand-in that records the
    /// staged (key, recipient) pairs AND persists a real <see cref="OutboxEmail"/>
    /// row on the caller's session (the <c>OutboxEmailStager</c> shape, minus the
    /// Wolverine publish) — so the no-double-send guard's existing-row check sees
    /// a re-run's first tick exactly as in production.</summary>
    private static (IMailerStage mailer, List<(string Key, string Recipient, string Subject, string Body)> staged)
        RecordingMailer()
    {
        var staged = new List<(string Key, string Recipient, string Subject, string Body)>();
        var mailer = Substitute.For<IMailerStage>();
        mailer.StageAsync(
                Arg.Any<IDocumentSession>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var session = (IDocumentSession)callInfo[0];
                var key = (string)callInfo[1];
                session.Store(new OutboxEmail
                {
                    Id = Guid.NewGuid().ToString("N"),
                    IdempotencyKey = key,
                    Recipient = (string)callInfo[2],
                    Subject = (string)callInfo[3],
                    Body = (string)callInfo[4],
                    QueuedAt = DateTimeOffset.UtcNow,
                });
                staged.Add(((string)callInfo[1], (string)callInfo[2], (string)callInfo[3], (string)callInfo[4]));
                return Task.CompletedTask;
            });
        return (mailer, staged);
    }

    private static async Task PlantProfile(IDocumentStore store, string subjectId, string email, bool isManaged = false)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var w = store.OpenSession(new Marten.Services.SessionOptions());
        w.Store(new Profile
        {
            SubjectId = subjectId,
            DisplayName = subjectId,
            Verified = true,
            Email = email,
            IsManaged = isManaged,
        });
        await w.SaveChangesAsync(ct);
    }

    private static ILocalizationService Localization()
    {
        var localization = Substitute.For<ILocalizationService>();
        localization.GetDefaultTimezoneAsync().Returns("UTC");
        localization.GetDefaultDateFormatAsync().Returns(DateFormat.FloorFormat);
        return localization;
    }

    private static ITranslationProvider RecordingTranslator()
    {
        var translator = Substitute.For<ITranslationProvider>();
        translator.GetAsync(Arg.Any<string>(), Arg.Any<string?>())
            .Returns(ci => Task.FromResult((string)ci[0]));
        return translator;
    }

    private static async Task PlantEvent(IDocumentStore store, string id, string authorId, DateTimeOffset start)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var w = store.OpenSession(new Marten.Services.SessionOptions());
        w.Store(new Event
        {
            Id = id,
            AuthorId = authorId,
            Title = "Cleanup day",
            Body = "body",
            Start = start,
            End = start.AddHours(4),
            ReminderEnabled = true,
            IsDraft = false,
            IsDeleted = false,
        });
        await w.SaveChangesAsync(ct);
    }

    private static async Task PlantRsvp(IDocumentStore store, string eventId, string userId, RsvpStatus status)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var w = store.OpenSession(new Marten.Services.SessionOptions());
        w.Store(new EventRsvp
        {
            Id = $"rsvp-{eventId}-{userId}",
            EventId = eventId,
            UserId = userId,
            Status = status,
            At = DateTimeOffset.UtcNow,
        });
        await w.SaveChangesAsync(ct);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (dir.GetFiles("Kumunita.slnx").Length > 0)
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new InvalidOperationException("Could not find repo root (Kumunita.slnx not found).");
    }
}
