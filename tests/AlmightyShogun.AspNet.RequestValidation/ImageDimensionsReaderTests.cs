namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ImageDimensionsReaderTests
{
    public static TheoryData<string> Formats => new()
    {
        "png", "gif87a", "gif89a", "jpeg", "jpeg-progressive", "webp-lossy", "webp-lossless", "webp-extended", "bmp", "bmp-core",
        "tiff-little-endian", "tiff-big-endian", "ico", "avif", "avis", "heic", "heix", "heim", "heis", "hevc", "mif1", "msf1"
    };

    public static TheoryData<byte> FrameMarkers => new() { 0xC0, 0xC1, 0xC2, 0xC3, 0xC5, 0xC6, 0xC7, 0xC9, 0xCA, 0xCB, 0xCD, 0xCE, 0xCF };

    private const int _mebibyte = 1024 * 1024;

    [Theory]
    [MemberData(nameof(Formats))]
    public async Task TryReadAsync_WhenTheFormatIsSupported_ReturnsItsDimensions(string format)
    {
        Assert.Equal(new ImageDimensions(ImageBytes.SampleWidth, ImageBytes.SampleHeight), await ReadAsync(ImageBytes.Sample(format)));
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
        Assert.Equal(new ImageDimensions(65535, 40000), await ReadAsync(ImageBytes.Gif(65535, 40000)));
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
        Assert.Equal(new ImageDimensions(640, 480), await ReadAsync(ImageBytes.Jpeg(640, 480, marker)));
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

        Assert.Equal(new ImageDimensions(7, 5), await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenJpegMarkersHaveFillBytesAndStandaloneMarkers_SkipsThem()
    {
        byte[] content = ImageBytes.Concat([0xFF, 0xD8, 0xFF, 0xD0, 0xFF, 0x01, 0xFF, 0xFF, 0xFF], ImageBytes.Jpeg(7, 5)[3..]);

        Assert.Equal(new ImageDimensions(7, 5), await ReadAsync(content));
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
        Assert.Equal(new ImageDimensions(7, 5), await ReadAsync(JpegWithFrameAfter(15)));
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

        Assert.Equal(new ImageDimensions(7, 5), await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheWebPExtendedSizeIsAtItsMaximum_Returns24BitDimensions()
    {
        Assert.Equal(new ImageDimensions(16_777_216, 1), await ReadAsync(ImageBytes.WebPExtended(16_777_216, 1)));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheWebPLosslessSizeIsAtItsMaximum_Returns14BitDimensions()
    {
        Assert.Equal(new ImageDimensions(16_384, 16_384), await ReadAsync(ImageBytes.WebPLossless(16_384, 16_384)));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheWebPLossySizeHasScaleBits_IgnoresThem()
    {
        byte[] content = ImageBytes.WebP(ImageBytes.WebPChunk(
            "VP8 ",
            ImageBytes.Concat([0, 0, 0, 0x9D, 0x01, 0x2A], ImageBytes.LittleEndian16(0xC007), ImageBytes.LittleEndian16(0x4005))
        ));

        Assert.Equal(new ImageDimensions(7, 5), await ReadAsync(content));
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
        Assert.Equal(new ImageDimensions(7, 5), await ReadAsync(ImageBytes.Bmp(7, -5)));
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

        Assert.Equal(new ImageDimensions(70_000, 5), await ReadAsync(content));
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

        Assert.Equal(new ImageDimensions(7, 5), await ReadAsync(content));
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
        Assert.Equal(new ImageDimensions(7, 5), await ReadAsync(TiffWithDirectoryAt(_mebibyte - 30)));
    }

    // RV-4: writers that put the directory after the image data produce large TIFFs whose size cannot be read.
    [Fact]
    public async Task TryReadAsync_WhenTheTiffDirectoryIsPastTheFirstMebibyte_ReturnsNull()
    {
        Assert.Null(await ReadAsync(TiffWithDirectoryAt(_mebibyte + 8)));
    }

    [Fact]
    public async Task TryReadAsync_WhenAnIconSizeByteIsZero_Returns256()
    {
        Assert.Equal(new ImageDimensions(256, 256), await ReadAsync(ImageBytes.Icon(ImageBytes.IconEntry(0, 0))));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheIconHasSeveralImages_ReturnsTheLargestArea()
    {
        byte[] content = ImageBytes.Icon(ImageBytes.IconEntry(16, 16), ImageBytes.IconEntry(48, 32), ImageBytes.IconEntry(32, 32));

        Assert.Equal(new ImageDimensions(48, 32), await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheIconHasNoImages_ReturnsNull()
    {
        Assert.Null(await ReadAsync(ImageBytes.Icon()));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheIconDirectoryIsTruncated_ReturnsNull()
    {
        byte[] content = ImageBytes.Icon(ImageBytes.IconEntry(7, 5), ImageBytes.IconEntry(9, 9));

        Assert.Null(await ReadAsync(content[..^1]));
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
    public async Task TryReadAsync_WhenTheHeifHasAPrimaryItem_ReturnsItsSpatialExtent()
    {
        byte[] content = ImageBytes.Concat(
            ImageBytes.Ftyp("heic"),
            ImageBytes.Meta(
                ImageBytes.Pitm(1),
                ImageBytes.Box(
                    "iprp",
                    ImageBytes.Box("ipco", ImageBytes.Ispe(100, 100), ImageBytes.Ispe(8, 6)),
                    ImageBytes.Ipma(ImageBytes.IpmaEntry(2, 0x81), ImageBytes.IpmaEntry(1, 0x82))
                )
            )
        );

        Assert.Equal(new ImageDimensions(8, 6), await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifPrimaryItemUsesWideIds_ReturnsItsSpatialExtent()
    {
        byte[] content = ImageBytes.Concat(
            ImageBytes.Ftyp("heic"),
            ImageBytes.Meta(
                ImageBytes.FullBox("pitm", 1, ImageBytes.BigEndian32(70_000)),
                ImageBytes.Box(
                    "iprp",
                    ImageBytes.Box("ipco", ImageBytes.Ispe(100, 100), ImageBytes.Ispe(8, 6)),
                    ImageBytes.FullBox("ipma", 1, ImageBytes.BigEndian32(1), ImageBytes.BigEndian32(70_000), [1, 0x02])
                )
            )
        );

        Assert.Equal(new ImageDimensions(8, 6), await ReadAsync(content));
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

        byte[] content = ImageBytes.Concat(
            ImageBytes.Ftyp("avif"),
            ImageBytes.Meta(
                ImageBytes.Pitm(1),
                ImageBytes.Box("iprp", ImageBytes.Box("ipco", ImageBytes.Ispe(100, 100), ImageBytes.Ispe(8, 6)), associations)
            )
        );

        Assert.Equal(new ImageDimensions(8, 6), await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifHasNoPrimaryItem_ReturnsTheLargestSpatialExtent()
    {
        byte[] content = ImageBytes.Concat(
            ImageBytes.Ftyp("avif"),
            ImageBytes.Meta(
                ImageBytes.Box("iprp", ImageBytes.Box("ipco", ImageBytes.Ispe(8, 6), ImageBytes.Ispe(100, 90), ImageBytes.Ispe(10, 10)))
            )
        );

        Assert.Equal(new ImageDimensions(100, 90), await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifPrimaryItemHasNoSpatialExtent_ReturnsTheLargestSpatialExtent()
    {
        byte[] content = ImageBytes.Concat(
            ImageBytes.Ftyp("avif"),
            ImageBytes.Meta(
                ImageBytes.Pitm(1),
                ImageBytes.Box(
                    "iprp",
                    ImageBytes.Box("ipco", ImageBytes.Ispe(8, 6), ImageBytes.Ispe(100, 90)),
                    ImageBytes.Ipma(ImageBytes.IpmaEntry(1))
                )
            )
        );

        Assert.Equal(new ImageDimensions(100, 90), await ReadAsync(content));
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

        Assert.Equal(new ImageDimensions(7, 5), await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheLastHeifBoxHasSizeZero_ReadsItToTheEnd()
    {
        byte[] content = ImageBytes.Sample("avif");

        ImageBytes.BigEndian32(0).CopyTo(content, 16);

        Assert.Equal(new ImageDimensions(7, 5), await ReadAsync(content));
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
        byte[] content = ImageBytes.Concat(
            ImageBytes.Ftyp("avif"),
            ImageBytes.Meta(ImageBytes.Box("iprp", ImageBytes.Box("ipco", ImageBytes.FullBox("ispe", 0, ImageBytes.BigEndian32(7)))))
        );

        Assert.Null(await ReadAsync(content));
    }

    [Theory]
    [InlineData(0u, 5u)]
    [InlineData(7u, 0u)]
    [InlineData(0x80000000u, 5u)]
    [InlineData(7u, uint.MaxValue)]
    public async Task TryReadAsync_WhenTheHeifSpatialExtentIsOutOfRange_ReturnsNull(uint width, uint height)
    {
        byte[] content = ImageBytes.Concat(
            ImageBytes.Ftyp("avif"),
            ImageBytes.Meta(ImageBytes.Box("iprp", ImageBytes.Box("ipco", ImageBytes.Ispe(width, height))))
        );

        Assert.Null(await ReadAsync(content));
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

    // RV-1 in a nested box: the scan stops at the oversized box and keeps the extent it already found.
    [Fact]
    public async Task TryReadAsync_WhenANestedHeifBoxHasAnOversizedLargeSize_KeepsTheExtentsBeforeIt()
    {
        byte[] content = ImageBytes.Concat(
            ImageBytes.Ftyp("avif"),
            ImageBytes.Meta(
                ImageBytes.Box(
                    "iprp",
                    ImageBytes.Box("ipco", ImageBytes.Ispe(9, 8), ImageBytes.LargeBoxHeader("free", long.MaxValue), new byte[8])
                )
            )
        );

        Assert.Equal(new ImageDimensions(9, 8), await ReadAsync(content));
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

        Assert.Equal(new ImageDimensions(7, 5), await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifMetaBoxEndsPastTheFirstMebibyte_ReturnsNull()
    {
        byte[] meta = ImageBytes.Meta(
            ImageBytes.Pitm(1),
            ImageBytes.Box("iprp", ImageBytes.Box("ipco", ImageBytes.Ispe(7, 5)), ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81))),
            ImageBytes.Box("free", new byte[400])
        );

        Assert.Null(await ReadAsync(HeifWithMetaNearTheReadLimit(meta)));
    }

    // A meta box of size 0 runs to the end of the read data, so only the nested box crosses the 1 MiB limit.
    [Fact]
    public async Task TryReadAsync_WhenTheHeifPropertiesBoxEndsPastTheFirstMebibyte_ReturnsNull()
    {
        byte[] meta = ToEnd(ImageBytes.Meta(
            ImageBytes.Pitm(1),
            ImageBytes.Box(
                "iprp",
                ImageBytes.Box("ipco", ImageBytes.Ispe(7, 5)),
                ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81)),
                ImageBytes.Box("free", new byte[400])
            )
        ));

        Assert.Null(await ReadAsync(HeifWithMetaNearTheReadLimit(meta)));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifPropertyContainerEndsPastTheFirstMebibyte_ReturnsNull()
    {
        byte[] meta = ToEnd(ImageBytes.Meta(
            ImageBytes.Pitm(1),
            ToEnd(ImageBytes.Box(
                "iprp",
                ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81)),
                ImageBytes.Box("ipco", ImageBytes.Ispe(7, 5), ImageBytes.Box("free", new byte[400]))
            ))
        ));

        Assert.Null(await ReadAsync(HeifWithMetaNearTheReadLimit(meta)));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheHeifMetaBoxStartsNearTheReadLimitAndFits_ReturnsItsDimensions()
    {
        Assert.Equal(new ImageDimensions(7, 5), await ReadAsync(HeifWithMetaNearTheReadLimit(ImageBytes.Sample("avif")[16..])));
    }

    [Fact]
    public async Task TryReadAsync_WhenThePngIsLargerThanTheReadLimit_StillReadsItsHeader()
    {
        Assert.Equal(new ImageDimensions(7, 5), await ReadAsync(ImageBytes.Concat(ImageBytes.Png(7, 5), new byte[2 * _mebibyte])));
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

    // Sets the box size to 0, which means the box runs to the end of the data.
    private static byte[] ToEnd(byte[] box)
    {
        ImageBytes.BigEndian32(0).CopyTo(box, 0);

        return box;
    }

    private static byte[] Tiff(bool isLittleEndian, params byte[][] entries)
        => ImageBytes.Concat(ImageBytes.TiffHeader(isLittleEndian, 8), ImageBytes.TiffDirectory(isLittleEndian, entries));

    private static byte[] TiffWithDirectoryAt(int directoryOffset) => ImageBytes.Concat(
        ImageBytes.TiffHeader(true, (uint)directoryOffset),
        new byte[directoryOffset - 8],
        ImageBytes.TiffDirectory(true, ImageBytes.TiffEntry(true, 256, 3, 1, 7), ImageBytes.TiffEntry(true, 257, 3, 1, 5))
    );

    private static Task<ImageDimensions?> ReadAsync(byte[] content)
        => ImageDimensionsReader.TryReadAsync(FileUpload.Create(content), TestContext.Current.CancellationToken);
}
