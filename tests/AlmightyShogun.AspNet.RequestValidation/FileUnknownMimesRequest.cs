using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class FileUnknownMimesRequest
{
    [Mimes("png", "nope")]
    public IFormFile? Value { get; init; }
}
