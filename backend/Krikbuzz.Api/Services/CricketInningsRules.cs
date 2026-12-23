namespace Krikbuzz.Api.Services;

public static class CricketInningsRules
{
    public const int OversPerInnings = 20;
    public const int WicketsPerInnings = 10;
    public const int LegalBallsPerInnings = OversPerInnings * 6;

    public static bool IsComplete(int legalBalls, int wickets) =>
        legalBalls >= LegalBallsPerInnings || wickets >= WicketsPerInnings;

    public static bool IsComplete(int legalBalls, int wickets, int runs, int? target) =>
        IsComplete(legalBalls, wickets) || target.HasValue && runs >= target.Value;

    public static bool CompletedRunsChangeStrike(int completedRuns) => completedRuns % 2 != 0;
}
