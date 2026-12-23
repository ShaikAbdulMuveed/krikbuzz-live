namespace Krikbuzz.Api.Services;

public sealed record SimulatedDeliveryOutcome(
    int BatterRuns,
    int Extras,
    int CompletedRuns,
    string? ExtraType,
    bool Wicket,
    string? DismissalType,
    bool LegalDelivery);

public static class T20DeliveryOutcomeGenerator
{
    public static SimulatedDeliveryOutcome Create(int outcomeRoll, int detailRoll, bool isFreeHit)
    {
        if (outcomeRoll is < 0 or > 99)
        {
            throw new ArgumentOutOfRangeException(nameof(outcomeRoll));
        }

        if (detailRoll is < 0 or > 99)
        {
            throw new ArgumentOutOfRangeException(nameof(detailRoll));
        }

        if (outcomeRoll < 6)
        {
            if (isFreeHit)
            {
                return outcomeRoll == 0
                    ? NewWicket("runOut")
                    : NewDotBall();
            }

            var dismissalType = detailRoll switch
            {
                < 30 => "bowled",
                < 65 => "caught",
                < 85 => "lbw",
                < 95 => "runOut",
                _ => "stumped"
            };
            return NewWicket(dismissalType);
        }

        if (outcomeRoll < 8)
        {
            return new SimulatedDeliveryOutcome(0, 1, 0, "wide", false, null, false);
        }

        if (outcomeRoll < 9)
        {
            var batterRuns = detailRoll % 5;
            return new SimulatedDeliveryOutcome(
                batterRuns,
                1,
                CompletedRunsForBatterRuns(batterRuns),
                "noBall",
                false,
                null,
                false);
        }

        if (outcomeRoll < 11)
        {
            var runs = 1 + detailRoll % 3;
            return new SimulatedDeliveryOutcome(0, runs, runs, "bye", false, null, true);
        }

        if (outcomeRoll < 13)
        {
            var runs = 1 + detailRoll % 3;
            return new SimulatedDeliveryOutcome(0, runs, runs, "legBye", false, null, true);
        }

        if (outcomeRoll < 41)
        {
            return NewDotBall();
        }

        var runsFromBat = outcomeRoll switch
        {
            < 71 => 1,
            < 84 => 2,
            < 86 => 3,
            < 96 => 4,
            _ => 6
        };
        return new SimulatedDeliveryOutcome(
            runsFromBat,
            0,
            CompletedRunsForBatterRuns(runsFromBat),
            null,
            false,
            null,
            true);
    }

    private static SimulatedDeliveryOutcome NewDotBall() =>
        new(0, 0, 0, null, false, null, true);

    private static SimulatedDeliveryOutcome NewWicket(string dismissalType) =>
        new(0, 0, 0, null, true, dismissalType, true);

    private static int CompletedRunsForBatterRuns(int batterRuns) =>
        batterRuns is 4 or 6 ? 0 : batterRuns;
}
