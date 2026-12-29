using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

// An upload whose stream cannot seek, so a reader sees only what it reads forward.
public sealed class NonSeekableFormFile(byte[] content) : IFormFile
{
    public string ContentType => "application/octet-stream";

    public string ContentDisposition => "form-data; name=\"file\"; filename=\"upload.bin\"";

    public IHeaderDictionary Headers { get; } = new HeaderDictionary();

    public long Length => content.Length;

    public string Name => "file";

    public string FileName => "upload.bin";

    public Stream OpenReadStream() => new NonSeekableStream(content);

    public void CopyTo(Stream target) => target.Write(content);

    public Task CopyToAsync(Stream target, CancellationToken cancellationToken = default)
        => target.WriteAsync(content, cancellationToken).AsTask();
}
