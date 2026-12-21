using Kumunita.Core;
using Kumunita.Core.Authorization;
using Kumunita.Core.Localization;
using Marten;
using Marten.Services;
using Xunit;

namespace Kumunita.Core.Tests.Localization;

/// <summary>
/// <see cref="LanguageCompleteness.ReviewedPercent"/> (ADR 0005; the
/// machine-translated baseline's review state): a key counts as reviewed
/// when it is not on the language's `_unreviewed.json` list, **or** a
/// community override row exists — a stored text that differs from the
/// bundled baseline (the resident's own edit, `UpsertTranslationAsync`).
/// A stored row that still equals the bundled baseline is not reviewed.
/// </summary>
public class ReviewedPercentTests(PostgresFixture fixture)
{
    [Fact(DisplayName = "ReviewedPercent: an override row differing from the bundled baseline counts as reviewed")]
    public async Task Override_Row_Differing_From_Baseline_Counts_As_Reviewed()
    {
        var store = await BootStoreAsync();
        await SeedRow(store, "en", "nav.home", "Home");
        await SeedRow(store, "en", "nav.groups", "Groups");
        // Both keys present in de, stored at the bundled baseline text —
        // unreviewed until an override differs from the baseline.
        await SeedRow(store, "de", "nav.home", KnownTranslationKeys.DeValues["nav.home"]);
        await SeedRow(store, "de", "nav.groups", KnownTranslationKeys.DeValues["nav.groups"]);

        var svc = new LocalizationService(store);
        var before = await svc.GetCompletenessAsync("de");
        Assert.Equal(0, before.ReviewedPercent); // baseline text only: nothing reviewed

        // A community override: the stored text now differs from the bundled baseline.
        await SeedRow(store, "de", "nav.home", "Startseite (community edit)");

        var after = await svc.GetCompletenessAsync("de");
        Assert.Equal(50, after.ReviewedPercent); // 1 of 2 present keys reviewed
    }

    [Fact(DisplayName = "ReviewedPercent: an override row equal to the baseline does not count")]
    public async Task Override_Row_Equal_To_Baseline_Does_Not_Count()
    {
        var store = await BootStoreAsync();
        await SeedRow(store, "en", "nav.home", "Home");
        await SeedRow(store, "de", "nav.home", KnownTranslationKeys.DeValues["nav.home"]);

        var completeness = await new LocalizationService(store).GetCompletenessAsync("de");
        Assert.Equal(0, completeness.ReviewedPercent);
    }

    [Fact(DisplayName = "ReviewedPercent: no en universe gives 0, never a divide-by-zero")]
    public async Task No_Universe_Gives_Zero()
    {
        var store = await BootStoreAsync();
        var completeness = await new LocalizationService(store).GetCompletenessAsync("de");
        Assert.Equal(0, completeness.ReviewedPercent);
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
