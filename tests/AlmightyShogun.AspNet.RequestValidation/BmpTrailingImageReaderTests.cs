namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class BmpTrailingImageReaderTests
{
    // The dimension reader rejects these headers first; read as signed, a pixel end before the header must not be computed.
    [Theory]
    [InlineData(4, 0xFFFF)]
    [InlineData(0xFFFC, 1)]
    public async Task HasNoTrailingImageAsync_WhenTheCoreSizeIsNegative_ReturnsFalseWhenBytesFollowTheHeader(int width, int height)
    {
        byte[] content = ImageBytes.Concat(ImageBytes.BmpCore(width, height), new byte[12], ImageBytes.Bmp(3000, 3000));

        await using var stream = new MemoryStream(content, false);

        bool hasNoTrailingImage = await BmpTrailingImageReader.HasNoTrailingImageAsync(
            stream,
            content.Length,
            content,
            TestContext.Current.CancellationToken
        );

        Assert.False(hasNoTrailingImage);
    }
}
