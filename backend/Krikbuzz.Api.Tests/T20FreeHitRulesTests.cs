using Krikbuzz.Api.Services;

namespace Krikbuzz.Api.Tests;

public sealed class T20FreeHitRulesTests
{
    [Fact]
    public void NoBallTriggersNextDeliveryFreeHit()
    {
        Assert.True(T20FreeHitRules.IsNextDeliveryFreeHit(
            previousWasFreeHit: false,
            previousWasLegal: false,
            previousExtraType: "noBall"));
    }

    [Fact]
    public void WideOnFreeHitKeepsFreeHitForNextAttempt()
    {
        Assert.True(T20FreeHitRules.IsNextDeliveryFreeHit(
            previousWasFreeHit: true,
            previousWasLegal: false,
            previousExtraType: "wide"));
    }

    [Fact]
    public void LegalDeliveryConsumesFreeHit()
    {
        Assert.False(T20FreeHitRules.IsNextDeliveryFreeHit(
            previousWasFreeHit: true,
            previousWasLegal: true,
            previousExtraType: null));
    }
}
