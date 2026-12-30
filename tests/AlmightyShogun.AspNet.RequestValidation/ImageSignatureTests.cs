namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ImageSignatureTests
{
    public static TheoryData<string> Formats => new()
    {
        "png", "gif87a", "gif89a", "jpeg", "jpeg-progressive", "webp-lossy", "webp-lossless", "webp-extended", "bmp", "bmp-core",
        "tiff-little-endian", "tiff-big-endian", "ico", "avif", "avis", "heic", "heix", "heim", "heis", "hevc", "mif1", "msf1"
    };

    public static TheoryData<string> Brands => new() { "avif", "avis", "heic", "heix", "heim", "heis", "hevc", "mif1", "msf1" };

    private const int _mebibyte = 1024 * 1024;

    [Theory]
    [MemberData(nameof(Formats))]
    public async Task IsImageAsync_WhenTheFileIsASupportedFormat_ReturnsTrue(string format)
    {
        Assert.True(await IsImageAsync(ImageBytes.Sample(format)));
    }

    [Theory]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })]
    [InlineData(new byte[] { 0x47, 0x49, 0x46, 0x38, 0x39, 0x61 })]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF })]
    [InlineData(new byte[] { 0x52, 0x49, 0x46, 0x46, 0, 0, 0, 0, 0x57, 0x45, 0x42, 0x50 })]
    [InlineData(new byte[] { 0x42, 0x4D, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 40, 0, 0, 0 })]
    [InlineData(new byte[] { 0x49, 0x49, 0x2A, 0x00 })]
    [InlineData(new byte[] { 0x4D, 0x4D, 0x00, 0x2A })]
    [InlineData(new byte[] { 0x00, 0x00, 0x01, 0x00 })]
    public async Task IsImageAsync_WhenTheFileIsOnlyASignature_ReturnsTrueWithoutCheckingTheRest(byte[] content)
    {
        Assert.True(await IsImageAsync(content));
    }

    [Theory]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A })]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0B })]
    [InlineData(new byte[] { 0x47, 0x49, 0x46, 0x38, 0x38, 0x61 })]
    [InlineData(new byte[] { 0x47, 0x49, 0x46, 0x38, 0x39 })]
    [InlineData(new byte[] { 0xFF, 0xD8 })]
    [InlineData(new byte[] { 0xFF, 0xD8, 0x00 })]
    [InlineData(new byte[] { 0x52, 0x49, 0x46, 0x46, 0, 0, 0, 0, 0x57, 0x41, 0x56, 0x45 })]
    [InlineData(new byte[] { 0x52, 0x49, 0x46, 0x46, 0, 0, 0, 0, 0x57, 0x45, 0x42 })]
    [InlineData(new byte[] { 0x42 })]
    [InlineData(new byte[] { 0x42, 0x4D })]
    [InlineData(new byte[] { 0x42, 0x4D, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 41, 0, 0, 0 })]
    [InlineData(new byte[] { 0x42, 0x4E })]
    [InlineData(new byte[] { 0x49, 0x49, 0x2A })]
    [InlineData(new byte[] { 0x49, 0x49, 0x2B, 0x00 })]
    [InlineData(new byte[] { 0x4D, 0x4D, 0x2A, 0x00 })]
    [InlineData(new byte[] { 0x00, 0x00, 0x01 })]
    [InlineData(new byte[] { 0x00, 0x00, 0x02, 0x00 })]
    public async Task IsImageAsync_WhenTheSignatureIsTruncatedOrWrong_ReturnsFalse(byte[] content)
    {
        Assert.False(await IsImageAsync(content));
    }

    [Fact]
    public async Task IsImageAsync_WhenTheFileIsEmpty_ReturnsFalse()
    {
        Assert.False(await IsImageAsync([]));
    }

    [Theory]
    [InlineData("Hello, this is plain text and not an image.")]
    [InlineData("BMW owners meet on Sunday at the old harbour.")]
    public async Task IsImageAsync_WhenTheFileIsText_ReturnsFalse(string text)
    {
        Assert.False(await IsImageAsync(ImageBytes.Ascii(text)));
    }

    [Theory]
    [MemberData(nameof(Brands))]
    public async Task IsImageAsync_WhenAStillImageBrandIsCompatible_ReturnsTrue(string brand)
    {
        Assert.True(await IsImageAsync(ImageBytes.Ftyp("isom", "mp41", brand)));
    }

    [Theory]
    [InlineData("isom")]
    [InlineData("mp42")]
    [InlineData("qt  ")]
    [InlineData("M4A ")]
    public async Task IsImageAsync_WhenTheContainerHasOnlyVideoOrAudioBrands_ReturnsFalse(string brand)
    {
        Assert.False(await IsImageAsync(ImageBytes.Ftyp(brand, "isom", "mp41")));
    }

    [Fact]
    public async Task IsImageAsync_WhenTheFtypBoxIsShorterThanSixteenBytes_ReturnsFalse()
    {
        byte[] content = ImageBytes.Ftyp("avif");

        content[3] = 12;

        Assert.False(await IsImageAsync(content));
    }

    [Fact]
    public async Task IsImageAsync_WhenTheFileIsShorterThanAnFtypBox_ReturnsFalse()
    {
        Assert.False(await IsImageAsync(ImageBytes.Ftyp("avif")[..15]));
    }

    [Fact]
    public async Task IsImageAsync_WhenAStillImageBrandFollowsTheFtypBox_ReturnsFalse()
    {
        Assert.False(await IsImageAsync(ImageBytes.Concat(ImageBytes.Ftyp("isom"), ImageBytes.Ascii("avif"))));
    }

    [Fact]
    public async Task IsImageAsync_WhenTheCompatibleBrandIsWithinTheFirst32Bytes_ReturnsTrue()
    {
        Assert.True(await IsImageAsync(ImageBytes.Ftyp("isom", "iso2", "iso3", "iso4", "avif")));
    }

    [Fact]
    public async Task IsImageAsync_WhenTheCompatibleBrandIsPastTheFirst32Bytes_ReturnsTrue()
    {
        Assert.True(await IsImageAsync(ImageBytes.Ftyp("isom", "iso2", "iso3", "iso4", "iso5", "avif")));
    }

    [Fact]
    public async Task IsImageAsync_WhenTheCompatibleBrandEndsALongFtypBox_ReturnsTrue()
    {
        string[] brands = [.. Enumerable.Repeat("iso2", 300), "heic"];
        byte[] content = ImageBytes.Concat(
            ImageBytes.LargeBoxHeader("ftyp", (ulong)(24 + brands.Length * 4)),
            ImageBytes.Ascii("isom"),
            ImageBytes.BigEndian32(0),
            ImageBytes.Concat([.. brands.Select(ImageBytes.Ascii)])
        );

        Assert.True(await IsImageAsync(content));
    }

    [Fact]
    public async Task IsImageAsync_WhenTheFtypBoxClaimsMoreBytesThanTheFile_ReadsTheBrandsThatArePresent()
    {
        byte[] content = ImageBytes.Ftyp("isom", "iso2", "iso3", "iso4", "iso5", "avif");

        ImageBytes.BigEndian32(255).CopyTo(content, 0);

        Assert.True(await IsImageAsync(content));
    }

    [Fact]
    public async Task IsImageAsync_WhenAStillImageBrandFollowsALongFtypBox_ReturnsFalse()
    {
        byte[] content = ImageBytes.Concat(ImageBytes.Ftyp("isom", "iso2", "iso3", "iso4", "iso5", "iso6"), ImageBytes.Ascii("avif"));

        Assert.False(await IsImageAsync(content));
    }

    // A box with a 64-bit size is read up to 1 MiB: a brand that ends at the limit is seen, one that starts at it is not.
    [Theory]
    [InlineData(_mebibyte - 4, true)]
    [InlineData(_mebibyte, false)]
    public async Task IsImageAsync_WhenTheFtypBoxIsLargerThanTheReadLimit_ReadsBrandsWithinTheFirstMebibyte(int brandOffset, bool expected)
    {
        byte[] content = ImageBytes.Concat(
            ImageBytes.LargeBoxHeader("ftyp", (ulong)(brandOffset + 4)),
            ImageBytes.Ascii("isom"),
            new byte[brandOffset - 20],
            ImageBytes.Ascii("avif")
        );

        Assert.Equal(expected, await IsImageAsync(content));
    }

    [Fact]
    public async Task IsImageAsync_WhenAnFtypBoxHasA64BitSizeAndAStillImageMajorBrand_ReturnsTrue()
    {
        byte[] content = ImageBytes.Concat(ImageBytes.LargeBoxHeader("ftyp", 24), ImageBytes.Ascii("avif"), ImageBytes.BigEndian32(0));

        Assert.True(await IsImageAsync(content));
    }

    [Fact]
    public async Task IsImageAsync_WhenAnFtypBoxHasA64BitSizeAndALateCompatibleBrand_ReturnsTrue()
    {
        string[] brands = [.. Enumerable.Repeat("iso2", 20), "heic"];
        byte[] content = ImageBytes.Concat(
            ImageBytes.LargeBoxHeader("ftyp", (ulong)(24 + brands.Length * 4)),
            ImageBytes.Ascii("isom"),
            ImageBytes.BigEndian32(0),
            ImageBytes.Concat([.. brands.Select(ImageBytes.Ascii)])
        );

        Assert.True(await IsImageAsync(content));
    }

    [Fact]
    public async Task IsImageAsync_WhenA64BitFtypBoxHasNoStillImageBrand_ReturnsFalse()
    {
        byte[] content = ImageBytes.Concat(
            ImageBytes.LargeBoxHeader("ftyp", 28),
            ImageBytes.Ascii("isom"),
            ImageBytes.BigEndian32(0),
            ImageBytes.Ascii("mp41")
        );

        Assert.False(await IsImageAsync(content));
    }

    [Theory]
    [InlineData(0UL)]
    [InlineData(8UL)]
    [InlineData(23UL)]
    public async Task IsImageAsync_WhenA64BitFtypSizeIsSmallerThanItsHeaderAndMajorBrand_ReturnsFalse(ulong size)
    {
        byte[] content = ImageBytes.Concat(ImageBytes.LargeBoxHeader("ftyp", size), ImageBytes.Ascii("avif"), ImageBytes.BigEndian32(0));

        Assert.False(await IsImageAsync(content));
    }

    [Fact]
    public async Task IsImageAsync_WhenA64BitFtypHeaderIsCutOff_ReturnsFalse()
    {
        byte[] content = ImageBytes.Concat(ImageBytes.BigEndian32(1), ImageBytes.Ascii("ftyp"), ImageBytes.Ascii("avif"));

        Assert.False(await IsImageAsync(content));
    }

    // A size past the file or the 1 MiB read limit never throws: only the bytes read are searched.
    [Theory]
    [InlineData(ulong.MaxValue, "avif", 0, true)]
    [InlineData(ulong.MaxValue, "isom", 0, false)]
    [InlineData((ulong)long.MaxValue, "isom", _mebibyte - 4, true)]
    [InlineData((ulong)long.MaxValue, "isom", _mebibyte, false)]
    public async Task IsImageAsync_WhenA64BitFtypSizeRunsPastTheFileOrTheReadLimit_SearchesOnlyTheBytesRead(
        ulong size,
        string majorBrand,
        int lateBrandOffset,
        bool expected
    )
    {
        byte[] content = lateBrandOffset is 0
            ? ImageBytes.Concat(ImageBytes.LargeBoxHeader("ftyp", size), ImageBytes.Ascii(majorBrand), ImageBytes.BigEndian32(0))
            : ImageBytes.Concat(
                ImageBytes.LargeBoxHeader("ftyp", size),
                ImageBytes.Ascii(majorBrand),
                new byte[lateBrandOffset - 20],
                ImageBytes.Ascii("avif")
            );

        Assert.Equal(expected, await IsImageAsync(content));
    }

    // RV-3: 00 00 01 00 is also the ICO signature, so an MP4 whose first box is 256 bytes passed as an icon.
    [Fact]
    public async Task IsImageAsync_WhenAnMp4FtypBoxIs256Bytes_ReturnsFalse()
    {
        byte[] content = ImageBytes.Concat(ImageBytes.Ftyp("isom", "iso2", "avc1", "mp41"), new byte[224]);

        content[2] = 0x01;
        content[3] = 0x00;

        Assert.False(await IsImageAsync(content));
    }

    // SkiaSharp checks for ICO and WBMP before AVIF, and a 32-bit ftyp size of 256 or more can form either header.
    [Theory]
    [InlineData(0x100u)]
    [InlineData(0x7F7Fu)]
    [InlineData(0x83FFu)]
    public async Task IsImageAsync_WhenTheFtypBoxSizeIs256OrMore_ReturnsFalse(uint boxSize)
    {
        byte[] content = ImageBytes.Concat(ImageBytes.Ftyp("avif", "mif1"), new byte[boxSize - 20]);

        ImageBytes.BigEndian32(boxSize).CopyTo(content, 0);

        Assert.False(await IsImageAsync(content));
    }

    [Fact]
    public async Task IsImageAsync_WhenTheFtypBoxSizeIs255_ReturnsTrue()
    {
        byte[] content = ImageBytes.Concat(ImageBytes.Ftyp("avif", "mif1"), new byte[235]);

        ImageBytes.BigEndian32(255).CopyTo(content, 0);

        Assert.True(await IsImageAsync(content));
    }

    private static Task<bool> IsImageAsync(byte[] content)
        => ImageSignature.IsImageAsync(FileUpload.Create(content), TestContext.Current.CancellationToken);
}
