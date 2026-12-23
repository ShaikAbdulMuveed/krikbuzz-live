namespace Krikbuzz.Api.Services;

public static class AskMatchQuestionRouter
{
    public static IReadOnlyDictionary<string, string> FindRelevantFacts(
        string question,
        IReadOnlyDictionary<string, string> facts)
    {
        var normalized = question.ToLowerInvariant();
        if (ContainsAny(
            normalized,
            "will",
            "predict",
            "prediction",
            "expected",
            "forecast",
            "remaining",
            " left",
            "next over",
            "next innings",
            "winner",
            "win the match"))
        {
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }

        var keys = new List<string>();

        if (ContainsAny(normalized, "top scorer", "top-scorer", "highest scorer", "most runs"))
        {
            keys.Add("topScorer");
        }
        else
        {
            if (ContainsAny(normalized, "score", "runs"))
            {
                keys.Add("score");
            }

            if (ContainsAny(normalized, "how many wickets", "wickets lost", "wicket count"))
            {
                keys.Add("wickets");
            }

            if (ContainsAny(normalized, "overs", "how many overs"))
            {
                keys.Add("overs");
            }

            if (ContainsAny(normalized, "run rate", "scoring rate"))
            {
                keys.Add("runRate");
            }

            if (ContainsAny(normalized, "last ball", "last delivery", "latest delivery"))
            {
                keys.Add("lastBall");
            }
        }

        return facts
            .Where(fact => keys.Contains(fact.Key, StringComparer.Ordinal))
            .ToDictionary(fact => fact.Key, fact => fact.Value, StringComparer.Ordinal);
    }

    private static bool ContainsAny(string question, params string[] phrases) =>
        phrases.Any(question.Contains);
}
