using System.Net.Mail;

namespace Krikbuzz.Api.Services;

public static class EmailValidator
{
    public static bool TryNormalize(string? input, out string email, out string normalizedEmail)
    {
        email = input?.Trim() ?? string.Empty;
        normalizedEmail = email.ToUpperInvariant();
        if (email.Length is 0 or > 320 || email.Any(char.IsWhiteSpace))
        {
            return false;
        }

        try
        {
            var parsed = new MailAddress(email);
            var at = email.LastIndexOf('@');
            var dot = email.LastIndexOf('.');
            if (!string.Equals(parsed.Address, email, StringComparison.OrdinalIgnoreCase)
                || at <= 0
                || dot <= at + 1
                || dot >= email.Length - 2)
            {
                return false;
            }

            email = parsed.Address.ToLowerInvariant();
            normalizedEmail = email.ToUpperInvariant();
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
