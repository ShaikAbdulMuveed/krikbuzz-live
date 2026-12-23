using Krikbuzz.Api.Services;

namespace Krikbuzz.Api.Tests;

public sealed class T20DeliveryOutcomeGeneratorTests
{
    [Fact]
    public void FreeHitAllowsOnlyRunOutAmongGeneratedDismissals()
    {
        var runOut = T20DeliveryOutcomeGenerator.Create(0, 90, isFreeHit: true);
        var restrictedDismissal = T20DeliveryOutcomeGenerator.Create(1, 0, isFreeHit: true);

        Assert.True(runOut.Wicket);
        Assert.Equal("runOut", runOut.DismissalType);
        Assert.False(restrictedDismissal.Wicket);
    }

    [Theory]
    [InlineData(6, "wide", 1, 0, false)]
    [InlineData(8, "noBall", 1, 2, false)]
    [InlineData(9, "bye", 3, 3, true)]
    [InlineData(11, "legBye", 3, 3, true)]
    public void ExtrasHaveCorrectLegalityAndCompletedRuns(
        int roll,
        string extraType,
        int extras,
        int completedRuns,
        bool legalDelivery)
    {
        var outcome = T20DeliveryOutcomeGenerator.Create(roll, 2, isFreeHit: false);

        Assert.Equal(extraType, outcome.ExtraType);
        Assert.Equal(extras, outcome.Extras);
        Assert.Equal(completedRuns, outcome.CompletedRuns);
        Assert.Equal(legalDelivery, outcome.LegalDelivery);
        Assert.False(outcome.Wicket);
    }

    [Fact]
    public void BoundariesDoNotCountAsCompletedRunsForStrikeChanges()
    {
        var four = T20DeliveryOutcomeGenerator.Create(86, 0, isFreeHit: false);
        var six = T20DeliveryOutcomeGenerator.Create(96, 0, isFreeHit: false);

        Assert.Equal(4, four.BatterRuns);
        Assert.Equal(0, four.CompletedRuns);
        Assert.Equal(6, six.BatterRuns);
        Assert.Equal(0, six.CompletedRuns);
    }

    [Fact]
    public void OrdinaryWicketsIncludeDismissalDetails()
    {
        var outcome = T20DeliveryOutcomeGenerator.Create(0, 0, isFreeHit: false);

        Assert.True(outcome.Wicket);
        Assert.Equal("bowled", outcome.DismissalType);
        Assert.True(outcome.LegalDelivery);
    }
}
