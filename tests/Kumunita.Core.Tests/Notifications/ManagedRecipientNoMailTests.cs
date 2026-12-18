using Kumunita.Core.Authorization;
using Kumunita.Core.Identity;
using Kumunita.Core.Localization;
using Kumunita.Core.Notifications;
using Kumunita.Core.UserInfo;
using Marten;
using NSubstitute;
using Xunit;

namespace Kumunita.Core.Tests;

/// <summary>
/// The managed-recipient mail guard (ADR 0308 D1): a **managed account**
/// (<c>Profile.IsManaged</c> = true — no password, cannot sign in) is **never
/// mailed**. The notification email-nudge lane (<see
/// cref="NotificationService.EmitAsync"/>, the <c>StageEmailNudgeAsync</c>
/// phase) stages an outbox email for any recipient with a known address — the
/// guard makes the stage decision skip a managed recipient: the **inbox row is
/// still stored and returned** (D7 — the inbox is the durable record, written
/// in every branch), but <c>IMailerStage.StageAsync</c> is **not** called.
/// </summary>
public class ManagedRecipientNoMailTests(PostgresFixture fixture)
{
    // ── ManagedRecipient_InboxRowStored_NoOutboxEmail ─────────────────────

    [Fact]
    public async Task ManagedRecipient_InboxRowStored_NoOutboxEmail()
    {
        var (store, svc, mailer) = await BootAsync();

        const string recipient = "user-managed";
        const string email = "managed@example.com";
        await PlantProfileAsync(store, recipient, email, isManaged: true);

        await using var session = store.OpenSession(new Marten.Services.SessionOptions());
        const string key = "notification:group.post:test-managed";
        var row = await svc.EmitAsync(session, recipient,
            NotificationKinds.GroupPost, key, "A test post.",
            TestContext.Current.CancellationToken);
        await session.SaveChangesAsync(TestContext.Current.CancellationToken);

        // Leg 1 — the email is NOT staged (the managed skip fired before the
        // StageAsync call; ADR 0308 D1 — a managed account is never mailed).
        Assert.Equal(0, mailer.StageAsyncCount);

        // Leg 2 — the inbox row IS stored (D7 — the inbox is the durable
        // record; the guard skips the email, not the row). Queried by
        // IdempotencyKey (LoadAsync loads by the document Id, not the key).
        await using var q = store.QuerySession();
        var inbox = await q.Query<Notification>()
            .Where(n => n.IdempotencyKey == key)
            .FirstOrDefaultAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(inbox);
        Assert.NotNull(row);
        Assert.Equal(key, row.IdempotencyKey);
    }

    // ── UnmanagedRecipient_EmailStaged (the control leg) ──────────────────

    [Fact]
    public async Task UnmanagedRecipient_EmailStaged()
    {
        var (store, svc, mailer) = await BootAsync();

        const string recipient = "user-unmanaged";
        const string email = "unmanaged@example.com";
        await PlantProfileAsync(store, recipient, email, isManaged: false);

        await using var session = store.OpenSession(new Marten.Services.SessionOptions());
        const string key = "notification:group.post:test-unmanaged";
        var row = await svc.EmitAsync(session, recipient,
            NotificationKinds.GroupPost, key, "A test post.",
            TestContext.Current.CancellationToken);
        await session.SaveChangesAsync(TestContext.Current.CancellationToken);

        // The unmanaged recipient's behaviour is unchanged: the email IS staged.
        Assert.Equal(1, mailer.StageAsyncCount);

        await using var q = store.QuerySession();
        var inbox = await q.Query<Notification>()
            .Where(n => n.IdempotencyKey == key)
            .FirstOrDefaultAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(inbox);
        Assert.NotNull(row);
    }

    // ── Harness ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Boots the scratch store with the M1 + M3 + M6 surfaces (the
    /// <see cref="BounceSuppressionGateTests"/> shape) and builds a real
    /// <see cref="NotificationService"/> over the frozen seams. Returns the
    /// store, the service, and the recording mailer (for the
    /// <c>StageAsyncCount</c> leg).
    /// </summary>
    private async Task<(IDocumentStore store, NotificationService svc, RecordingMailer mailer)> BootAsync()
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
            NotificationDocTypes.Configure(opts);
        });
        await store.Storage.Database.ApplyAllConfiguredChangesToDatabaseAsync(null, null, ct);

        var translator = Substitute.For<ITranslationProvider>();
        translator.GetAsync(Arg.Any<string>(), Arg.Any<string?>())
            .Returns(ci => Task.FromResult($"tpl-{(string)ci[0]}"));

        var mailer = new RecordingMailer();

        var userInfo = Substitute.For<IUserInfoService>();
        userInfo.GetProfileAsync(Arg.Any<string>())
            .Returns(ci => PlantProfileReadAsync(store, (string)ci[0]));

        var svc = new NotificationService(
            store, userInfo, translator, mailer,
            null, null);
        return (store, svc, mailer);
    }

    /// <summary>
    /// A **recording** <see cref="IMailerStage"/> stand-in: counts the
    /// <c>StageAsync</c> calls and stores nothing (the
    /// <see cref="BounceSuppressionGateTests"/> shape).
    /// </summary>
    private sealed class RecordingMailer : IMailerStage
    {
        public int StageAsyncCount { get; private set; }

        public Task StageAsync(
            IDocumentSession session,
            string idempotencyKey,
            string recipient,
            string subject,
            string body,
            CancellationToken ct = default)
        {
            StageAsyncCount++;
            return Task.CompletedTask;
        }
    }

    private static async Task<Profile?> PlantProfileReadAsync(IDocumentStore store, string subjectId)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var q = store.QuerySession();
        return await q.LoadAsync<Profile>(subjectId, ct);
    }

    private static async Task PlantProfileAsync(
        IDocumentStore store, string subjectId, string email, bool isManaged)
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
}