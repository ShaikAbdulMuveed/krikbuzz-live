using Krikbuzz.Api.Services;

namespace Krikbuzz.Api.Tests;

public sealed class AskMatchFactSelectorTests
{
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
