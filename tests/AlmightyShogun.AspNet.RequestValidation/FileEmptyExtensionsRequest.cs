using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class FileEmptyExtensionsRequest
{
    [Extensions]
    public IFormFile? Value { get; init; }
}
