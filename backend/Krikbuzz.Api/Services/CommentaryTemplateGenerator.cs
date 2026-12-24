using Krikbuzz.Api.Models;

namespace Krikbuzz.Api.Services;

public static class CommentaryTemplateGenerator
{
    public static string Generate(BallDelivery ball)
    {
        var prefix = ball.IsFreeHit ? "Free hit. " : string.Empty;
        if (ball.Wicket)
        {
            return prefix + FormatWicket(ball);
        }

        if (ball.Extras > 0 && !string.IsNullOrWhiteSpace(ball.ExtraType))
        {
            return $"{prefix}{FormatExtraType(ball.ExtraType)}: {FormatRuns(ball.TotalRuns)} added.";
        }

        if (ball.TotalRuns == 0)
        {
            return $"{prefix}{ball.BatterName}: no run.";
        }

        if (ball.BatterRuns == 4 && ball.Extras == 0)
        {
            return $"{prefix}Four runs to {ball.BatterName}.";
        }

        if (ball.BatterRuns == 6 && ball.Extras == 0)
        {
            return $"{prefix}Six runs to {ball.BatterName}.";
        }

        if (ball.Extras > 0)
        {
            return $"{prefix}{ball.BatterName}: {FormatRuns(ball.TotalRuns)} total, {ball.Extras} extras.";
        }

        return $"{prefix}{ball.BatterName}: {FormatRuns(ball.TotalRuns)}.";
    }

    private static string FormatWicket(BallDelivery ball)
    {
        var dismissal = ball.DismissalType switch
        {
            "bowled" => "bowled",
            "caught" => "caught",
            "lbw" => "lbw",
            "runOut" => "run out",
            "stumped" => "stumped",
            _ => "dismissed"
        };
        var wicket = string.IsNullOrWhiteSpace(ball.DismissedBatterName)
            ? $"Wicket: {dismissal}."
            : $"{ball.DismissedBatterName} {dismissal}.";

        return $"{wicket} {FormatRuns(ball.TotalRuns)} added.";
    }

    private static string FormatExtraType(string extraType) =>
        extraType switch
        {
            "wide" => "Wide",
            "noBall" => "No-ball",
            "bye" => "Bye",
            "legBye" => "Leg-bye",
            _ => "Extra"
        };

    private static string FormatRuns(int runs) =>
        $"{runs} {(runs == 1 ? "run" : "runs")}";
}
