using Krikbuzz.Api.Models;
using Krikbuzz.Api.Services;

namespace Krikbuzz.Api.Tests;

public sealed class PredictionMarketServiceTests
{
    [Theory]
    [InlineData(PredictionMarkets.NextOver)]
    [InlineData(PredictionMarkets.Powerplay)]
    [InlineData(PredictionMarkets.TenOvers)]
    [InlineData(PredictionMarkets.FifteenOvers)]
    [InlineData(PredictionMarkets.InningsTotal)]
    [InlineData(PredictionMarkets.Winner)]
    [InlineData(PredictionMarkets.TopBatter)]
    [InlineData(PredictionMarkets.TopBowler)]
    public void IsValidMarketRecognizesEverySupportedMarket(string market)
    {
        Assert.True(PredictionMarketService.IsValidMarket(market));
    }

    [Fact]
    public void IsValidMarketRejectsUnknownValues()
    {
        Assert.False(PredictionMarketService.IsValidMarket("anything"));
        Assert.False(PredictionMarketService.IsValidMarket(string.Empty));
    }

    [Fact]
    public void DynamicRangesStartAtTheCurrentScoreAndTrackProjection()
    {
        var ranges = PredictionMarketService.DynamicRanges(64, 36, 60, 85);

        Assert.Equal(4, ranges.Count);
        Assert.StartsWith("64-", ranges[0], StringComparison.Ordinal);
        Assert.Matches(@"^\d+-\d+$", ranges[0]);
        Assert.Matches(@"^\d+-\d+$", ranges[1]);
        Assert.Matches(@"^\d+-\d+$", ranges[2]);
        Assert.Matches(@"^\d+\+$", ranges[3]);
    }
}
