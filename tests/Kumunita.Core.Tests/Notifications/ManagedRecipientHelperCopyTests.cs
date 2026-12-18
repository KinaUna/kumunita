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
/// The managed-account helper copy (FD6 — ADR 0308): when a notification is
/// written for a recipient whose <c>Profile.IsManaged</c> is true, **one row
/// per active helper** is also written into each helper's own inbox — same
/// kind and link, with the additive <see cref="Notification.OnBehalfOfId"/> =
/// the managed account, and the idempotency key carrying the
/// <c>:for:{helperId}</c> suffix. The helper is a real user with real
/// preferences: its own email prefs / quiet hours apply to the copy (never
/// overridden). An expired or revoked grant gets **nothing** (the grant-read
/// shape: active = not expired, not revoked).
/// </summary>
public class ManagedRecipientHelperCopyTests(PostgresFixture fixture)
{
    // ── The closed loop: a reply to Ingrid reaches each active helper ──────

    [Fact]
    public async Task ManagedRecipient_CopyRowPerActiveHelper_SameKindAndLink_KeySuffix()
    {
        var (store, svc) = await BootAsync();

        const string managed = "user-ingrid";
        const string helperA = "user-helper-a";
        const string helperB = "user-helper-b";
        await PlantProfileAsync(store, managed, "ingrid@example.com", isManaged: true);
        await PlantProfileAsync(store, helperA, "helper-a@example.com", isManaged: false);
        await PlantProfileAsync(store, helperB, "helper-b@example.com", isManaged: false);
        await PlantGrantsAsync(store, managed, helperA, revoked: false, expired: false);
        await PlantGrantsAsync(store, managed, helperB, revoked: false, expired: false);

        await using var session = store.OpenSession(new Marten.Services.SessionOptions());
        const string key = "notification:post.reply:stable-reply-1";
        await svc.EmitAsync(session, managed, NotificationKinds.PostReply, key,
            "A neighbor replied.", targetId: "post-1", linkPath: "/posts/post-1",
            ct: TestContext.Current.CancellationToken);
        await session.SaveChangesAsync(TestContext.Current.CancellationToken);

        // Each active helper's inbox has the copy: same kind, same link,
        // OnBehalfOfId = the managed account, key carries the :for: suffix.
        await AssertHelperCopyAsync(store, helperA, managed, key, "post.reply", "/posts/post-1");
        await AssertHelperCopyAsync(store, helperB, managed, key, "post.reply", "/posts/post-1");
    }

    // ── An expired or revoked grant gets nothing ────────────────────────────

    [Fact]
    public async Task ExpiredGrant_NoCopyRow()
    {
        var (store, svc) = await BootAsync();

        const string managed = "user-ingrid";
        const string expiredHelper = "user-helper-expired";
        await PlantProfileAsync(store, managed, "ingrid@example.com", isManaged: true);
        await PlantProfileAsync(store, expiredHelper, "expired@example.com", isManaged: false);
        await PlantGrantsAsync(store, managed, expiredHelper, revoked: false, expired: true);

        await using var session = store.OpenSession(new Marten.Services.SessionOptions());
        const string key = "notification:post.reply:stable-reply-2";
        await svc.EmitAsync(session, managed, NotificationKinds.PostReply, key,
            "A neighbor replied.", targetId: "post-1", linkPath: "/posts/post-1",
            ct: TestContext.Current.CancellationToken);
        await session.SaveChangesAsync(TestContext.Current.CancellationToken);

        // The managed recipient's own inbox row is still stored (D7); the
        // expired grant's holder gets NO copy.
        await using var q = store.QuerySession();
        var own = await q.Query<Notification>()
            .Where(n => n.IdempotencyKey == key)
            .FirstOrDefaultAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(own);
        var expiredCopy = await q.Query<Notification>()
            .Where(n => n.RecipientId == expiredHelper && n.OnBehalfOfId == managed)
            .CountAsync(TestContext.Current.CancellationToken);
        Assert.Equal(0, expiredCopy);
    }

