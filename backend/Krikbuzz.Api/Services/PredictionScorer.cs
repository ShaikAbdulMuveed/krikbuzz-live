namespace Krikbuzz.Api.Services;

public static class PredictionScorer
{
    public const string LowBucket = "0-5";
    public const string MediumBucket = "6-10";
    public const string HighBucket = "11+";

    public static bool IsValidBucket(string bucket) =>
        bucket is LowBucket or MediumBucket or HighBucket;

    public static string BucketFor(int runs) => runs switch
    {
        <= 5 => LowBucket,
        <= 10 => MediumBucket,
        _ => HighBucket
    };

    public static int Score(string predictedBucket, int actualRuns)
    {
        var predictedIndex = BucketIndex(predictedBucket);
        var actualIndex = BucketIndex(BucketFor(actualRuns));
        var difference = Math.Abs(predictedIndex - actualIndex);
        return difference switch
        {
            0 => 10,
            1 => 3,
            _ => 0
        };
    }

    private static int BucketIndex(string bucket) => bucket switch
    {
        LowBucket => 0,
        MediumBucket => 1,
        HighBucket => 2,
        _ => throw new ArgumentOutOfRangeException(nameof(bucket), bucket, "Unknown prediction bucket.")
    };
}
