using Krikbuzz.Api.Services;

namespace Krikbuzz.Api.Tests;

public sealed class DemoFixtureScheduleTests
{
    [Theory]
    [InlineData(1, "India", "Australia")]
    [InlineData(2, "India", "Australia")]
    [InlineData(3, "England", "South Africa")]
    [InlineData(4, "England", "South Africa")]
    [InlineData(5, "Pakistan", "New Zealand")]
    [InlineData(7, "Sri Lanka", "West Indies")]
    public void TwoInningsShareAFixtureThenRotateToAnotherPair(
        int innings,
        string home,
        string away)
    {
        var fixture = DemoFixtureSchedule.ForInnings(innings);

        Assert.Equal(home, fixture.Home.Name);
        Assert.Equal(away, fixture.Away.Name);
        Assert.NotEqual(fixture.Home.Name, fixture.Away.Name);
    }

    [Fact]
    public void BattingAndBowlingLineupsFollowTheFixtureSides()
    {
        var fixture = DemoFixtureSchedule.ForInnings(1);

        Assert.Equal(fixture.Home.Players, DemoFixtureSchedule.BattingLineupForInnings(1));
        Assert.Equal(fixture.Away.Players, DemoFixtureSchedule.BattingLineupForInnings(2));
        Assert.Equal(fixture.Away.Players[0], DemoFixtureSchedule.BowlerForOver(1, 1));
        Assert.Equal(fixture.Home.Players[0], DemoFixtureSchedule.BowlerForOver(2, 1));
    }

    [Fact]
    public void EveryScheduledFixtureHasTwoDifferentTeams()
    {
        for (var innings = 1; innings <= 8; innings += 2)
        {
            var fixture = DemoFixtureSchedule.ForInnings(innings);

            Assert.NotEqual(fixture.Home.Name, fixture.Away.Name);
        }
    }
}
