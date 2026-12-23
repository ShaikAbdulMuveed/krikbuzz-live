using Krikbuzz.Api.Services;

namespace Krikbuzz.Api.Tests;

public sealed class PredictionScorerTests
{
    [Theory]
    [InlineData(0, "0-5")]
    [InlineData(5, "0-5")]
    [InlineData(6, "6-10")]
    [InlineData(10, "6-10")]
    [InlineData(11, "11+")]
    public void BucketForUsesInclusiveRunBoundaries(int runs, string expected)
    {
        Assert.Equal(expected, PredictionScorer.BucketFor(runs));
    }

    [Theory]
    [InlineData("0-5", 5, 10)]
    [InlineData("0-5", 6, 3)]
    [InlineData("0-5", 11, 0)]
    [InlineData("11+", 10, 3)]
    public void ScoreAwardsCorrectAndAdjacentBuckets(string predictedBucket, int actualRuns, int expected)
    {
        Assert.Equal(expected, PredictionScorer.Score(predictedBucket, actualRuns));
    }
}
