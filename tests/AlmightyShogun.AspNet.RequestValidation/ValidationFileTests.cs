using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ValidationFileTests
{
    [Fact]
    public void ResolveMimeTypes_WhenGivenMimeTypesAndExtensions_ReturnsACaseInsensitiveSet()
    {
        IReadOnlySet<string> mimeTypes = ValidationFile.ResolveMimeTypes(["png", ".JPG", "application/x-custom"], "mimes");

        Assert.Equal(3, mimeTypes.Count);
        Assert.Contains("IMAGE/PNG", mimeTypes);
        Assert.Contains("image/jpeg", mimeTypes);
        Assert.Contains("application/x-custom", mimeTypes);
    }

    [Fact]
    public void ResolveMimeTypes_WhenExtensionsShareAMimeType_ReturnsItOnce()
    {
        Assert.Single(ValidationFile.ResolveMimeTypes(["jpg", "jpeg", "image/jpeg"], "mimes"));
    }

    [Fact]
    public void ResolveMimeTypes_WhenExtensionsAreUnknown_ThrowsNamingTheParameterAndEveryUnknownExtension()
    {
        ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(
            () => ValidationFile.ResolveMimeTypes(["png", "nope", ".zzz"], "allowed")
        );

        Assert.Equal("allowed", exception.ParamName);
        Assert.StartsWith("No MIME type is known for the file extensions 'nope', '.zzz'.", exception.Message);
    }

    [Fact]
    public void NormalizeExtensions_WhenExtensionsHaveALeadingDot_StripsOnlyOneDot()
    {
        IReadOnlySet<string> extensions = ValidationFile.NormalizeExtensions([".PNG", "jpg", "..gz"]);

        Assert.Contains("png", extensions);
        Assert.Contains("JPG", extensions);
        Assert.Contains(".gz", extensions);
    }

    [Fact]
    public void TryGetFiles_WhenTheValueIsAFileCollection_ReturnsEveryFile()
    {
        IFormFile first = FileUpload.Named("a.txt");
        IFormFile second = FileUpload.Named("b.txt");

        Assert.True(ValidationFile.TryGetFiles(FileUpload.Collection(first, second), out IReadOnlyList<IFormFile> files));
        Assert.Equal([first, second], files);
    }

    [Fact]
    public void TryGetFiles_WhenTheValueIsNotAFile_ReturnsFalseAndNoFiles()
    {
        Assert.False(ValidationFile.TryGetFiles("a.txt", out IReadOnlyList<IFormFile> files));
        Assert.Empty(files);
    }

    [Theory]
    [InlineData("image/png", true)]
    [InlineData("IMAGE/PNG", true)]
    [InlineData("image/png ", false)]
    [InlineData("", false)]
    public void HasMimeType_WhenComparingTheReportedType_MatchesExactlyIgnoringCase(string contentType, bool expected)
    {
        Assert.Equal(expected, ValidationFile.HasMimeType(FileUpload.Typed(contentType), ValidationFile.NormalizeMimeTypes(["image/png"])));
    }
}
