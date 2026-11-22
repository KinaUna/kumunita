using Kumunita.Core.Localization;
using Xunit;

namespace Kumunita.Core.Tests;

/// <summary>
/// IMPROVE-SOCIETY I02 — <see cref="TextDirection"/> pins: the closed RTL
/// list, region-subtag ignoring, case-insensitivity, the fail-safe LTR
/// default, and the list's closedness (a code outside the list is LTR — this
/// is what keeps it closed). Pure function — no fixtures needed.
/// </summary>
public class TextDirectionTests
{
    [Theory]
    [InlineData("ar")]
    [InlineData("he")]
    [InlineData("fa")]
    [InlineData("ur")]
    [InlineData("ps")]
    [InlineData("sd")]
    [InlineData("ug")]
    [InlineData("yi")]
    [InlineData("dv")]
    [InlineData("ckb")]
    public void ClosedListCodes_Are_Rtl(string code)
    {
        Assert.Equal(TextDirection.Rtl, TextDirection.For(code));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    [InlineData("fr")]
    [InlineData("da")]
    [InlineData("pl")]
    public void KnownLtrCodes_Are_Ltr(string code)
    {
        Assert.Equal(TextDirection.Ltr, TextDirection.For(code));
    }

    [Fact]
    public void RegionSubtag_Is_Ignored_Rtl()
    {
        Assert.Equal(TextDirection.Rtl, TextDirection.For("ar-EG"));
        Assert.Equal(TextDirection.Rtl, TextDirection.For("ar-XA"));
    }

    [Fact]
    public void RegionSubtag_Is_Ignored_Ltr()
    {
        Assert.Equal(TextDirection.Ltr, TextDirection.For("en-GB"));
    }

    [Theory]
    [InlineData("AR")]
    [InlineData("He")]
    [InlineData("CKB")]
    public void Matching_Is_CaseInsensitive_Rtl(string code)
    {
        Assert.Equal(TextDirection.Rtl, TextDirection.For(code));
    }

    [Theory]
    [InlineData("En")]
    [InlineData("De")]
    public void Matching_Is_CaseInsensitive_Ltr(string code)
    {
        Assert.Equal(TextDirection.Ltr, TextDirection.For(code));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void MissingOrWhitespaceCode_FailsSafe_To_Ltr(string? code)
    {
        Assert.Equal(TextDirection.Ltr, TextDirection.For(code));
    }

    [Fact]
    public void CodeOutsideTheClosedList_Is_Ltr()
    {
        // Closedness: a code that is *not* in the list is LTR — adding a
        // "reasonable" extra to the list breaks this test.
        Assert.Equal(TextDirection.Ltr, TextDirection.For("xx"));
    }
}
