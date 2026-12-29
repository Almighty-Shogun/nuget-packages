using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace AlmightyShogun.AspNet.Auth.Tests;

public sealed class AuthSigningKeyTests
{
    [Theory]
    [InlineData("0123456789abcdef0123456789abcdef")]
    [InlineData("éééééééééééééééé")]
    [InlineData(TestConfiguration.Secret)]
    public void Create_WhenTheSecretEncodesToAtLeast32Bytes_ReturnsAKeyOfItsUtf8Bytes(string secret)
    {
        SymmetricSecurityKey key = AuthSigningKey.Create(secret);

        Assert.Equal(Encoding.UTF8.GetBytes(secret), key.Key);
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("0123456789abcdef0123456789abcde", 31)]
    [InlineData("ééééééééééééééé", 30)]
    public void Create_WhenTheSecretEncodesToFewerThan32Bytes_Throws(string secret, int byteCount)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => AuthSigningKey.Create(secret));

        Assert.Equal(
            $"Auth:Secret must encode to at least 32 bytes for HMAC-SHA256 signing, but is {byteCount}.",
            exception.Message
        );
    }
}
