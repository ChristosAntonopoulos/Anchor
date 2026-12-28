using POS.Application.Services.LockScreen;
using POS.Core.Exceptions;
using Xunit;

namespace POS.Application.Tests;

public class LockScreenQuoteCatalogTests
{
    [Fact]
    public void SeedCatalogHasOneHundredQuotes()
    {
        var quotes = LockScreenQuoteCatalog.Load();
        Assert.Equal(LockScreenQuoteCatalog.ExpectedCount, quotes.Count);
        Assert.All(quotes, q =>
        {
            Assert.False(string.IsNullOrWhiteSpace(q.Text));
            Assert.False(string.IsNullOrWhiteSpace(q.Author));
        });
        Assert.Contains(quotes, q => q.Author == "Marcus Aurelius");
        Assert.Contains(quotes, q => q.Text.Contains("master of himself"));
    }

    [Fact]
    public void RulesRejectEmptyQuote()
    {
        Assert.Throws<ValidationException>(() => LockScreenQuoteRules.NormalizeText("  "));
        Assert.Throws<ValidationException>(() => LockScreenQuoteRules.NormalizeAuthor(""));
    }

    [Fact]
    public void TimeoutClampsToBatterySafeRange()
    {
        Assert.Equal(18, LockScreenQuoteRules.ClampTimeout(null));
        Assert.Equal(10, LockScreenQuoteRules.ClampTimeout(3));
        Assert.Equal(60, LockScreenQuoteRules.ClampTimeout(120));
        Assert.Equal(20, LockScreenQuoteRules.ClampTimeout(20));
    }
}