    [Fact]
    public async Task RevokedGrant_NoCopyRow()
    {
        var (store, svc) = await BootAsync();

        const string managed = "user-ingrid";
        const string revokedHelper = "user-helper-revoked";
        await PlantProfileAsync(store, managed, "ingrid@example.com", isManaged: true);
        await PlantProfileAsync(store, revokedHelper, "revoked@example.com", isManaged: false);
        await PlantGrantsAsync(store, managed, revokedHelper, revoked: true, expired: false);

        await using var session = store.OpenSession(new Marten.Services.SessionOptions());
        const string key = "notification:post.reply:stable-reply-3";
        await svc.EmitAsync(session, managed, NotificationKinds.PostReply, key,
            "A neighbor replied.", targetId: "post-1", linkPath: "/posts/post-1",
            ct: TestContext.Current.CancellationToken);
        await session.SaveChangesAsync(TestContext.Current.CancellationToken);

        await using var q = store.QuerySession();
        var revokedCopy = await q.Query<Notification>()
            .Where(n => n.RecipientId == revokedHelper && n.OnBehalfOfId == managed)
            .CountAsync(TestContext.Current.CancellationToken);
        Assert.Equal(0, revokedCopy);
    }

    // ── Harness ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Boots the scratch store with the M1 + M3 + M6 surfaces (the
    /// <see cref="ManagedRecipientNoMailTests"/> shape) and builds a real
    /// <see cref="NotificationService"/> over the frozen seams.
    /// </summary>
    private async Task<(IDocumentStore store, NotificationService svc)> BootAsync()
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

        var mailer = new NoopMailer();

        var userInfo = Substitute.For<IUserInfoService>();
        userInfo.GetProfileAsync(Arg.Any<string>())
            .Returns(ci => PlantProfileReadAsync(store, (string)ci[0]));
        // The new named-owner grant read the copy loop rides: live grants the
        // managed account granted TO this helper (active = not expired, not
        // revoked — DelegationGrant.IsActiveAt).
        userInfo.GetActiveHelpersAsync(Arg.Any<string>())
            .Returns(ci => PlantActiveHelpersAsync(store, (string)ci[0]));

        var svc = new NotificationService(store, userInfo, translator, mailer);
        return (store, svc);
    }

    private sealed class NoopMailer : IMailerStage
    {
        public Task StageAsync(
            IDocumentSession session,
            string idempotencyKey,
            string recipient,
            string subject,
            string body,
            CancellationToken ct = default) => Task.CompletedTask;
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

    /// <summary>
    /// Plants the delegation grant <c>owner → helper</c> directly on the
    /// scratch store (the grant document the new named-owner read queries).
    /// </summary>
    private static async Task PlantGrantsAsync(
        IDocumentStore store, string ownerId, string delegateId, bool revoked, bool expired)
    {
        var ct = TestContext.Current.CancellationToken;
        var now = DateTimeOffset.UtcNow;
        await using var w = store.OpenSession(new Marten.Services.SessionOptions());
        w.Store(new DelegationGrant
        {
            Id = Guid.NewGuid().ToString("N"),
            OwnerId = ownerId,
            DelegateId = delegateId,
            Scope = [AccessAction.Read.Id],
            From = now.AddDays(-1),
            To = expired ? now.AddHours(-1) : null,
            RevokedBy = revoked ? "global-admin" : null,
        });
        await w.SaveChangesAsync(ct);
    }

    /// <summary>
    /// The stand-in for the new named-owner grant read: every grant owned by
    /// <paramref name="ownerId"/> that is live at this instant (the same
    /// "active" predicate the real read uses — not expired, not revoked),
    /// projected to the helper's subject id.
    /// </summary>
    private static async Task<IReadOnlyList<string>> PlantActiveHelpersAsync(IDocumentStore store, string ownerId)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var q = store.QuerySession();
        var grants = await q.Query<DelegationGrant>()
            .Where(g => g.OwnerId == ownerId)
            .ToListAsync(ct);
        var now = DateTimeOffset.UtcNow;
        return grants
            .Where(g => g.IsActiveAt(g.DelegateId, now))
            .Select(g => g.DelegateId)
            .ToList();
    }

    private static async Task AssertHelperCopyAsync(
        IDocumentStore store, string helperId, string managed, string originalKey,
        string kind, string linkPath)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var q = store.QuerySession();
        var expectedKey = originalKey + ":for:" + helperId;
        var copy = await q.Query<Notification>()
            .Where(n => n.RecipientId == helperId && n.OnBehalfOfId == managed)
            .FirstOrDefaultAsync(ct);
        Assert.NotNull(copy);
        Assert.Equal(helperId, copy.RecipientId);
        Assert.Equal(managed, copy.OnBehalfOfId);
        Assert.Equal(kind, copy.Kind);
        Assert.Equal(linkPath, copy.LinkPath);
        Assert.Equal(expectedKey, copy.IdempotencyKey);
    }
}