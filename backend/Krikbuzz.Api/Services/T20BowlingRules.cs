namespace Krikbuzz.Api.Services;

public static class T20BowlingRules
{
    public const int BowlersPerSide = 5;
    public const int MaximumOversPerBowler = 4;

    public static int BowlerIndexForOver(int over)
    {
        if (over is < 1 or > CricketInningsRules.OversPerInnings)
        {
            throw new ArgumentOutOfRangeException(nameof(over));
        }

        return (over - 1) % BowlersPerSide;
    }
}
