using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Krikbuzz.Api.Services;

public sealed class ResendEmailSender(
    HttpClient httpClient,
    IConfiguration configuration) : IEmailSender
{
    public async Task SendOtpAsync(
        string email,
        string code,
        string purpose,
        CancellationToken cancellationToken)
    {
        var apiKey = configuration["Email:ApiKey"];
        var from = configuration["Email:From"];
        if (string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(from))
        {
            throw new EmailSenderException("Email delivery is not configured.");
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "https://api.resend.com/emails");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Content = JsonContent.Create(new
        {
            from,
            to = new[] { email },
            subject = $"Krikbuzz Live: {purpose}",
            text = $"Your Krikbuzz Live verification code is {code}. It expires in 10 minutes."
        });

        HttpResponseMessage response;
        try
        {
            response = await httpClient.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            throw new EmailSenderException("The email provider could not be reached.", exception);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw new EmailSenderException(
                    $"The email provider returned HTTP {(int)response.StatusCode}.");
            }
        }
    }
}

public interface IEmailSender
{
    Task SendOtpAsync(
        string email,
        string code,
        string purpose,
        CancellationToken cancellationToken);
}
