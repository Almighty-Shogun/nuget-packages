namespace AlmightyShogun.AspNet.Auth.Tests;

public sealed class UnknownAppExceptionTests
{
    [Theory]
    [InlineData("unknown.example.com")]
    [InlineData(null)]
    public void Constructor_WhenCreated_CarriesTheHost(string? host)
    {
        Assert.Equal(host, new UnknownAppException(host).Host);
    }
}
