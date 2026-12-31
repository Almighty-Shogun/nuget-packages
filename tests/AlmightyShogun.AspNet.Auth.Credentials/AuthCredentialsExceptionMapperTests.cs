using AlmightyShogun.AspNet.Core;
using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class AuthCredentialsExceptionMapperTests
{
    public static TheoryData<Exception, int, string, string> CredentialExceptions => new()
    {
        { new InvalidCredentialsException(), StatusCodes.Status401Unauthorized, "invalid_credentials", "auth.failed" },
        { new InvalidSessionException(), StatusCodes.Status401Unauthorized, "invalid_session", "auth.session-invalid" },
        { new InvalidTwoFactorCodeException(), StatusCodes.Status401Unauthorized, "invalid_two_factor_code", "auth.two-factor-invalid" },
        {
            new InvalidTwoFactorChallengeException(), StatusCodes.Status401Unauthorized, "invalid_two_factor_challenge",
            "auth.two-factor-challenge-invalid"
        },
        { new AccountDisabledException(), StatusCodes.Status403Forbidden, "account_disabled", "auth.disabled" },
        { new ConcurrentSessionUpdateException(), StatusCodes.Status409Conflict, "concurrent_session_update", "auth.session-update-conflict" },
        { new InvalidPasswordResetTokenException(), StatusCodes.Status410Gone, "invalid_password_reset_token", "passwords.token-invalid" },
        {
            new InvalidEmailVerificationTokenException(), StatusCodes.Status410Gone, "invalid_email_verification_token",
            "auth.email-verification-token-invalid"
        },
        { new PasswordMismatchException(), StatusCodes.Status422UnprocessableEntity, "password_mismatch", "passwords.mismatch" },
        { new PasswordReusedException(), StatusCodes.Status422UnprocessableEntity, "password_reused", "passwords.reused" },
        { new UsernameTakenException(), StatusCodes.Status422UnprocessableEntity, "username_taken", "auth.username-taken" },
        { new EmailTakenException(), StatusCodes.Status422UnprocessableEntity, "email_taken", "auth.email-taken" },
        { new AccountLockedException(DateTimeOffset.UnixEpoch), StatusCodes.Status423Locked, "account_locked_out", "auth.locked-out" }
    };

    [Theory]
    [MemberData(nameof(CredentialExceptions))]
    public void Map_WhenTheExceptionIsACredentialException_ReturnsTheDocumentedError(Exception exception, int statusCode, string code, string messageKey)
    {
        ErrorMapping? mapping = new AuthCredentialsExceptionMapper().Map(exception);

        Assert.NotNull(mapping);
        Assert.Equal(statusCode, mapping.StatusCode);
        Assert.Equal(code, mapping.Code);
        Assert.Equal(messageKey, mapping.MessageKey);
    }

    [Fact]
    public void Map_WhenTheAccountIsLocked_PassesTheLockoutEndAsTheOnlyParameter()
    {
        DateTimeOffset lockoutEnd = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);

        ErrorMapping? mapping = new AuthCredentialsExceptionMapper().Map(new AccountLockedException(lockoutEnd));

        Assert.Equal([lockoutEnd], mapping?.MessageParameters);
    }

    [Fact]
    public void Map_WhenTheExceptionIsAnyOtherOne_ReturnsNull()
        => Assert.Null(new AuthCredentialsExceptionMapper().Map(new InvalidOperationException()));
}
