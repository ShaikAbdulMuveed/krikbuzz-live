using Krikbuzz.Api.Services;

namespace Krikbuzz.Api.Tests;

public sealed class EmailValidatorTests
{
    [Theory]
    [InlineData("fan@example.com", "fan@example.com")]
    [InlineData(" Fan.Name+tag@Example.COM ", "fan.name+tag@example.com")]
    public void TryNormalizeAcceptsCompleteEmailAddresses(string input, string expected)
    {
        Assert.True(EmailValidator.TryNormalize(input, out var email, out var normalized));
        Assert.Equal(expected, email);
        Assert.Equal(expected.ToUpperInvariant(), normalized);
    }

    [Theory]
    [InlineData("")]
    [InlineData("plainaddress")]
    [InlineData("fan@localhost")]
    [InlineData("fan@example")]
    [InlineData("fan @example.com")]
    [InlineData("fan@example.c")]
    public void TryNormalizeRejectsIncompleteOrInvalidAddresses(string input)
    {
        Assert.False(EmailValidator.TryNormalize(input, out _, out _));
    }
}
