using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

// Builds real FormFile uploads over a MemoryStream, as model binding would hand them to a rule.
public static class FileUpload
{
    public static IFormFile Create(byte[] content, string fileName = "upload.bin", string contentType = "application/octet-stream")
    {
        MemoryStream stream = new(content);

        return new FormFile(stream, 0, content.Length, "file", fileName)
        {
            Headers = new HeaderDictionary(),
            ContentType = contentType
        };
    }

    public static IFormFile Empty(string fileName = "empty.bin", string contentType = "application/octet-stream")
        => Create([], fileName, contentType);

    public static IFormFile Named(string fileName) => Create([1, 2, 3], fileName);

    public static IFormFile Typed(string contentType) => Create([1, 2, 3], "upload.bin", contentType);

    public static FormFileCollection Collection(params IFormFile[] files)
    {
        FormFileCollection collection = [];

        collection.AddRange(files);

        return collection;
    }
}
