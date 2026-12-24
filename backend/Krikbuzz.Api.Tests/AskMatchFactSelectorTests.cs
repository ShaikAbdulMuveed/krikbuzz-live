using Krikbuzz.Api.Services;

namespace Krikbuzz.Api.Tests;

public sealed class AskMatchFactSelectorTests
{
    [Fact]
    public void SelectFallback_ReturnsOnlyUnambiguousStoredFact()
    {
        var fact = new Dictionary<string, string>
        {
            ["topScorer"] = "A. Batter is the top scorer with 42 runs."
        };

        var answer = AskMatchFactSelector.SelectFallback(fact, "refusal");

        Assert.Equal(fact["topScorer"], answer);
    }

    [Fact]
    public void SelectFallback_RefusesAmbiguousStoredFacts()
    {
        var facts = new Dictionary<string, string>
        {
            ["score"] = "India have 120 runs.",
            ["runRate"] = "India's run rate is 8.00."
        };

        var answer = AskMatchFactSelector.SelectFallback(facts, "refusal");

        Assert.Equal("refusal", answer);
    }

    [Fact]
    public void SelectAnswerReturnsOnlyTheServerProvidedFact()
    {
        var facts = new Dictionary<string, string>
        {
            ["topScorer"] = "Arjun Mehta is the top scorer with 24 runs."
        };

        var answer = AskMatchFactSelector.SelectAnswer("{\"fact\":\"topScorer\"}", facts);

        Assert.Equal(facts["topScorer"], answer);
    }

    [Fact]
    public void SelectAnswerRefusesUnsupportedQuestions()
    {
        var answer = AskMatchFactSelector.SelectAnswer(
            "{\"fact\":null}",
            new Dictionary<string, string>());

        Assert.Null(answer);
    }

    [Fact]
    public void SelectAnswerRejectsAKeyOutsideTheStoredFacts()
    {
        Assert.Throws<AiProviderException>(() =>
            AskMatchFactSelector.SelectAnswer(
                "{\"fact\":\"inventedStatistic\"}",
                new Dictionary<string, string>()));
    }
}
