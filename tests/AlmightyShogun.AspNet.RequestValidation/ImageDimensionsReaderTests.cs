using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ImageDimensionsReaderTests
{
    public static TheoryData<string> Formats => new()
    {
        "png", "gif87a", "gif89a", "jpeg", "jpeg-progressive", "webp-lossy", "webp-lossless", "webp-extended", "bmp", "bmp-core",
        "tiff-little-endian", "tiff-big-endian", "ico", "avif", "heic", "heix", "heim", "heis", "mif1"
    };

    public static TheoryData<byte> FrameMarkers => new() { 0xC0, 0xC1, 0xC2, 0xC3, 0xC5, 0xC6, 0xC7, 0xC9, 0xCA, 0xCB, 0xCD, 0xCE, 0xCF };

    private const int _mebibyte = 1024 * 1024;

    [Theory]
    [MemberData(nameof(Formats))]
    public async Task TryReadAsync_WhenTheFormatIsSupported_ReturnsItsDimensions(string format)
    {
        Assert.Equal(Size(ImageBytes.SampleWidth, ImageBytes.SampleHeight), await ReadAsync(ImageBytes.Sample(format)));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheFileIsEmpty_ReturnsNull()
    {
        Assert.Null(await ReadAsync([]));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheFileIsNotAnImage_ReturnsNull()
    {
        Assert.Null(await ReadAsync(ImageBytes.Ascii("This is a plain text file, not an image at all.")));
    }

    [Fact]
    public async Task TryReadAsync_WhenThePngHeaderIsTruncated_ReturnsNull()
    {
        Assert.Null(await ReadAsync(ImageBytes.Png(7, 5)[..23]));
    }

    [Fact]
    public async Task TryReadAsync_WhenThePngHasNoHeaderChunkFirst_ReturnsNull()
    {
        byte[] content = ImageBytes.Png(7, 5);

        ImageBytes.Ascii("IDAT").CopyTo(content, 12);

        Assert.Null(await ReadAsync(content));
    }

    [Theory]
    [InlineData(12u)]
    [InlineData(14u)]
    [InlineData(0u)]
    public async Task TryReadAsync_WhenThePngHeaderChunkLengthIsNot13_ReturnsNull(uint length)
    {
        byte[] png = ImageBytes.Png(7, 5);

        ImageBytes.BigEndian32(length).CopyTo(png, 8);

        Assert.Null(await ReadAsync(png));
        Assert.Null(await ReadAsync(ImageBytes.Icon(new IconImage(7, 5, png))));
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(7, 0)]
    [InlineData(-1, 5)]
    [InlineData(7, int.MinValue)]
    public async Task TryReadAsync_WhenThePngSizeIsNotPositive_ReturnsNull(int width, int height)
    {
        Assert.Null(await ReadAsync(ImageBytes.Png(width, height)));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheGifHeaderIsTruncated_ReturnsNull()
    {
        Assert.Null(await ReadAsync(ImageBytes.Gif(7, 5)[..9]));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheGifVersionIsUnknown_ReturnsNull()
    {
        Assert.Null(await ReadAsync(ImageBytes.Gif(7, 5, "88a")));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheGifIsLargerThanInt16_ReadsUnsignedSizes()
    {
        Assert.Equal(Size(65535, 40000), await ReadAsync(ImageBytes.Gif(65535, 40000)));
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(7, 0)]
    public async Task TryReadAsync_WhenTheGifSizeIsZero_ReturnsNull(int width, int height)
    {
        Assert.Null(await ReadAsync(ImageBytes.Gif(width, height)));
    }

    [Theory]
    [MemberData(nameof(FrameMarkers))]
    public async Task TryReadAsync_WhenTheJpegHasAStartOfFrameMarker_ReturnsItsDimensions(byte marker)
    {
        Assert.Equal(Size(640, 480), await ReadAsync(ImageBytes.Jpeg(640, 480, marker)));
    }

    [Theory]
    [InlineData(0xC4)]
    [InlineData(0xC8)]
    [InlineData(0xCC)]
    [InlineData(0xDB)]
    [InlineData(0xFE)]
    public async Task TryReadAsync_WhenAJpegSegmentIsNotAFrameHeader_SkipsIt(byte marker)
    {
        byte[] content = ImageBytes.Concat(
            [0xFF, 0xD8],
            ImageBytes.JpegSegment(marker, [0xC0, 0x00, 0x09, 0x00, 0x09]),
            ImageBytes.Jpeg(7, 5)[2..]
        );

        Assert.Equal(Size(7, 5), await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenJpegMarkersHaveFillBytesAndStandaloneMarkers_SkipsThem()
    {
        byte[] content = ImageBytes.Concat([0xFF, 0xD8, 0xFF, 0xD0, 0xFF, 0x01, 0xFF, 0xFF, 0xFF], ImageBytes.Jpeg(7, 5)[3..]);

        Assert.Equal(Size(7, 5), await ReadAsync(content));
    }

    [Theory]
    [InlineData(0xDA)]
    [InlineData(0xD9)]
    public async Task TryReadAsync_WhenTheJpegScanOrEndStartsBeforeAFrameHeader_ReturnsNull(byte marker)
    {
        byte[] content = ImageBytes.Concat([0xFF, 0xD8], ImageBytes.JpegSegment(marker, [0, 0, 0, 0]), ImageBytes.Jpeg(7, 5)[2..]);

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheJpegFrameHeaderIsTruncated_ReturnsNull()
    {
        byte[] content = ImageBytes.Jpeg(7, 5);

        Assert.Null(await ReadAsync(content[..(content.Length - 4)]));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheJpegFrameHeaderIsTooShort_ReturnsNull()
    {
        byte[] content = ImageBytes.Concat([0xFF, 0xD8], ImageBytes.JpegSegment(0xC0, [8, 0, 5, 0]), new byte[8]);

        Assert.Null(await ReadAsync(content));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task TryReadAsync_WhenAJpegSegmentLengthIsBelowTwo_ReturnsNull(byte length)
    {
        Assert.Null(await ReadAsync(ImageBytes.Concat([0xFF, 0xD8, 0xFF, 0xE0, 0x00, length], ImageBytes.Jpeg(7, 5)[2..])));
    }

    [Fact]
    public async Task TryReadAsync_WhenAJpegSegmentDoesNotStartWithAMarker_ReturnsNull()
    {
        Assert.Null(await ReadAsync(ImageBytes.Concat([0xFF, 0xD8, 0x00], ImageBytes.Jpeg(7, 5)[2..])));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheJpegFrameHeaderIsWithinTheFirstMebibyte_ReturnsItsDimensions()
    {
        Assert.Equal(Size(7, 5), await ReadAsync(JpegWithFrameAfter(15)));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheJpegFrameHeaderIsPastTheFirstMebibyte_ReturnsNull()
    {
        Assert.Null(await ReadAsync(JpegWithFrameAfter(16)));
    }

    [Fact]
    public async Task TryReadAsync_WhenAWebPChunkPrecedesTheImageChunk_SkipsItWithItsPadding()
    {
        byte[] content = ImageBytes.WebP(ImageBytes.WebPChunk("ICCP", [1, 2, 3]), ImageBytes.WebPExtended(7, 5)[12..]);

        Assert.Equal(Size(7, 5), await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheWebPExtendedSizeIsAtItsMaximum_Returns24BitDimensions()
    {
        Assert.Equal(Size(16_777_216, 1), await ReadAsync(ImageBytes.WebPExtended(16_777_216, 1)));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheWebPLosslessSizeIsAtItsMaximum_Returns14BitDimensions()
    {
        Assert.Equal(Size(16_384, 16_384), await ReadAsync(ImageBytes.WebPLossless(16_384, 16_384)));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheWebPLossySizeHasScaleBits_IgnoresThem()
    {
        byte[] content = ImageBytes.WebP(ImageBytes.WebPChunk(
            "VP8 ",
            ImageBytes.Concat([0, 0, 0, 0x9D, 0x01, 0x2A], ImageBytes.LittleEndian16(0xC007), ImageBytes.LittleEndian16(0x4005))
        ));

        Assert.Equal(Size(7, 5), await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheWebPLossyStartCodeIsWrong_ReturnsNull()
    {
        byte[] content = ImageBytes.WebPLossy(7, 5);

        content[23] = 0x00;

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheWebPLosslessSignatureIsWrong_ReturnsNull()
    {
        byte[] content = ImageBytes.WebPLossless(7, 5);

        content[20] = 0x00;

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheRiffFormIsNotWebP_ReturnsNull()
    {
        byte[] content = ImageBytes.WebPExtended(7, 5);

        ImageBytes.Ascii("WAVE").CopyTo(content, 8);

        Assert.Null(await ReadAsync(content));
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(3u)]
    [InlineData(16u)]
    public async Task TryReadAsync_WhenTheRiffSizeIsTooSmallForTheChunk_ReturnsNull(uint riffSize)
    {
        byte[] content = ImageBytes.WebPExtended(7, 5);

        ImageBytes.LittleEndian32(riffSize).CopyTo(content, 4);

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenAWebPChunkSizeIsNegative_ReturnsNull()
    {
        byte[] chunk = ImageBytes.Concat(ImageBytes.Ascii("VP8X"), ImageBytes.LittleEndian32(uint.MaxValue), new byte[10]);

        Assert.Null(await ReadAsync(ImageBytes.WebP(chunk)));
    }

    [Fact]
    public async Task TryReadAsync_WhenAWebPChunkIsTruncated_ReturnsNull()
    {
        byte[] content = ImageBytes.Concat(
            ImageBytes.Ascii("RIFF"),
            ImageBytes.LittleEndian32(22),
            ImageBytes.Ascii("WEBPVP8X"),
            ImageBytes.LittleEndian32(10),
            new byte[5]
        );

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenAWebPChunkClaimsTheLargestSize_ReturnsNullWithoutThrowing()
    {
        byte[] content = ImageBytes.Concat(
            ImageBytes.Ascii("RIFF"),
            ImageBytes.LittleEndian32(uint.MaxValue),
            ImageBytes.Ascii("WEBPEXIF"),
            ImageBytes.LittleEndian32(int.MaxValue),
            new byte[16]
        );

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenAWebPChunkRunsPastTheFirstMebibyte_ReturnsNull()
    {
        byte[] content = ImageBytes.WebP(ImageBytes.WebPChunk("EXIF", new byte[_mebibyte]), ImageBytes.WebPExtended(7, 5)[12..]);

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheBmpIsTopDown_ReturnsAPositiveHeight()
    {
        Assert.Equal(Size(7, 5), await ReadAsync(ImageBytes.Bmp(7, -5)));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheBmpHeightIsTheSmallestInteger_ReturnsNull()
    {
        Assert.Null(await ReadAsync(ImageBytes.Bmp(7, int.MinValue)));
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(8u)]
    [InlineData(15u)]
    public async Task TryReadAsync_WhenTheBmpHeaderSizeIsUnknown_ReturnsNull(uint headerSize)
    {
        byte[] content = ImageBytes.Bmp(7, 5);

        ImageBytes.LittleEndian32(headerSize).CopyTo(content, 14);

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheBmpHeaderIsTruncated_ReturnsNull()
    {
        Assert.Null(await ReadAsync(ImageBytes.Bmp(7, 5)[..25]));
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(-7, 5)]
    [InlineData(7, 0)]
    public async Task TryReadAsync_WhenTheBmpWidthOrHeightIsNotPositive_ReturnsNull(int width, int height)
    {
        Assert.Null(await ReadAsync(ImageBytes.Bmp(width, height)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TryReadAsync_WhenTheTiffSizesAreLongValues_ReturnsThem(bool isLittleEndian)
    {
        byte[] content = Tiff(
            isLittleEndian,
            ImageBytes.TiffEntry(isLittleEndian, 256, 4, 1, 70_000),
            ImageBytes.TiffEntry(isLittleEndian, 257, 4, 1, 5)
        );

        Assert.Equal(Size(70_000, 5), await ReadAsync(content));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TryReadAsync_WhenOtherTiffTagsComeFirst_SkipsThem(bool isLittleEndian)
    {
        byte[] content = Tiff(
            isLittleEndian,
            ImageBytes.TiffEntry(isLittleEndian, 254, 4, 1, 0),
            ImageBytes.TiffEntry(isLittleEndian, 257, 3, 1, 5),
            ImageBytes.TiffEntry(isLittleEndian, 256, 3, 1, 7)
        );

        Assert.Equal(Size(7, 5), await ReadAsync(content));
    }

    [Theory]
    [InlineData(256, true)]
    [InlineData(257, true)]
    [InlineData(256, false)]
    [InlineData(257, false)]
    public async Task TryReadAsync_WhenATiffSizeTagRepeats_ReturnsNull(ushort tag, bool isLittleEndian)
    {
        byte[] content = Tiff(
            isLittleEndian,
            ImageBytes.TiffEntry(isLittleEndian, 256, 3, 1, 7),
            ImageBytes.TiffEntry(isLittleEndian, 257, 3, 1, 5),
            ImageBytes.TiffEntry(isLittleEndian, tag, 4, 1, 70_000)
        );

        Assert.Null(await ReadAsync(content));
    }

    // A count above 1 means the four value bytes hold an offset to the values, not the size itself.
    [Theory]
    [InlineData(4, 2u, true)]
    [InlineData(4, 2u, false)]
    [InlineData(3, 3u, true)]
    [InlineData(3, 3u, false)]
    public async Task TryReadAsync_WhenATiffSizeHasMoreThanOneValue_ReturnsNull(ushort type, uint count, bool isLittleEndian)
    {
        byte[] content = Tiff(
            isLittleEndian,
            ImageBytes.TiffEntry(isLittleEndian, 256, type, count, 7),
            ImageBytes.TiffEntry(isLittleEndian, 257, 3, 1, 5)
        );

        Assert.Null(await ReadAsync(content));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TryReadAsync_WhenTheTiffHasSubImageDirectories_ReturnsNull(bool isLittleEndian)
    {
        byte[] content = Tiff(
            isLittleEndian,
            ImageBytes.TiffEntry(isLittleEndian, 256, 3, 1, 7),
            ImageBytes.TiffEntry(isLittleEndian, 257, 3, 1, 5),
            ImageBytes.TiffEntry(isLittleEndian, 330, 4, 1, 100)
        );

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenATiffSizeExceedsTheIntegerRange_ReturnsNull()
    {
        byte[] content = Tiff(true, ImageBytes.TiffEntry(true, 256, 4, 1, 0x80000000), ImageBytes.TiffEntry(true, 257, 4, 1, 5));

        Assert.Null(await ReadAsync(content));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(1)]
    public async Task TryReadAsync_WhenATiffSizeHasAnUnsupportedType_ReturnsNull(ushort type)
    {
        byte[] content = Tiff(true, ImageBytes.TiffEntry(true, 256, type, 1, 7), ImageBytes.TiffEntry(true, 257, 3, 1, 5));

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenATiffSizeHasNoValues_ReturnsNull()
    {
        byte[] content = Tiff(false, ImageBytes.TiffEntry(false, 256, 3, 0, 7), ImageBytes.TiffEntry(false, 257, 3, 1, 5));

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheTiffHasNoHeight_ReturnsNull()
    {
        Assert.Null(await ReadAsync(Tiff(true, ImageBytes.TiffEntry(true, 256, 3, 1, 7))));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheTiffDirectoryEndsBeforeTheHeight_ReturnsNull()
    {
        byte[] content = Tiff(true, ImageBytes.TiffEntry(true, 256, 3, 1, 7), ImageBytes.TiffEntry(true, 257, 3, 1, 5));

        Assert.Null(await ReadAsync(content[..(8 + 2 + 12 + 6)]));
    }

    [Theory]
    [InlineData(true, 100u)]
    [InlineData(false, 100u)]
    [InlineData(true, uint.MaxValue)]
    [InlineData(false, uint.MaxValue)]
    public async Task TryReadAsync_WhenTheTiffDirectoryOffsetIsPastTheData_ReturnsNull(bool isLittleEndian, uint directoryOffset)
    {
        byte[] content = ImageBytes.Tiff(isLittleEndian, 7, 5);

        ImageBytes.TiffHeader(isLittleEndian, directoryOffset).CopyTo(content, 0);

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheTiffDirectoryIsWithinTheFirstMebibyte_ReturnsItsDimensions()
    {
        Assert.Equal(Size(7, 5), await ReadAsync(TiffWithDirectoryAt(_mebibyte - 30)));
    }

    // RV-4: writers that put the directory after the image data produce large TIFFs whose size cannot be read.
    [Fact]
    public async Task TryReadAsync_WhenTheTiffDirectoryIsPastTheFirstMebibyte_ReturnsNull()
    {
        Assert.Null(await ReadAsync(TiffWithDirectoryAt(_mebibyte + 8)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TryReadAsync_WhenTheTiffHasSeveralPages_ReturnsTheSmallestAndLargestWidthAndHeight(bool isLittleEndian)
    {
        byte[] content = ImageBytes.TiffPages(isLittleEndian, new(8, 6), new(300, 20), new(40, 200));

        Assert.Equal(new ImageDimensionRange(8, 6, 300, 200), await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheTiffHasAsManyPagesAsTheCap_ReturnsTheirSizes()
    {
        byte[] content = ImageBytes.TiffPages(true, [.. Enumerable.Range(1, 64).Select(page => new ImageDimensions(page, 5))]);

        Assert.Equal(new ImageDimensionRange(1, 5, 64, 5), await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheTiffHasMorePagesThanTheCap_ReturnsNull()
    {
        Assert.Null(await ReadAsync(ImageBytes.TiffPages(true, [.. Enumerable.Range(1, 65).Select(page => new ImageDimensions(page, 5))])));
    }

    [Theory]
    [InlineData(8u)]
    [InlineData(38u)]
    public async Task TryReadAsync_WhenTheTiffDirectoryChainLoops_ReturnsNull(uint loopOffset)
    {
        byte[] content = ImageBytes.TiffPages(true, new(7, 5), new(9, 9));

        // The second directory starts at 38, so its next offset sits at 38 + 30 - 4.
        ImageBytes.LittleEndian32(loopOffset).CopyTo(content, 64);

        Assert.Null(await ReadAsync(content));
    }

    [Theory]
    [InlineData(10_000u)]
    [InlineData(uint.MaxValue)]
    [InlineData(40u)]
    public async Task TryReadAsync_WhenAChainedTiffDirectoryIsPastTheData_ReturnsNull(uint nextOffset)
    {
        byte[] content = ImageBytes.TiffPages(true, new(7, 5), new(9, 9));

        // The first directory's next offset sits at 8 + 30 - 4; at 40 the second directory runs past the data.
        ImageBytes.LittleEndian32(nextOffset).CopyTo(content, 34);

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenAChainedTiffDirectoryIsTruncated_ReturnsNull()
    {
        Assert.Null(await ReadAsync(ImageBytes.TiffPages(true, new(7, 5), new(9, 9))[..^1]));
    }

    [Fact]
    public async Task TryReadAsync_WhenAChainedTiffPageHasNoSize_ReturnsNull()
    {
        byte[] content = ImageBytes.Concat(
            ImageBytes.TiffHeader(true, 8),
            ImageBytes.TiffDirectoryLinkedTo(true, 38, ImageBytes.TiffEntry(true, 256, 3, 1, 7), ImageBytes.TiffEntry(true, 257, 3, 1, 5)),
            ImageBytes.TiffDirectory(true, ImageBytes.TiffEntry(true, 256, 3, 1, 9))
        );

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenAnIconSizeByteIsZero_Returns256()
    {
        Assert.Equal(Size(256, 256), await ReadAsync(ImageBytes.Icon(new IconImage(0, 0, ImageBytes.Png(256, 256)))));
    }

    [Theory]
    [InlineData(1000, 600)]
    [InlineData(256, 70_000)]
    public async Task TryReadAsync_WhenAnIconSizeByteIsZeroAndTheImageIsLarger_ReturnsTheImageSize(int width, int height)
    {
        byte[] content = ImageBytes.Icon(new IconImage(0, 0, ImageBytes.Png(width, height)));

        Assert.Equal(Size(width, height), await ReadAsync(content));
    }

    [Theory]
    [InlineData(255, 300)]
    [InlineData(300, 1)]
    public async Task TryReadAsync_WhenAnIconSizeByteIsZeroAndTheImageIsSmallerThan256_ReturnsNull(int width, int height)
    {
        Assert.Null(await ReadAsync(ImageBytes.Icon(new IconImage(0, 0, ImageBytes.Png(width, height)))));
    }

    [Theory]
    [InlineData(1000, 1000)]
    [InlineData(16, 17)]
    [InlineData(15, 16)]
    [InlineData(256, 16)]
    public async Task TryReadAsync_WhenTheIconPngDisagreesWithItsDirectoryEntry_ReturnsNull(int width, int height)
    {
        Assert.Null(await ReadAsync(ImageBytes.Icon(new IconImage(16, 16, ImageBytes.Png(width, height)))));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheIconHasSeveralImages_ReturnsTheSmallestAndLargestWidthAndHeight()
    {
        byte[] content = ImageBytes.Icon(
            new IconImage(0, 1, ImageBytes.Png(256, 1)),
            new IconImage(100, 100, ImageBytes.Png(100, 100)),
            new IconImage(16, 16, ImageBytes.IconBitmap(16, 32))
        );

        Assert.Equal(new ImageDimensionRange(16, 1, 256, 100), await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenAnyIconImageDisagreesWithItsEntry_ReturnsNull()
    {
        byte[] content = ImageBytes.Icon(
            new IconImage(16, 16, ImageBytes.Png(16, 16)),
            new IconImage(32, 32, ImageBytes.Png(4000, 4000))
        );

        Assert.Null(await ReadAsync(content));
    }

    [Theory]
    [InlineData(16, 32)]
    [InlineData(16, -32)]
    [InlineData(16, 33)]
    public async Task TryReadAsync_WhenTheIconImageIsABitmap_ReturnsHalfItsStoredHeight(int width, int storedHeight)
    {
        byte[] content = ImageBytes.Icon(new IconImage(16, 16, ImageBytes.IconBitmap(width, storedHeight)));

        Assert.Equal(Size(16, 16), await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheIconBitmapIsLargerThan256_ReturnsItsSize()
    {
        Assert.Equal(Size(300, 400), await ReadAsync(ImageBytes.Icon(new IconImage(0, 0, ImageBytes.IconBitmap(300, 800)))));
    }

    [Theory]
    [InlineData(16, 16)]
    [InlineData(32, 32)]
    [InlineData(16, 1)]
    [InlineData(16, 0)]
    [InlineData(16, int.MinValue)]
    [InlineData(0, 32)]
    [InlineData(-16, 32)]
    public async Task TryReadAsync_WhenTheIconBitmapSizeDoesNotMatchItsEntry_ReturnsNull(int width, int storedHeight)
    {
        Assert.Null(await ReadAsync(ImageBytes.Icon(new IconImage(16, 16, ImageBytes.IconBitmap(width, storedHeight)))));
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(12u)]
    [InlineData(39u)]
    public async Task TryReadAsync_WhenTheIconBitmapHeaderSizeIsTooSmall_ReturnsNull(uint headerSize)
    {
        byte[] content = ImageBytes.Icon(new IconImage(16, 16, ImageBytes.IconBitmap(16, 32)));

        ImageBytes.LittleEndian32(headerSize).CopyTo(content, 22);

        Assert.Null(await ReadAsync(content));
    }

    [Theory]
    [InlineData(10_000u)]
    [InlineData(uint.MaxValue)]
    [InlineData(0u)]
    [InlineData(21u)]
    public async Task TryReadAsync_WhenAnIconImageOffsetIsOutsideTheData_ReturnsNull(uint offset)
    {
        byte[] content = ImageBytes.Icon(new IconImage(7, 5, ImageBytes.Png(7, 5)));

        ImageBytes.LittleEndian32(offset).CopyTo(content, 18);

        Assert.Null(await ReadAsync(content));
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(23u)]
    public async Task TryReadAsync_WhenAnIconImageSizeIsTooSmallForItsHeader_ReturnsNull(uint size)
    {
        byte[] content = ImageBytes.Icon(new IconImage(7, 5, ImageBytes.Png(7, 5)));

        ImageBytes.LittleEndian32(size).CopyTo(content, 14);

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenAnIconImageSizeRunsPastTheData_ReadsTheHeaderThatIsThere()
    {
        byte[] content = ImageBytes.Icon(new IconImage(7, 5, ImageBytes.Png(7, 5)));

        ImageBytes.LittleEndian32(uint.MaxValue).CopyTo(content, 14);

        Assert.Equal(Size(7, 5), await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheIconImageHeaderIsTruncated_ReturnsNull()
    {
        Assert.Null(await ReadAsync(ImageBytes.Icon(new IconImage(7, 5, ImageBytes.Png(7, 5)))[..(22 + 23)]));
    }

    [Fact]
    public async Task TryReadAsync_WhenAnIconImageIsPastTheFirstMebibyte_ReturnsNull()
    {
        byte[] content = ImageBytes.Concat(
            ImageBytes.IconDirectory(ImageBytes.IconEntry(7, 5, 33, _mebibyte + 22)),
            new byte[_mebibyte],
            ImageBytes.Png(7, 5)
        );

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheIconHasNoImages_ReturnsNull()
    {
        Assert.Null(await ReadAsync(ImageBytes.IconDirectory()));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheIconDirectoryIsTruncated_ReturnsNull()
    {
        byte[] content = ImageBytes.Icon(new IconImage(7, 5, ImageBytes.Png(7, 5)), new IconImage(9, 9, ImageBytes.Png(9, 9)));

        Assert.Null(await ReadAsync(content[..(6 + 16 + 15)]));
    }

    [Fact]
    public async Task TryReadAsync_WhenAnMp4FtypBoxIs256Bytes_DoesNotReadItAsAnIcon()
    {
        byte[] content = ImageBytes.Concat(ImageBytes.Ftyp("isom", "iso2", "avc1", "mp41"), new byte[224]);

        content[2] = 0x01;
        content[3] = 0x00;

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifPrimaryItemHasASmallerSpatialExtent_ReturnsIt()
    {
        byte[] content = Heif(
            "av01",
            ImageBytes.Concat(ImageBytes.Ispe(100, 100), ImageBytes.Ispe(8, 6)),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(2, 0x81), ImageBytes.IpmaEntry(1, 0x82))
        );

        Assert.Equal(Size(8, 6), await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifPrimaryItemUsesWideIds_ReturnsItsSpatialExtent()
    {
        byte[] content = ImageBytes.Concat(
            ImageBytes.Ftyp("heic"),
            ImageBytes.Meta(
                ImageBytes.FullBox("pitm", 1, ImageBytes.BigEndian32(70_000)),
                ImageBytes.Iinf(
                    ImageBytes.FullBox("infe", 3, ImageBytes.BigEndian32(70_000), ImageBytes.BigEndian16(0), ImageBytes.Ascii("hvc1"), [0])
                ),
                ImageBytes.Box(
                    "iprp",
                    ImageBytes.Box("ipco", ImageBytes.Ispe(100, 100), ImageBytes.Ispe(8, 6)),
                    ImageBytes.FullBox("ipma", 1, ImageBytes.BigEndian32(1), ImageBytes.BigEndian32(70_000), [1, 0x02])
                )
            )
        );

        Assert.Equal(Size(8, 6), await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifAssociationsUseTwoByteIndices_ReturnsThePrimarySpatialExtent()
    {
        byte[] associations = ImageBytes.Box(
            "ipma",
            [0, 0, 0, 1],
            ImageBytes.BigEndian32(1),
            ImageBytes.BigEndian16(1),
            [1],
            ImageBytes.BigEndian16(0x8002)
        );

        byte[] properties = ImageBytes.Concat(ImageBytes.Ispe(100, 100), ImageBytes.Ispe(8, 6));

        Assert.Equal(Size(8, 6), await ReadAsync(Heif("av01", properties, associations)));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifHasNoPrimaryItem_ReturnsNull()
    {
        byte[] content = ImageBytes.Concat(
            ImageBytes.Ftyp("avif"),
            ImageBytes.Meta(
                ImageBytes.Iinf(ImageBytes.Infe(1, "av01")),
                ImageBytes.Box("iprp", ImageBytes.Box("ipco", ImageBytes.Ispe(7, 5)), ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81)))
            )
        );

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifPrimaryItemHasNoItemInfo_ReturnsNull()
    {
        byte[] content = ImageBytes.Concat(
            ImageBytes.Ftyp("avif"),
            ImageBytes.Meta(
                ImageBytes.Pitm(1),
                ImageBytes.Box("iprp", ImageBytes.Box("ipco", ImageBytes.Ispe(7, 5)), ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81)))
            )
        );

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifPrimaryItemHasNoSpatialExtent_ReturnsNull()
    {
        byte[] content = Heif("av01", ImageBytes.Ispe(8, 6), ImageBytes.Ipma(ImageBytes.IpmaEntry(1), ImageBytes.IpmaEntry(2, 0x81)));

        Assert.Null(await ReadAsync(content));
    }

    [Theory]
    [InlineData(0x82)]
    [InlineData(0x05)]
    public async Task TryReadAsync_WhenTheHeifPrimaryItemPointsAtAMissingProperty_ReturnsNull(byte propertyIndex)
    {
        byte[] content = Heif("av01", ImageBytes.Ispe(8, 6), ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81, propertyIndex)));

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifPrimaryItemHasTwoSpatialExtents_ReturnsNull()
    {
        byte[] content = Heif(
            "av01",
            ImageBytes.Concat(ImageBytes.Ispe(8, 6), ImageBytes.Ispe(100, 100)),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81, 0x82))
        );

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifPrimaryItemHasTwoAssociationEntries_ReturnsNull()
    {
        byte[] content = Heif(
            "av01",
            ImageBytes.Concat(ImageBytes.Ispe(8, 6), ImageBytes.Ispe(100, 100)),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81), ImageBytes.IpmaEntry(1, 0x82))
        );

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifPrimaryItemHasTwoItemInfoEntries_ReturnsNull()
    {
        byte[] content = ImageBytes.Concat(
            ImageBytes.Ftyp("avif"),
            ImageBytes.Meta(
                ImageBytes.Pitm(1),
                ImageBytes.Iinf(ImageBytes.Infe(1, "av01"), ImageBytes.Infe(1, "grid")),
                ImageBytes.Box("iprp", ImageBytes.Box("ipco", ImageBytes.Ispe(7, 5)), ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81)))
            )
        );

        Assert.Null(await ReadAsync(content));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TryReadAsync_WhenTheHeifPrimaryItemIsAGrid_ReturnsItsOutputSize(bool hasLargeFields)
    {
        byte[] grid = ImageBytes.Grid(1024, 768, hasLargeFields);

        byte[] content = GridHeif(ImageBytes.Iloc(1, 1, 0, (uint)grid.Length), ImageBytes.Box("idat", grid));

        Assert.Equal(Size(1024, 768), await ReadAsync(content));
    }

    // A phone photo: a 4032 x 3024 grid of two HEVC tiles, turned 270 degrees, with its media data after the first 1 MiB.
    [Fact]
    public async Task TryReadAsync_WhenAHeicPhotoIsARotatedGridWithLargeMediaData_ReturnsTheRotatedGridSize()
    {
        byte[] grid = ImageBytes.Grid(4032, 3024);

        byte[] content = ImageBytes.Concat(
            ImageBytes.Ftyp("heic", "mif1", "heic"),
            ImageBytes.Meta(
                ImageBytes.Pitm(1),
                ImageBytes.Iinf(ImageBytes.Infe(1, "grid"), ImageBytes.Infe(2, "hvc1"), ImageBytes.Infe(3, "hvc1")),
                ImageBytes.Box(
                    "iprp",
                    ImageBytes.Box("ipco", ImageBytes.Ispe(4032, 3024), ImageBytes.Ispe(2016, 3024), ImageBytes.Box("irot", [3])),
                    ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81, 0x83), ImageBytes.IpmaEntry(2, 0x82), ImageBytes.IpmaEntry(3, 0x82))
                ),
                ImageBytes.Iloc(1, 1, 0, (uint)grid.Length),
                ImageBytes.Box("idat", grid)
            ),
            ImageBytes.Box("mdat", new byte[2 * _mebibyte])
        );

        Assert.Equal(Size(3024, 4032), await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifGridDataIsAtAFileOffset_ReturnsItsOutputSize()
    {
        byte[] grid = ImageBytes.Grid(1024, 768);
        int gridOffset = GridHeif(ImageBytes.Iloc(1, 0, 0, (uint)grid.Length)).Length + 8;

        byte[] content = ImageBytes.Concat(
            GridHeif(ImageBytes.Iloc(1, 0, (uint)gridOffset, (uint)grid.Length)),
            ImageBytes.Box("mdat", grid)
        );

        Assert.Equal(Size(1024, 768), await ReadAsync(content));
    }

    // The tiles' small extents and the grid's own extent must not stand in for the grid's output size.
    [Theory]
    [InlineData(4096u, 4096u)]
    [InlineData(1024u, 769u)]
    public async Task TryReadAsync_WhenTheHeifGridOutputDisagreesWithItsSpatialExtent_ReturnsNull(uint width, uint height)
    {
        byte[] grid = ImageBytes.Grid(width, height);

        Assert.Null(await ReadAsync(GridHeif(ImageBytes.Iloc(1, 1, 0, (uint)grid.Length), ImageBytes.Box("idat", grid))));
    }

    [Theory]
    [InlineData(0, 10_000u, 8u, 8)]
    [InlineData(1, 100u, 8u, 8)]
    [InlineData(1, 0u, 8u, 6)]
    [InlineData(1, 0u, 6u, 8)]
    [InlineData(1, 0u, 0u, 8)]
    [InlineData(2, 0u, 8u, 8)]
    public async Task TryReadAsync_WhenTheHeifGridDataCannotBeRead_ReturnsNull(ushort method, uint offset, uint length, int storedBytes)
    {
        byte[] itemData = ImageBytes.Box("idat", ImageBytes.Grid(1024, 768)[..storedBytes]);
        byte[] content = GridHeif(ImageBytes.Iloc(1, method, offset, length), itemData);

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifGridHasNoItemLocation_ReturnsNull()
    {
        Assert.Null(await ReadAsync(GridHeif(ImageBytes.Box("idat", ImageBytes.Grid(1024, 768)))));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifGridHasAnUnknownVersion_ReturnsNull()
    {
        byte[] grid = ImageBytes.Grid(1024, 768);

        grid[0] = 1;

        Assert.Null(await ReadAsync(GridHeif(ImageBytes.Iloc(1, 1, 0, (uint)grid.Length), ImageBytes.Box("idat", grid))));
    }

    [Theory]
    [InlineData(300u, 200u, true)]
    [InlineData(3000u, 200u, false)]
    public async Task TryReadAsync_WhenTheHeifPrimaryItemIsAnOverlay_ReturnsItsOutputSizeOnlyWhenItMatches(
        uint width,
        uint height,
        bool matches
    )
    {
        byte[] overlay = ImageBytes.Overlay(width, height, true);

        byte[] content = Heif(
            "iovl",
            ImageBytes.Ispe(300, 200),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81)),
            ImageBytes.Iloc(1, 1, 0, (uint)overlay.Length),
            ImageBytes.Box("idat", overlay)
        );

        Assert.Equal(matches ? Size(300, 200) : null, await ReadAsync(content));
    }

    [Theory]
    [InlineData(1, 10, 100)]
    [InlineData(3, 10, 100)]
    [InlineData(0xFD, 10, 100)]
    [InlineData(0, 100, 10)]
    [InlineData(2, 100, 10)]
    public async Task TryReadAsync_WhenTheHeifPrimaryItemHasARotation_AppliesIt(byte angle, int width, int height)
    {
        byte[] content = Heif(
            "av01",
            ImageBytes.Concat(ImageBytes.Ispe(100, 10), ImageBytes.Box("irot", [angle])),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81, 0x82))
        );

        Assert.Equal(Size(width, height), await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifRotationBelongsToAnotherItem_IgnoresIt()
    {
        byte[] content = Heif(
            "av01",
            ImageBytes.Concat(ImageBytes.Ispe(100, 10), ImageBytes.Box("irot", [1])),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81), ImageBytes.IpmaEntry(2, 0x81, 0x82))
        );

        Assert.Equal(Size(100, 10), await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifRotationIsEmpty_ReturnsNull()
    {
        byte[] content = Heif(
            "av01",
            ImageBytes.Concat(ImageBytes.Ispe(100, 10), ImageBytes.Box("irot")),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81), ImageBytes.IpmaEntry(2, 0x82))
        );

        Assert.Null(await ReadAsync(content));
    }

    [Theory]
    [InlineData("iden")]
    [InlineData("tmap")]
    [InlineData("jpeg")]
    [InlineData("xxxx")]
    public async Task TryReadAsync_WhenTheHeifPrimaryItemTypeIsNotSupported_ReturnsNull(string itemType)
    {
        Assert.Null(await ReadAsync(Heif(itemType, ImageBytes.Ispe(7, 5), ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81)))));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifPrimaryItemInfoHasNoType_ReturnsNull()
    {
        byte[] content = ImageBytes.Concat(
            ImageBytes.Ftyp("avif"),
            ImageBytes.Meta(
                ImageBytes.Pitm(1),
                ImageBytes.Iinf(ImageBytes.FullBox("infe", 1, ImageBytes.BigEndian16(1), ImageBytes.BigEndian16(0), [0, 0, 0])),
                ImageBytes.Box("iprp", ImageBytes.Box("ipco", ImageBytes.Ispe(7, 5)), ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81)))
            )
        );

        Assert.Null(await ReadAsync(content));
    }

    // Version 0 has no construction method, so the grid data sits at a file offset.
    [Fact]
    public async Task TryReadAsync_WhenTheHeifItemLocationIsVersion0_ReadsTheGridAtItsFileOffset()
    {
        byte[] grid = ImageBytes.Grid(1024, 768);

        byte[] Locations(uint offset) => IlocBox(
            0,
            0x44,
            0x00,
            ImageBytes.BigEndian16(1),
            ImageBytes.BigEndian16(1),
            ImageBytes.BigEndian16(0),
            ImageBytes.BigEndian16(1),
            ImageBytes.BigEndian32(offset),
            ImageBytes.BigEndian32((uint)grid.Length)
        );

        int gridOffset = GridHeif(Locations(0)).Length + 8;

        byte[] content = ImageBytes.Concat(GridHeif(Locations((uint)gridOffset)), ImageBytes.Box("mdat", grid));

        Assert.Equal(Size(1024, 768), await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifItemLocationIsVersion2_ReadsWideItemIdsAndCounts()
    {
        byte[] grid = ImageBytes.Grid(1024, 768);

        byte[] locations = IlocBox(
            2,
            0x44,
            0x00,
            ImageBytes.BigEndian32(1),
            ImageBytes.BigEndian32(1),
            ImageBytes.BigEndian16(1),
            ImageBytes.BigEndian16(0),
            ImageBytes.BigEndian16(1),
            ImageBytes.BigEndian32(0),
            ImageBytes.BigEndian32((uint)grid.Length)
        );

        Assert.Equal(Size(1024, 768), await ReadAsync(GridHeif(locations, ImageBytes.Box("idat", grid))));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifItemLocationHasABaseOffsetAndIndices_AddsTheOffsetsAndSkipsTheIndex()
    {
        byte[] grid = ImageBytes.Grid(1024, 768);

        byte[] locations = IlocBox(
            1,
            0x44,
            0x44,
            ImageBytes.BigEndian16(1),
            ImageBytes.BigEndian16(1),
            ImageBytes.BigEndian16(1),
            ImageBytes.BigEndian16(0),
            ImageBytes.BigEndian32(4),
            ImageBytes.BigEndian16(1),
            ImageBytes.BigEndian32(99),
            ImageBytes.BigEndian32(2),
            ImageBytes.BigEndian32((uint)grid.Length)
        );

        Assert.Equal(Size(1024, 768), await ReadAsync(GridHeif(locations, ImageBytes.Box("idat", new byte[6], grid))));
    }

    [Fact]
    public async Task TryReadAsync_WhenAnotherHeifItemHasSeveralExtents_SkipsThem()
    {
        byte[] grid = ImageBytes.Grid(1024, 768);

        byte[] locations = IlocBox(
            1,
            0x44,
            0x00,
            ImageBytes.BigEndian16(2),
            ImageBytes.BigEndian16(2),
            ImageBytes.BigEndian16(1),
            ImageBytes.BigEndian16(0),
            ImageBytes.BigEndian16(3),
            new byte[24],
            ImageBytes.BigEndian16(1),
            ImageBytes.BigEndian16(1),
            ImageBytes.BigEndian16(0),
            ImageBytes.BigEndian16(1),
            ImageBytes.BigEndian32(0),
            ImageBytes.BigEndian32((uint)grid.Length)
        );

        Assert.Equal(Size(1024, 768), await ReadAsync(GridHeif(locations, ImageBytes.Box("idat", grid))));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifGridHasTwoExtents_ReturnsNull()
    {
        byte[] grid = ImageBytes.Grid(1024, 768);

        byte[] locations = IlocBox(
            1,
            0x44,
            0x00,
            ImageBytes.BigEndian16(1),
            ImageBytes.BigEndian16(1),
            ImageBytes.BigEndian16(1),
            ImageBytes.BigEndian16(0),
            ImageBytes.BigEndian16(2),
            ImageBytes.BigEndian32(0),
            ImageBytes.BigEndian32(4),
            ImageBytes.BigEndian32(4),
            ImageBytes.BigEndian32(4)
        );

        Assert.Null(await ReadAsync(GridHeif(locations, ImageBytes.Box("idat", grid))));
    }

    [Theory]
    [InlineData(0x00, 2)]
    [InlineData(0x44, 0xFFFF)]
    public async Task TryReadAsync_WhenAHeifItemLocationClaimsMoreExtentsThanItsBytes_ReturnsNull(byte sizes, ushort extentCount)
    {
        byte[] locations = IlocBox(
            1,
            sizes,
            0x00,
            ImageBytes.BigEndian16(1),
            ImageBytes.BigEndian16(2),
            ImageBytes.BigEndian16(1),
            ImageBytes.BigEndian16(0),
            ImageBytes.BigEndian16(extentCount),
            new byte[16]
        );

        Assert.Null(await ReadAsync(GridHeif(locations, ImageBytes.Box("idat", ImageBytes.Grid(1024, 768)))));
    }

    // 65,535 items of 65,535 empty extents each took billions of steps before the extents were bounded by the bytes left.
    [Fact(Timeout = 5000)]
    public async Task TryReadAsync_WhenEveryHeifItemLocationHasManyEmptyExtents_ReturnsNullQuickly()
    {
        byte[] item = ImageBytes.Concat(ImageBytes.BigEndian16(2), ImageBytes.BigEndian16(0), ImageBytes.BigEndian16(0xFFFF));
        byte[] locations = IlocBox(0, 0x00, 0x00, ImageBytes.BigEndian16(0xFFFF), ImageBytes.Concat([.. Enumerable.Repeat(item, 0xFFFF)]));

        IFormFile file = FileUpload.Create(GridHeif(locations, ImageBytes.Box("idat", ImageBytes.Grid(1024, 768))));

        Assert.Null(await ImageDimensionsReader.TryReadAsync(file, TestContext.Current.CancellationToken));
    }

    // 255 associations with the last of 32,767 properties made every lookup walk the whole ipco box.
    [Fact(Timeout = 5000)]
    public async Task TryReadAsync_WhenTheHeifPrimaryItemHasManyAssociations_ResolvesEachPropertyOnce()
    {
        const int propertyCount = 32_767;

        byte[] properties = ImageBytes.Concat([.. Enumerable.Repeat(ImageBytes.Box("free"), propertyCount - 1), ImageBytes.Ispe(7, 5)]);
        byte[] lastIndex = ImageBytes.BigEndian16(propertyCount);

        byte[] associations = ImageBytes.Box(
            "ipma",
            [0, 0, 0, 1],
            ImageBytes.BigEndian32(1),
            ImageBytes.BigEndian16(1),
            [255],
            ImageBytes.Concat([.. Enumerable.Repeat(ImageBytes.BigEndian16(propertyCount - 1), 254), lastIndex])
        );

        IFormFile file = FileUpload.Create(Heif("av01", properties, associations));

        Assert.Equal(Size(7, 5), await ImageDimensionsReader.TryReadAsync(file, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(80u, 1u, 40u, 1u, 80, 40)]
    [InlineData(160u, 2u, 120u, 3u, 80, 40)]
    [InlineData(100u, 1u, 50u, 1u, 100, 50)]
    public async Task TryReadAsync_WhenTheHeifPrimaryItemHasACleanAperture_ReturnsTheCroppedAndTheUncroppedSize(
        uint widthN,
        uint widthD,
        uint heightN,
        uint heightD,
        int width,
        int height
    )
    {
        byte[] content = Heif(
            "av01",
            ImageBytes.Concat(ImageBytes.Ispe(100, 50), ImageBytes.Clap(widthN, widthD, heightN, heightD)),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81, 0x82))
        );

        Assert.Equal(new ImageDimensionRange(width, height, 100, 50), await ReadAsync(content));
    }

    // The transforms apply in association order: a crop before the turn is checked against 100 x 50, one after it against 50 x 100.
    // Either way the uncropped 100 x 50 extent is turned too, so the largest size is 50 x 100.
    [Theory]
    [InlineData(80u, 40u, true, 40, 80)]
    [InlineData(80u, 40u, false, 0, 0)]
    [InlineData(40u, 80u, false, 40, 80)]
    public async Task TryReadAsync_WhenTheHeifPrimaryItemIsCroppedAndRotated_AppliesThemInOrder(
        uint clapWidth,
        uint clapHeight,
        bool isCropFirst,
        int width,
        int height
    )
    {
        byte[] content = Heif(
            "av01",
            ImageBytes.Concat(ImageBytes.Ispe(100, 50), ImageBytes.Clap(clapWidth, 1, clapHeight, 1), ImageBytes.Box("irot", [1])),
            ImageBytes.Ipma(isCropFirst ? ImageBytes.IpmaEntry(1, 0x81, 0x82, 0x83) : ImageBytes.IpmaEntry(1, 0x81, 0x83, 0x82))
        );

        Assert.Equal(width is 0 ? null : new ImageDimensionRange(width, height, 50, 100), await ReadAsync(content));
    }

    [Theory]
    [InlineData(80u, 0u, 40u, 1u)]
    [InlineData(80u, 1u, 40u, 0u)]
    [InlineData(81u, 2u, 40u, 1u)]
    [InlineData(80u, 1u, 41u, 3u)]
    [InlineData(0u, 1u, 40u, 1u)]
    [InlineData(101u, 1u, 40u, 1u)]
    [InlineData(80u, 1u, 51u, 1u)]
    public async Task TryReadAsync_WhenTheHeifCleanApertureIsInvalid_ReturnsNull(uint widthN, uint widthD, uint heightN, uint heightD)
    {
        byte[] content = Heif(
            "av01",
            ImageBytes.Concat(ImageBytes.Ispe(100, 50), ImageBytes.Clap(widthN, widthD, heightN, heightD)),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81, 0x82))
        );

        Assert.Null(await ReadAsync(content));
    }

    // A 80 x 40 window in 100 x 50 may move at most 10 pixels sideways and 5 up or down before an edge leaves the image.
    [Theory]
    [InlineData(10, 1u, 5, 1u, true)]
    [InlineData(-10, 1u, -5, 1u, true)]
    [InlineData(20, 2u, 9, 2u, true)]
    [InlineData(11, 1u, 0, 1u, false)]
    [InlineData(-11, 1u, 0, 1u, false)]
    [InlineData(21, 2u, 0, 1u, false)]
    [InlineData(0, 1u, 6, 1u, false)]
    [InlineData(0, 1u, -11, 2u, false)]
    [InlineData(0, 0u, 0, 1u, false)]
    [InlineData(0, 1u, 0, 0u, false)]
    public async Task TryReadAsync_WhenTheHeifCleanApertureIsMoved_RequiresItToStayInsideTheImage(
        int horizontalOffsetN,
        uint horizontalOffsetD,
        int verticalOffsetN,
        uint verticalOffsetD,
        bool hasDimensions
    )
    {
        byte[] clap = ImageBytes.Clap(80, 1, 40, 1, horizontalOffsetN, horizontalOffsetD, verticalOffsetN, verticalOffsetD);
        byte[] associations = ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81, 0x82));
        byte[] content = Heif("av01", ImageBytes.Concat(ImageBytes.Ispe(100, 50), clap), associations);

        Assert.Equal(hasDimensions ? new ImageDimensionRange(80, 40, 100, 50) : null, await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifCleanApertureIsTooShort_ReturnsNull()
    {
        byte[] content = Heif(
            "av01",
            ImageBytes.Concat(ImageBytes.Ispe(100, 50), ImageBytes.Box("clap", new byte[28])),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81, 0x82))
        );

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifPrimaryItemIsScaled_ReturnsNull()
    {
        byte[] content = Heif(
            "av01",
            ImageBytes.Concat(ImageBytes.Ispe(100, 50), ImageBytes.Box("iscl", new byte[12])),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81, 0x82))
        );

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifPrimaryItemIsMirrored_KeepsItsSize()
    {
        byte[] content = Heif(
            "av01",
            ImageBytes.Concat(ImageBytes.Ispe(100, 50), ImageBytes.Box("imir", [1])),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81, 0x82))
        );

        Assert.Equal(Size(100, 50), await ReadAsync(content));
    }

    [Theory]
    [InlineData("moov")]
    [InlineData("meta")]
    public async Task TryReadAsync_WhenAHeifBoxAfterALargeMediaDataBoxBreaksTheLayout_ReturnsNull(string type)
    {
        byte[] content = ImageBytes.Concat(
            ImageBytes.Sample("avif"),
            ImageBytes.Box("mdat", new byte[2 * _mebibyte]),
            ImageBytes.Box(type, new byte[8])
        );

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifEndsWithALargeMediaDataBox_ReturnsItsDimensions()
    {
        byte[] content = ImageBytes.Concat(ImageBytes.Sample("avif"), ImageBytes.Box("mdat", new byte[2 * _mebibyte]));

        Assert.Equal(Size(7, 5), await ReadAsync(content));
    }

    [Theory]
    [InlineData(8)]
    [InlineData(-4)]
    public async Task TryReadAsync_WhenALargeHeifMediaDataBoxDoesNotEndAtTheFileEnd_ReturnsNull(int sizeError)
    {
        int mediaDataSize = 2 * _mebibyte + 8;
        byte[] content = ImageBytes.Concat(
            ImageBytes.Sample("avif"),
            ImageBytes.BigEndian32((uint)(mediaDataSize + sizeError)),
            ImageBytes.Ascii("mdat"),
            new byte[2 * _mebibyte]
        );

        Assert.Null(await ReadAsync(content));
    }

    [Theory]
    [InlineData(1023, true)]
    [InlineData(1024, false)]
    public async Task TryReadAsync_WhenTheHeifHasManyTopLevelBoxes_ReadsAtMost1024(int freeBoxes, bool hasDimensions)
    {
        byte[] content = ImageBytes.Concat([ImageBytes.Sample("avif"), .. Enumerable.Repeat(ImageBytes.Box("free"), freeBoxes - 1)]);

        Assert.Equal(hasDimensions ? Size(7, 5) : null, await ReadAsync(content));
    }

    // The declared length hides the moov box after the large media data box, so the stream's own length must decide.
    [Fact]
    public async Task TryReadAsync_WhenTheUploadLengthDiffersFromItsStream_ReturnsNull()
    {
        byte[] movie = ImageBytes.Box("moov", new byte[8]);
        byte[] content = ImageBytes.Concat(ImageBytes.Sample("avif"), ImageBytes.Box("mdat", new byte[2 * _mebibyte]), movie);

        var file = new SeekableFormFile(content, content.Length - movie.Length);

        Assert.Null(await ImageDimensionsReader.TryReadAsync(file, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifHasALargeMediaDataBox_OpensTheUploadOnce()
    {
        byte[] content = ImageBytes.Concat(ImageBytes.Sample("avif"), ImageBytes.Box("mdat", new byte[2 * _mebibyte]));

        var file = new SeekableFormFile(content, content.Length);

        Assert.Equal(Size(7, 5), await ImageDimensionsReader.TryReadAsync(file, TestContext.Current.CancellationToken));
        Assert.Equal(1, file.OpenCount);
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifStreamCannotSeekAndEveryBoxIsRead_ReturnsItsDimensions()
    {
        IFormFile file = new NonSeekableFormFile(ImageBytes.Concat(ImageBytes.Sample("avif"), ImageBytes.Box("mdat", new byte[64])));

        Assert.Equal(Size(7, 5), await ImageDimensionsReader.TryReadAsync(file, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifStreamCannotSeekPastTheFirstMebibyte_ReturnsNull()
    {
        byte[] content = ImageBytes.Concat(ImageBytes.Sample("avif"), ImageBytes.Box("mdat", new byte[2 * _mebibyte]));
        IFormFile file = new NonSeekableFormFile(content);

        Assert.Null(await ImageDimensionsReader.TryReadAsync(file, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("avis", "mif1")]
    [InlineData("msf1", "mif1")]
    [InlineData("hevc", "heic")]
    [InlineData("hevx", "heic")]
    [InlineData("mif1", "avis")]
    [InlineData("heic", "hevc")]
    [InlineData("mif1", "hevm")]
    [InlineData("mif1", "hevs")]
    public async Task TryReadAsync_WhenTheHeifHasASequenceBrand_ReturnsNull(string majorBrand, string compatibleBrand)
    {
        byte[] content = ImageBytes.Concat(ImageBytes.Ftyp(majorBrand, "miaf", compatibleBrand), ImageBytes.Sample("avif")[16..]);

        Assert.Null(await ReadAsync(content));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TryReadAsync_WhenTheHeifHasAMovieBox_ReturnsNull(bool isAfterTheMeta)
    {
        byte[] movie = ImageBytes.Box("moov", new byte[8]);
        byte[] image = ImageBytes.Sample("avif");

        byte[] content = isAfterTheMeta ? ImageBytes.Concat(image, movie) : ImageBytes.Concat(image[..16], movie, image[16..]);

        Assert.Null(await ReadAsync(content));
    }

    [Theory]
    [InlineData("meta")]
    [InlineData("iprp")]
    [InlineData("ipco")]
    public async Task TryReadAsync_WhenAHeifBoxThatMustBeSingleRepeats_ReturnsNull(string type)
    {
        byte[] associations = ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81));

        byte[] content = type switch
        {
            "meta" => ImageBytes.Concat(ImageBytes.Sample("avif"), ImageBytes.Sample("avif")[16..]),
            "iprp" => Heif(
                "av01",
                ImageBytes.Ispe(7, 5),
                associations,
                ImageBytes.Box("iprp", ImageBytes.Box("ipco", ImageBytes.Ispe(900, 900)), associations)
            ),
            _ => ImageBytes.Concat(
                ImageBytes.Ftyp("avif"),
                ImageBytes.Meta(
                    ImageBytes.Pitm(1),
                    ImageBytes.Iinf(ImageBytes.Infe(1, "av01")),
                    ImageBytes.Box(
                        "iprp",
                        ImageBytes.Box("ipco", ImageBytes.Ispe(7, 5)),
                        ImageBytes.Box("ipco", ImageBytes.Ispe(900, 900)),
                        associations
                    )
                )
            )
        };

        Assert.Null(await ReadAsync(content));
    }

    [Theory]
    [InlineData(0u, 5u)]
    [InlineData(0x80000000u, 5u)]
    public async Task TryReadAsync_WhenAnyHeifSpatialExtentIsOutOfRange_ReturnsNull(uint width, uint height)
    {
        byte[] content = Heif(
            "av01",
            ImageBytes.Concat(ImageBytes.Ispe(8, 6), ImageBytes.Ispe(width, height)),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81))
        );

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenAHeifBoxUsesALargeSize_SkipsIt()
    {
        byte[] content = ImageBytes.Concat(
            ImageBytes.Ftyp("avif"),
            ImageBytes.LargeBoxHeader("free", 24),
            new byte[8],
            ImageBytes.Sample("avif")[16..]
        );

        Assert.Equal(Size(7, 5), await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheLastHeifBoxHasSizeZero_ReadsItToTheEnd()
    {
        byte[] content = ImageBytes.Sample("avif");

        ImageBytes.BigEndian32(0).CopyTo(content, 16);

        Assert.Equal(Size(7, 5), await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifHasNoMetaBox_ReturnsNull()
    {
        Assert.Null(await ReadAsync(ImageBytes.Concat(ImageBytes.Ftyp("avif"), ImageBytes.Box("mdat", new byte[32]))));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifMetaBoxIsTooShort_ReturnsNull()
    {
        Assert.Null(await ReadAsync(ImageBytes.Concat(ImageBytes.Ftyp("avif"), ImageBytes.Box("meta", [0, 0]))));
    }

    [Theory]
    [InlineData(4u)]
    [InlineData(7u)]
    [InlineData(10_000u)]
    public async Task TryReadAsync_WhenAHeifBoxSizeDoesNotFitTheData_ReturnsNull(uint size)
    {
        byte[] content = ImageBytes.Sample("avif");

        ImageBytes.BigEndian32(size).CopyTo(content, 16);

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifSpatialExtentIsTooShort_ReturnsNull()
    {
        byte[] shortExtent = ImageBytes.FullBox("ispe", 0, ImageBytes.BigEndian32(7));
        byte[] content = Heif("av01", shortExtent, ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81)));

        Assert.Null(await ReadAsync(content));
    }

    [Theory]
    [InlineData(0u, 5u)]
    [InlineData(7u, 0u)]
    [InlineData(0x80000000u, 5u)]
    [InlineData(7u, uint.MaxValue)]
    public async Task TryReadAsync_WhenTheHeifSpatialExtentIsOutOfRange_ReturnsNull(uint width, uint height)
    {
        Assert.Null(await ReadAsync(Heif("av01", ImageBytes.Ispe(width, height), ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81)))));
    }

    // RV-1: offset + size overflowed for a box after the first, and the slice threw ArgumentOutOfRangeException.
    [Theory]
    [InlineData((ulong)long.MaxValue)]
    [InlineData((ulong)(long.MaxValue - 8))]
    [InlineData(ulong.MaxValue)]
    public async Task TryReadAsync_WhenAHeifBoxAfterTheFirstHasAnOversizedLargeSize_ReturnsNullWithoutThrowing(ulong size)
    {
        byte[] content = ImageBytes.Concat(ImageBytes.Ftyp("avif"), ImageBytes.LargeBoxHeader("meta", size), new byte[16]);

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheFirstHeifBoxHasAnOversizedLargeSize_ReturnsNull()
    {
        byte[] content = ImageBytes.Concat(ImageBytes.LargeBoxHeader("ftyp", long.MaxValue), ImageBytes.Ascii("avif"), new byte[28]);

        Assert.Null(await ReadAsync(content));
    }

    // RV-1 in a nested box: the scan cannot read past the oversized box, so the extents after it are unknown.
    [Fact]
    public async Task TryReadAsync_WhenANestedHeifBoxHasAnOversizedLargeSize_ReturnsNull()
    {
        byte[] content = Heif(
            "av01",
            ImageBytes.Concat(ImageBytes.Ispe(9, 8), ImageBytes.LargeBoxHeader("free", long.MaxValue), new byte[8]),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81))
        );

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifPropertyContainerEndsInsideABoxHeader_ReturnsNull()
    {
        byte[] properties = ImageBytes.Concat(ImageBytes.Ispe(9, 8), new byte[4]);
        byte[] content = Heif("av01", properties, ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81)));

        Assert.Null(await ReadAsync(content));
    }

    [Theory]
    [InlineData("iprp")]
    [InlineData("ipco")]
    [InlineData("ispe")]
    [InlineData("iinf")]
    public async Task TryReadAsync_WhenANestedHeifBoxHasSizeZero_ReturnsNull(string type)
    {
        byte[] content = ImageBytes.Sample("avif");
        int typeOffset = content.AsSpan().IndexOf(ImageBytes.Ascii(type));

        ImageBytes.BigEndian32(0).CopyTo(content, typeOffset - 4);

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifEndsWithAMediaDataBoxOfSizeZero_ReturnsItsDimensions()
    {
        byte[] content = ImageBytes.Concat(ImageBytes.Sample("avif"), ImageBytes.BigEndian32(0), ImageBytes.Ascii("mdat"), new byte[64]);

        Assert.Equal(Size(7, 5), await ReadAsync(content));
    }

    // A size-0 meta box runs to the end of the file, so a second pitm and iprp past the first 1 MiB belong to it.
    [Fact]
    public async Task TryReadAsync_WhenATopLevelHeifMetaBoxOfSizeZeroRunsPastTheFirstMebibyte_ReturnsNull()
    {
        byte[] metaContent = ImageBytes.Sample("avif")[(16 + 8)..];
        int paddingLength = _mebibyte - 16 - 8 - metaContent.Length - 8;

        byte[] content = ImageBytes.Concat(
            ImageBytes.Ftyp("avif"),
            ImageBytes.BigEndian32(0),
            ImageBytes.Ascii("meta"),
            metaContent,
            ImageBytes.Box("free", new byte[paddingLength]),
            ImageBytes.Pitm(2),
            ImageBytes.Box("iprp", ImageBytes.Box("ipco", ImageBytes.Ispe(9000, 9000)), ImageBytes.Ipma(ImageBytes.IpmaEntry(2, 0x81)))
        );

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifMetaBoxIsPastTheFirstMebibyte_ReturnsNull()
    {
        byte[] content = ImageBytes.Concat(
            ImageBytes.Ftyp("avif"),
            ImageBytes.Box("mdat", new byte[_mebibyte]),
            ImageBytes.Sample("avif")[16..]
        );

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifMetaBoxIsWithinTheFirstMebibyte_ReturnsItsDimensions()
    {
        byte[] content = ImageBytes.Concat(
            ImageBytes.Ftyp("avif"),
            ImageBytes.Box("mdat", new byte[_mebibyte - 200]),
            ImageBytes.Sample("avif")[16..]
        );

        Assert.Equal(Size(7, 5), await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifMetaBoxEndsPastTheFirstMebibyte_ReturnsNull()
    {
        byte[] meta = ImageBytes.Meta(
            ImageBytes.Pitm(1),
            ImageBytes.Iinf(ImageBytes.Infe(1, "av01")),
            ImageBytes.Box("iprp", ImageBytes.Box("ipco", ImageBytes.Ispe(7, 5)), ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81))),
            ImageBytes.Box("free", new byte[400])
        );

        Assert.Null(await ReadAsync(HeifWithMetaNearTheReadLimit(meta)));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifMetaBoxStartsNearTheReadLimitAndFits_ReturnsItsDimensions()
    {
        Assert.Equal(Size(7, 5), await ReadAsync(HeifWithMetaNearTheReadLimit(ImageBytes.Sample("avif")[16..])));
    }

    [Fact]
    public async Task TryReadAsync_WhenThePngIsLargerThanTheReadLimit_StillReadsItsHeader()
    {
        Assert.Equal(Size(7, 5), await ReadAsync(ImageBytes.Concat(ImageBytes.Png(7, 5), new byte[2 * _mebibyte])));
    }

    // Each APP1 segment is 65,537 bytes, so 16 of them push the frame header past the first 1 MiB.
    private static byte[] JpegWithFrameAfter(int segmentCount) => ImageBytes.Concat(
        [0xFF, 0xD8],
        ImageBytes.Concat([.. Enumerable.Range(0, segmentCount).Select(_ => ImageBytes.JpegSegment(0xE1, new byte[65_533]))]),
        ImageBytes.Jpeg(7, 5)[2..]
    );

    // The meta box starts 200 bytes before the 1 MiB read limit; the spatial extent itself is always within it.
    private static byte[] HeifWithMetaNearTheReadLimit(byte[] meta)
        => ImageBytes.Concat(ImageBytes.Ftyp("avif"), ImageBytes.Box("mdat", new byte[_mebibyte - 224]), meta);

    private static byte[] Tiff(bool isLittleEndian, params byte[][] entries)
        => ImageBytes.Concat(ImageBytes.TiffHeader(isLittleEndian, 8), ImageBytes.TiffDirectory(isLittleEndian, entries));

    private static byte[] TiffWithDirectoryAt(int directoryOffset) => ImageBytes.Concat(
        ImageBytes.TiffHeader(true, (uint)directoryOffset),
        new byte[directoryOffset - 8],
        ImageBytes.TiffDirectory(true, ImageBytes.TiffEntry(true, 256, 3, 1, 7), ImageBytes.TiffEntry(true, 257, 3, 1, 5))
    );

    // An AVIF file whose primary item 1 has the item type, next to an av01 item 2, with the properties, associations and meta boxes.
    private static byte[] Heif(string itemType, byte[] properties, byte[] associations, params byte[][] metaBoxes) => ImageBytes.Concat(
        ImageBytes.Ftyp("avif"),
        ImageBytes.Meta([
            ImageBytes.Pitm(1),
            ImageBytes.Iinf(ImageBytes.Infe(1, itemType), ImageBytes.Infe(2, "av01")),
            ImageBytes.Box("iprp", ImageBytes.Box("ipco", properties), associations),
            .. metaBoxes
        ])
    );

    // A 1024 x 768 grid primary item whose tile, item 2, has a 512 x 384 extent.
    private static byte[] GridHeif(params byte[][] metaBoxes) => Heif(
        "grid",
        ImageBytes.Concat(ImageBytes.Ispe(1024, 768), ImageBytes.Ispe(512, 384)),
        ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81), ImageBytes.IpmaEntry(2, 0x82)),
        metaBoxes
    );

    // An iloc box written field by field: offset and length sizes in the high and low half of the first size byte, base offset
    // and index sizes in those of the second.
    private static byte[] IlocBox(byte version, byte sizes, byte baseAndIndexSizes, params byte[][] fields)
        => ImageBytes.FullBox("iloc", version, [sizes, baseAndIndexSizes], ImageBytes.Concat(fields));

    private static ImageDimensionRange Size(int width, int height) => new(width, height, width, height);

    private static Task<ImageDimensionRange?> ReadAsync(byte[] content)
        => ImageDimensionsReader.TryReadAsync(FileUpload.Create(content), TestContext.Current.CancellationToken);
}
