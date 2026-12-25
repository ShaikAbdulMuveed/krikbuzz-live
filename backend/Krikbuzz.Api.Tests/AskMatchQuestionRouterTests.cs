using Krikbuzz.Api.Services;

namespace Krikbuzz.Api.Tests;

public sealed class AskMatchQuestionRouterTests
{
    [Fact]
    public void FindRelevantFactsLimitsTopScorerQuestionsToStoredTopScorerFact()
    {
        var facts = new Dictionary<string, string>
        {
            ["score"] = "India have 40 runs.",
            ["topScorer"] = "Arjun Mehta has 20 runs."
        };

        var relevant = AskMatchQuestionRouter.FindRelevantFacts("Who has scored the most runs?", facts);

        Assert.Equal(new[] { "topScorer" }, relevant.Keys);
    }

    [Fact]
    public void FindRelevantFactsReturnsNoFactsForUnsupportedQuestions()
    {
        var relevant = AskMatchQuestionRouter.FindRelevantFacts(
            "What is the weather tomorrow?",
            new Dictionary<string, string> { ["score"] = "India have 40 runs." });

        Assert.Empty(relevant);
    }

    [Theory]
    [InlineData("How many runs do they need to win?", "chase")]
    [InlineData("Who is the top bowler?", "topBowler")]
    [InlineData("How many fours and sixes?", "boundaries")]
    [InlineData("What is the projected score?", "projectedScore")]
    public void FindRelevantFactsRoutesAdditionalStoredQuestions(
        string question,
        string expectedKey)
    {
        var facts = new Dictionary<string, string>
        {
            [expectedKey] = "stored fact"
        };

        var relevant = AskMatchQuestionRouter.FindRelevantFacts(question, facts);

        Assert.Equal(new[] { expectedKey }, relevant.Keys);
    }

    [Theory]
    [InlineData("Who will be the top scorer?")]
    [InlineData("How many overs are remaining?")]
    [InlineData("Who will win the match?")]
    public void FindRelevantFactsRefusesQuestionsAboutFutureOrUnavailableData(string question)
    {
        var relevant = AskMatchQuestionRouter.FindRelevantFacts(
            question,
            new Dictionary<string, string>
            {
                ["topScorer"] = "Arjun Mehta has 40 runs.",
                ["overs"] = "India have faced 10.0 overs."
            });

        Assert.Empty(relevant);
    }
}
