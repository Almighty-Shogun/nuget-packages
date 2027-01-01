using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.MaintenanceMode.Tests;

public sealed class MaintenancePathTests
{
    [Theory]
    [InlineData("/health", "/health")]
    [InlineData("health", "/health")]
    [InlineData("/health/", "/health")]
    [InlineData("/health//", "/health")]
    [InlineData(" /health ", "/health")]
    [InlineData("/api/v1/", "/api/v1")]
    [InlineData("/", "/")]
    [InlineData("//", "/")]
    public void Normalize_WhenGivenAPath_ReturnsItWithALeadingAndNoTrailingSlash(string path, string expected)
    {
        Assert.Equal(expected, MaintenancePath.Normalize(path).Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Normalize_WhenThePathIsBlankAndNoFallbackIsGiven_ReturnsAnEmptyPath(string? path)
    {
        Assert.False(MaintenancePath.Normalize(path).HasValue);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Normalize_WhenThePathIsBlank_NormalizesTheFallback(string? path)
    {
        Assert.Equal("/maintenance", MaintenancePath.Normalize(path, "maintenance/").Value);
    }

    [Theory]
    [InlineData("/", true)]
    [InlineData("//", true)]
    [InlineData(" / ", true)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("/api", false)]
    public void IsRoot_WhenGivenAPath_ReturnsWhetherItNormalizesToTheRoot(string? path, bool expected)
    {
        Assert.Equal(expected, MaintenancePath.IsRoot(path));
    }

    [Theory]
    [InlineData("/health/", "/health")]
    [InlineData("/health//", "/health")]
    [InlineData("/health", "/health")]
    [InlineData("/", "/")]
    [InlineData("//", "/")]
    public void TrimTrailingSlash_WhenGivenAPath_RemovesTheTrailingSlashes(string path, string expected)
    {
        Assert.Equal(expected, MaintenancePath.TrimTrailingSlash(new PathString(path)).Value);
    }

    [Fact]
    public void TrimTrailingSlash_WhenThePathIsEmpty_ReturnsItUnchanged()
    {
        Assert.Equal(PathString.Empty, MaintenancePath.TrimTrailingSlash(PathString.Empty));
    }
}
