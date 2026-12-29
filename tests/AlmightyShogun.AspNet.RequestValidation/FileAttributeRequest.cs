using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class FileAttributeRequest
{
    [Uploaded]
    public object? Upload { get; init; }

    [MimeTypes("image/png")]
    public IFormFile? Scan { get; init; }

    [Image]
    public IFormFile? Photo { get; init; }

    [Dimensions(2, 3)]
    public IFormFile? Exact { get; init; }

    [MinDimensions(2, 3)]
    public IFormFile? Large { get; init; }

    [MaxDimensions(2, 3)]
    public IFormFile? Small { get; init; }

    [File]
    public object? Document { get; init; }

    [Mimes("png", "image/gif")]
    public IFormFile? Graphic { get; init; }

    [Extensions("jpg", ".png")]
    public IFormFile? Picture { get; init; }
}
