using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class FileEmptyMimeTypesRequest
{
    [MimeTypes]
    public IFormFile? Value { get; init; }
}
