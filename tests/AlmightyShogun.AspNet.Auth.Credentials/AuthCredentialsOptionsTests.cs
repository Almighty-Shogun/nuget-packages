using Microsoft.Extensions.Options;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class AuthCredentialsOptionsTests
{
    [Fact]
    public async Task AuthCredentialsOptions_WhenTheSectionIsAbsent_UsesTheDefaults()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(new Dictionary<string, string?>
        {
            ["AuthCredentials:TwoFactor:PeriodSeconds"] = null
        });

        AuthCredentialsOptions options = host.Services.GetRequiredService<IOptions<AuthCredentialsOptions>>().Value;

        Assert.Equal(30, options.AbsoluteSessionLifetimeDays);
        Assert.Equal(60, options.PasswordResetMinutes);
        Assert.Equal(1440, options.EmailVerificationMinutes);
        Assert.Equal(200, options.ForgotPasswordMinimumMilliseconds);
        Assert.False(options.Lockout.Enabled);
        Assert.Equal(5, options.Lockout.MaxFailedAttempts);
        Assert.Equal(15, options.Lockout.DurationMinutes);
        Assert.Null(options.TwoFactor.Issuer);
        Assert.Equal(10, options.TwoFactor.RecoveryCodeCount);
        Assert.Equal(6, options.TwoFactor.Digits);
        Assert.Equal(30, options.TwoFactor.PeriodSeconds);
        Assert.Equal(10, options.TwoFactor.PendingSecretMinutes);
        Assert.Equal(5, options.TwoFactor.ChallengeMinutes);
    }

    [Fact]
    public async Task AuthCredentialsOptions_WhenTheSectionHasValues_BindsThemIncludingTheNestedObjects()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(new Dictionary<string, string?>
        {
            ["AuthCredentials:PasswordResetMinutes"] = "15",
            ["AuthCredentials:Lockout:Enabled"] = "true",
            ["AuthCredentials:Lockout:MaxFailedAttempts"] = "7",
            ["AuthCredentials:TwoFactor:Issuer"] = "Example",
            ["AuthCredentials:TwoFactor:ChallengeMinutes"] = "2"
        });

        AuthCredentialsOptions options = host.Services.GetRequiredService<IOptions<AuthCredentialsOptions>>().Value;

        Assert.Equal(15, options.PasswordResetMinutes);
        Assert.True(options.Lockout.Enabled);
        Assert.Equal(7, options.Lockout.MaxFailedAttempts);
        Assert.Equal("Example", options.TwoFactor.Issuer);
        Assert.Equal(2, options.TwoFactor.ChallengeMinutes);
    }

    [Fact]
    public async Task AuthCredentialsOptions_WhenTheAbsoluteLifetimeIsEmpty_RemovesTheCap()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(new Dictionary<string, string?>
        {
            ["AuthCredentials:AbsoluteSessionLifetimeDays"] = ""
        });

        Assert.Null(host.Services.GetRequiredService<IOptions<AuthCredentialsOptions>>().Value.AbsoluteSessionLifetimeDays);
    }

    [Theory]
    [InlineData("AuthCredentials:AbsoluteSessionLifetimeDays", "0")]
    [InlineData("AuthCredentials:AbsoluteSessionLifetimeDays", "36501")]
    [InlineData("AuthCredentials:PasswordResetMinutes", "0")]
    [InlineData("AuthCredentials:EmailVerificationMinutes", "0")]
    [InlineData("AuthCredentials:ForgotPasswordMinimumMilliseconds", "0")]
    [InlineData("AuthCredentials:Lockout:MaxFailedAttempts", "0")]
    [InlineData("AuthCredentials:Lockout:DurationMinutes", "0")]
    [InlineData("AuthCredentials:TwoFactor:RecoveryCodeCount", "0")]
    [InlineData("AuthCredentials:TwoFactor:RecoveryCodeCount", "51")]
    [InlineData("AuthCredentials:TwoFactor:Digits", "5")]
    [InlineData("AuthCredentials:TwoFactor:Digits", "9")]
    [InlineData("AuthCredentials:TwoFactor:PeriodSeconds", "14")]
    [InlineData("AuthCredentials:TwoFactor:PeriodSeconds", "121")]
    [InlineData("AuthCredentials:TwoFactor:PendingSecretMinutes", "0")]
    [InlineData("AuthCredentials:TwoFactor:PendingSecretMinutes", "61")]
    [InlineData("AuthCredentials:TwoFactor:ChallengeMinutes", "0")]
    public async Task AuthCredentialsOptions_WhenAValueIsOutOfRange_StopsTheHostAtStartup(string key, string value)
    {
        OptionsValidationException exception = await Assert.ThrowsAsync<OptionsValidationException>(()
            => CredentialsHost.StartAsync(new Dictionary<string, string?> { [key] = value }));

        Assert.Contains(key.Split(':')[^1], string.Join(" ", exception.Failures));
    }

    [Theory]
    [InlineData("AuthCredentials:AbsoluteSessionLifetimeDays", "36500")]
    [InlineData("AuthCredentials:TwoFactor:RecoveryCodeCount", "50")]
    [InlineData("AuthCredentials:TwoFactor:Digits", "8")]
    [InlineData("AuthCredentials:TwoFactor:PeriodSeconds", "15")]
    [InlineData("AuthCredentials:TwoFactor:PendingSecretMinutes", "60")]
    [InlineData("AuthCredentials:Lockout:MaxFailedAttempts", "1")]
    public async Task AuthCredentialsOptions_WhenAValueIsAtTheEdgeOfItsRange_StartsTheHost(string key, string value)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(new Dictionary<string, string?> { [key] = value });
    }
}
