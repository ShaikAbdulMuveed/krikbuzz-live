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
            "prediction rule",
            "predict rule",
            "how do predictions work",
            "how does prediction work",
            "prediction points",
            "points for prediction",
            "how scoring works",
            "prediction scoring",
            "when do predictions lock",
            "prediction lock",
            "prediction market"))
        {
            return SelectFact(facts, "predictionRules");
        }

        if (ContainsAny(
            normalized,
            "leaderboard rule",
            "how leaderboard works",
            "how do leaderboard points work",
            "leaderboard points"))
        {
            return SelectFact(facts, "leaderboardRules");
        }

        if (ContainsAny(
            normalized,
            "chat rule",
            "chat limit",
            "fan chat limit",
            "messages in 10",
            "moderation",
            "why was my message blocked"))
        {
            return SelectFact(facts, "chatRules");
        }

        if (ContainsAny(
            normalized,
            "need to sign in",
            "need to login",
            "sign in required",
            "email verification",
            "verified account",
            "display name login",
            "username",
            "sign in with my name",
            "why can't i post",
            "why cant i post",
            "why can't i predict",
            "why cant i predict"))
        {
            return SelectFact(facts, "accountRules");
        }

        if (ContainsAny(
            normalized,
            "what can you answer",
            "what can i ask",
            "what questions",
            "how can you help",
            "what do you know"))
        {
            return SelectFact(facts, "askHelp");
        }

        if (ContainsAny(
            normalized,
            "will",
            "predict",
            "prediction",
            "expected",
            "forecast",
            "overs are remaining",
            "overs remaining",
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

            if (ContainsAny(normalized, "target", "required rate", "runs needed", "need to win", "runs to win", "remaining balls", "left to win"))
            {
                keys.Add("chase");
            }

            if (ContainsAny(normalized, "projected", "expected final", "finish on"))
            {
                keys.Add("projectedScore");
            }

            if (ContainsAny(normalized, "top bowler", "best bowler", "most wickets", "leading wicket"))
            {
                keys.Add("topBowler");
            }

            if (ContainsAny(normalized, "boundary", "boundaries", "fours", "sixes"))
            {
                keys.Add("boundaries");
            }

            if (ContainsAny(normalized, "current over", "this over", "runs this over"))
            {
                keys.Add("currentOver");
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

    private static IReadOnlyDictionary<string, string> SelectFact(
        IReadOnlyDictionary<string, string> facts,
        string key) =>
        facts.TryGetValue(key, out var value)
            ? new Dictionary<string, string>(StringComparer.Ordinal) { [key] = value }
            : new Dictionary<string, string>(StringComparer.Ordinal);

    private static bool ContainsAny(string question, params string[] phrases) =>
        phrases.Any(question.Contains);
}
