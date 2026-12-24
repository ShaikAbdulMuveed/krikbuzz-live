using System.Text.Json;

namespace Krikbuzz.Api.Services;

public static class AskMatchFactSelector
{
    public static string SelectFallback(
        IReadOnlyDictionary<string, string> facts,
        string refusal) =>
        facts.Count == 1 ? facts.Values.Single() : refusal;

    public static string? SelectAnswer(
        string completion,
        IReadOnlyDictionary<string, string> facts)
    {
        try
        {
            using var document = JsonDocument.Parse(completion);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("fact", out var selectedFact))
            {
                throw new JsonException("The response did not contain a fact selection.");
            }

            if (selectedFact.ValueKind == JsonValueKind.Null)
            {
                return null;
            }

            if (selectedFact.ValueKind != JsonValueKind.String
                || !facts.TryGetValue(selectedFact.GetString() ?? string.Empty, out var answer))
            {
                throw new JsonException("The response selected an unknown match fact.");
            }

            return answer;
        }
        catch (JsonException exception)
        {
            throw new AiProviderException(
                "The Ask-the-match model returned an invalid fact selection.",
                retryable: false,
                exception);
        }
    }
}
