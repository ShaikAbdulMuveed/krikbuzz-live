using System.ComponentModel.DataAnnotations;

namespace Krikbuzz.Api.Contracts;

public sealed record WebPushPublicKeyResponse(string PublicKey);

public sealed class WebPushSubscribeRequest
{
    [Required, MaxLength(2048), Url]
    public string Endpoint { get; init; } = string.Empty;

    [Required, MaxLength(512)]
    public string P256dh { get; init; } = string.Empty;

    [Required, MaxLength(512)]
    public string Auth { get; init; } = string.Empty;
}

public sealed class WebPushUnsubscribeRequest
{
    [Required, MaxLength(2048), Url]
    public string Endpoint { get; init; } = string.Empty;
}
