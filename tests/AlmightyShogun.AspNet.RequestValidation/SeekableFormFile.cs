using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

// An upload over a seekable stream that declares its own length and counts how often a reader opens it.
public sealed class SeekableFormFile(byte[] content, long length) : IFormFile
{
    public int OpenCount { get; private set; }

    public string ContentType => "application/octet-stream";

    public string ContentDisposition => "form-data; name=\"file\"; filename=\"upload.bin\"";

    public IHeaderDictionary Headers { get; } = new HeaderDictionary();

    public long Length => length;

    public string Name => "file";

    public string FileName => "upload.bin";

    public Stream OpenReadStream()
    {
        OpenCount++;

        return new MemoryStream(content, false);
    }

    public void CopyTo(Stream target) => target.Write(content);

    public Task CopyToAsync(Stream target, CancellationToken cancellationToken = default)
        => target.WriteAsync(content, cancellationToken).AsTask();
}
