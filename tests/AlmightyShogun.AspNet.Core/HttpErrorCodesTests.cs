namespace AlmightyShogun.AspNet.Core.Tests;

public sealed class HttpErrorCodesTests
{
    [Theory]
    [InlineData(400, "bad_request")]
    [InlineData(404, "not_found")]
    [InlineData(500, "internal_server_error")]
    [InlineData(203, "non_authoritative_information")]
    [InlineData(418, "im_a_teapot")]
    [InlineData(505, "http_version_not_supported")]
    public void FromStatusCode_WhenTheReasonPhraseIsKnown_ReturnsItInSnakeCase(int statusCode, string expected)
    {
        Assert.Equal(expected, HttpErrorCodes.FromStatusCode(statusCode));
    }

    [Fact]
    public void FromStatusCode_WhenTheStatusCodeIs425_ReturnsTooEarly()
    {
        Assert.Equal("too_early", HttpErrorCodes.FromStatusCode(425));
    }

    [Theory]
    [InlineData(299)]
    [InlineData(599)]
    [InlineData(999)]
    public void FromStatusCode_WhenNoReasonPhraseIsKnown_ReturnsTheGenericCode(int statusCode)
    {
        Assert.Equal($"http_error_{statusCode}", HttpErrorCodes.FromStatusCode(statusCode));
    }
}
