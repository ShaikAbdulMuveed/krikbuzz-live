namespace Krikbuzz.Api.Services;

public sealed class AiProviderException(
    string message,
    bool retryable,
    Exception? innerException = null) : Exception(message, innerException)
{
    public bool Retryable { get; } = retryable;
}
