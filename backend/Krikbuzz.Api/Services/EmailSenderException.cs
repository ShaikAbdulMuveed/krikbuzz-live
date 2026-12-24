namespace Krikbuzz.Api.Services;

public sealed class EmailSenderException(string message, Exception? innerException = null)
    : Exception(message, innerException);
