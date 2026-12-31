namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class TokenHasherTests
{
    [Theory]
    [InlineData("abc", "BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD")]
    [InlineData("", "E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855")]
    public void Hash_WhenGivenAToken_ReturnsItsUppercaseHexSha256(string token, string expected)
        => Assert.Equal(expected, TokenHasher.Hash(token));

    [Fact]
    public void Hash_WhenTheTokenHasNonAsciiCharacters_HashesItsUtf8Bytes()
        => Assert.Equal(TokenHasher.Hash("é"), Convert.ToHexString(System.Security.Cryptography.SHA256.HashData([0xC3, 0xA9])));
}
