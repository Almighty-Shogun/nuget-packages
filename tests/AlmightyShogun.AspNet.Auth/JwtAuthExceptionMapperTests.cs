using Microsoft.AspNetCore.Http;
using AlmightyShogun.AspNet.Core;

namespace AlmightyShogun.AspNet.Auth.Tests;

public sealed class JwtAuthExceptionMapperTests
{
    public static TheoryData<Exception, int, string, string> AuthExceptions => new()
    {
        { new MissingUserIdClaimException(), StatusCodes.Status401Unauthorized, "missing_user_id_claim", "auth.missing-user-id" },
        { new MissingRefreshTokenException(), StatusCodes.Status401Unauthorized, "missing_refresh_token", "auth.missing-refresh-token" },
        { new UnknownAppException("unknown.example.com"), StatusCodes.Status403Forbidden, "unknown_app", "auth.unknown-app" }
    };

    [Theory]
    [MemberData(nameof(AuthExceptions))]
    public void Map_WhenTheExceptionIsAnAuthException_ReturnsTheDocumentedMapping(
        Exception exception,
        int statusCode,
        string code,
        string messageKey
    )
    {
        ErrorMapping? mapping = new JwtAuthExceptionMapper().Map(exception);

        Assert.NotNull(mapping);

        Assert.Equal(statusCode, mapping.StatusCode);
        Assert.Equal(code, mapping.Code);
        Assert.Equal(messageKey, mapping.MessageKey);
        Assert.Empty(mapping.MessageParameters);
    }

    [Fact]
    public void Map_WhenTheExceptionIsNotAnAuthException_ReturnsNull()
    {
        Assert.Null(new JwtAuthExceptionMapper().Map(new InvalidOperationException()));
    }
}
