using Kumunita.Core;
using Kumunita.Core.Authorization;
using Kumunita.Core.Localization;
using Marten;
using Marten.Services;
using Xunit;

namespace Kumunita.Core.Tests.Localization;

/// <summary>
/// The reviewed <b>count</b> alongside <see cref="LanguageCompleteness.ReviewedPercent"/>
/// (ADR 0005): the percent is a whole number over the `en` universe, so on a
/// ~2,946-key universe fixing a handful of strings still reads `0 %` — the
/// fraction ("{reviewed} of {total} reviewed") is what moves observably
/// when a translator fixes ten strings. The count and the percent share the
/// same reviewed definition (not on `_unreviewed.json`, or a stored text
/// differing from the bundled baseline) — the percent's integer semantics
/// and the review definition are unchanged.
/// </summary>
public class ReviewedCountTests(PostgresFixture fixture)
{
    [Fact(DisplayName = "ReviewedCount: a handful of overrides moves the count while the percent still reads 0")]
    public async Task ReviewedCount_Moves_On_A_Handful_Of_Overrides_While_Percent_Stays_Zero()
    {
        var store = await BootStoreAsync();
        // A small stand-in universe (the real one is ~2,946 keys) drawn from
        // the real bundled de baseline — all present in de at the baseline
        // text, so all unreviewed until a community override differs.
        var keys = KnownTranslationKeys.DeValues.Keys
            .Where(k => k.StartsWith("nav.", StringComparison.Ordinal))
            .Take(20).ToArray();
        Assert.Equal(20, keys.Length);
        foreach (var key in keys)
        {
            await SeedRow(store, "en", key, KnownTranslationKeys.EnValues[key]);
            await SeedRow(store, "de", key, KnownTranslationKeys.DeValues[key]);
        }

        var svc = new LocalizationService(store);
        var before = await svc.GetCompletenessAsync("de");
        Assert.Equal(20, before.TotalKeys);
        Assert.Equal(0, before.ReviewedCount);

        // Fix 2 strings (a handful, like the translator journey's ten).
        await SeedRow(store, "de", keys[0], "Community edit 1");
        await SeedRow(store, "de", keys[1], "Community edit 2");

        var after = await svc.GetCompletenessAsync("de");
        Assert.Equal(2, after.ReviewedCount);
        Assert.Equal(20, after.TotalKeys);
        // The percent is still a whole number (2 of 20 = 10), but the count
        // is the signal that moves on a handful of fixes — on the real
        // ~2,946-key universe the same two fixes would still read 0 %.
        Assert.Equal(10, after.ReviewedPercent);
    }

    [Fact(DisplayName = "ReviewedCount: no en universe gives 0 of 0")]
    public async Task ReviewedCount_No_Universe_Gives_Zero_Of_Zero()
    {
        var store = await BootStoreAsync();
        var completeness = await new LocalizationService(store).GetCompletenessAsync("de");
        Assert.Equal(0, completeness.ReviewedCount);
        Assert.Equal(0, completeness.TotalKeys);
    }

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
        });
        await store.Storage.Database.ApplyAllConfiguredChangesToDatabaseAsync(
            null, null, TestContext.Current.CancellationToken);
        return store;
    }

    private static async Task SeedRow(IDocumentStore store, string languageCode, string key, string text)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var session = store.OpenSession(new SessionOptions());
        var existing = await session
            .Query<TranslationResource>()
            .Where(t => t.Key == key && t.LanguageCode == languageCode)
            .FirstOrDefaultAsync(ct);
        if (existing is null)
            session.Store(new TranslationResource
            {
                Id = Guid.NewGuid().ToString("N"),
                Key = key,
                LanguageCode = languageCode,
                Text = text
            });
        else
        {
            existing.Text = text;
            session.Store(existing);
        }
        await session.SaveChangesAsync(ct);
    }
}
