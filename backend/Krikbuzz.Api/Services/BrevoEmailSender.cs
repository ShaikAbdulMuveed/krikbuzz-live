using System.Net.Http.Json;

namespace Krikbuzz.Api.Services;

public sealed class BrevoEmailSender(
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
        var fromEmail = configuration["Email:From"];
        var fromName = configuration["Email:FromName"] ?? "Krikbuzz Live";
        if (string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(fromEmail))
        {
            throw new EmailSenderException("Email delivery is not configured.");
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "https://api.brevo.com/v3/smtp/email");
        request.Headers.Add("api-key", apiKey);
        request.Content = JsonContent.Create(new
        {
            sender = new { name = fromName, email = fromEmail },
            to = new[] { new { email } },
            subject = EmailTemplate.Subject(purpose),
            textContent = EmailTemplate.PlainText(purpose, code),
            htmlContent = EmailTemplate.Html(purpose, code)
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
