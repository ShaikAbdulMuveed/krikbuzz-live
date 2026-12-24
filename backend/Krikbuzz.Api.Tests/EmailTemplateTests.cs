using Krikbuzz.Api.Models;
using Krikbuzz.Api.Services;

namespace Krikbuzz.Api.Tests;

public sealed class EmailTemplateTests
{
    [Theory]
    [InlineData(EmailOtpPurposes.VerifyEmail, "Verify your Krikbuzz Live email")]
    [InlineData(EmailOtpPurposes.ChangeEmail, "Confirm your new Krikbuzz Live email")]
    [InlineData(EmailOtpPurposes.ResetPassword, "Reset your Krikbuzz Live password")]
    public void SubjectIsSpecificToTheSecurityAction(string purpose, string expected)
    {
        Assert.Equal(expected, EmailTemplate.Subject(purpose));
    }

    [Fact]
    public void ContentIncludesTheCodeAndSecurityGuidance()
    {
        var text = EmailTemplate.PlainText(EmailOtpPurposes.VerifyEmail, "123456");
        var html = EmailTemplate.Html(EmailOtpPurposes.VerifyEmail, "123456");

        Assert.Contains("123456", text);
        Assert.Contains("123456", html);
        Assert.Contains("expires in 10 minutes", text);
        Assert.Contains("Never share it", html);
    }
}
