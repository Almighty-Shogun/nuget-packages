using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class FileEmptyMimesRequest
{
    [Mimes]
    public IFormFile? Value { get; init; }
}
