using POS.Application.Services.Money;
using Xunit;

namespace POS.Application.Tests;

public class MerchantNormalizerTests
{
    [Theory]
    [InlineData("  Coffee Island  ", "coffee island")]
    [InlineData("SKLAVENITIS 1234", "sklavenitis")]
    [InlineData("Sklavenitis #99", "sklavenitis")]
    [InlineData("AB Vassilopoulos-12", "ab vassilopoulos")]
    [InlineData("Cafe 12 Store 4", "cafe 12 store")]
    public void NormalisesTrimCaseAndTrailingStoreNumbers(string input, string expected)
    {
        Assert.Equal(expected, MerchantNormalizer.Normalize(input));
    }

    [Fact]
    public void MatchesRepeatsAfterNormalise()
    {
        Assert.True(MerchantNormalizer.Matches("Sklavenitis 441", "sklavenitis"));
        Assert.False(MerchantNormalizer.Matches("Sklavenitis", "Coffee Island"));
        Assert.False(MerchantNormalizer.Matches("", "coffee"));
    }
}
