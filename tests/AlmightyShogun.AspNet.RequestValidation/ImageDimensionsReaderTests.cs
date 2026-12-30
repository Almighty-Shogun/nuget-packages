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

    [Fact]
    public async Task TryReadAsync_WhenTheGifFramesLieInsideTheScreen_ReturnsTheScreenSize()
    {
        byte[] content = ImageBytes.GifAnimation(100, 80, ImageBytes.GifFrame(0, 0, 100, 80), ImageBytes.GifFrame(10, 20, 90, 60));

        Assert.Equal(Size(100, 80), await ReadAsync(content));
    }

    // A decoder decodes each frame at its own size, so a frame larger than the logical screen must not pass as the screen size.
    [Theory]
    [InlineData(0, 0, 101, 80, true)]
    [InlineData(0, 0, 100, 81, true)]
    [InlineData(1, 0, 100, 80, true)]
    [InlineData(0, 70, 100, 11, false)]
    [InlineData(0, 0, 65_535, 65_535, false)]
    public async Task TryReadAsync_WhenAGifFrameLeavesTheScreen_ReturnsNull(int left, int top, int width, int height, bool isFirstFrame)
    {
        // A frame of 65535 x 65535 gets the data of one pixel; the screen check rejects it before its data.
        long pixelCount = (long)width * height;
        byte[] imageData = ImageBytes.GifImageData(2, new byte[pixelCount <= 10_000 ? pixelCount : 1]);
        byte[] frame = ImageBytes.GifFrame(left, top, width, height, imageData);
        byte[] otherFrame = ImageBytes.GifFrame(0, 0, 100, 80);

        byte[] content = isFirstFrame
            ? ImageBytes.GifAnimation(100, 80, frame, otherFrame)
            : ImageBytes.GifAnimation(100, 80, otherFrame, frame);

        Assert.Null(await ReadAsync(content));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(10)]
    public async Task TryReadAsync_WhenTheGifEndsBeforeItsTrailer_ReturnsNull(int missingBytes)
    {
        byte[] content = ImageBytes.GifAnimation(100, 80, ImageBytes.GifFrame(0, 0, 100, 80));

        Assert.Null(await ReadAsync(content[..^missingBytes]));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheGifTrailerIsPastTheFirstMebibyte_ReturnsNull()
    {
        byte[] subBlocks = ImageBytes.Concat([.. Enumerable.Repeat(ImageBytes.Concat([255], new byte[255]), 4200)]);
        byte[] comment = ImageBytes.Concat([0x21, 0xFE], subBlocks, [0]);

        Assert.Null(await ReadAsync(ImageBytes.GifAnimation(100, 80, ImageBytes.GifFrame(0, 0, 100, 80), comment)));
    }

    [Fact]
    public async Task TryReadAsync_WhenAGifBlockHasAnUnknownIntroducer_ReturnsNull()
    {
        Assert.Null(await ReadAsync(ImageBytes.GifAnimation(100, 80, ImageBytes.GifFrame(0, 0, 100, 80), [0x00])));
    }

    // Each extension is a valid sub-block chain, but a decoder reads its layout differently and lands on an image descriptor of
    // 65535 x 65535 that the chain hides: ImageSharp reads a graphic control extension as a fixed 6 bytes, a 3-byte first
    // application sub-block without its terminator, XMP data up to its first 0 byte and one byte more, and the blocks after an
    // unknown label; libnsgif, giflib and ImageSharp read the chain after an empty first sub-block; SkiaSharp 2.x reads at least
    // 3 bytes from each sub-block of a NETSCAPE2.0 or ANIMEXTS1.0 extension. An application or plain text extension whose first
    // block has another size than the format gives is refused too.
    [Theory]
    [InlineData("emptyApplicationExtension")]
    [InlineData("graphicControlOfAnotherSize")]
    [InlineData("graphicControlWithAnotherSubBlock")]
    [InlineData("unknownLabel")]
    [InlineData("emptyApplicationData")]
    [InlineData("loopCountWithAnotherSubBlock")]
    [InlineData("xmpWithoutItsTrailer")]
    [InlineData("emptyComment")]
    [InlineData("plainTextOfAnotherBlockSize")]
    [InlineData("applicationOfAnotherBlockSize")]
    [InlineData("graphicControlOfSmallerSubBlocks")]
    [InlineData("loopSubBlockOfOneByte")]
    [InlineData("loopSubBlockOfTwoBytes")]
    [InlineData("laterLoopSubBlockOfTwoBytes")]
    [InlineData("animextsSubBlockOfTwoBytes")]
    [InlineData("xmpOf257BytesBeforeItsFirstZero")]
    public async Task TryReadAsync_WhenADecoderReadsAGifExtensionDifferently_ReturnsNull(string extension)
    {
        byte[] content = extension switch
        {
            "emptyApplicationExtension" => ImageBytes.Concat([0x21, 0xFF, 0], GifCommentHidingADescriptor()),
            "graphicControlOfAnotherSize" => ImageBytes.Concat([0x21, 0xF9, 16, 0, 10, 0, 0, 0], GifHiddenDescriptor(), [0, 0]),
            "graphicControlWithAnotherSubBlock" => ImageBytes.Concat([0x21, 0xF9, 4, 0, 10, 0, 0, 11], GifHiddenDescriptor(), [0, 0]),
            "unknownLabel" => ImageBytes.Concat([0x21, 0x02, 11], GifHiddenDescriptor(), [0, 0]),
            "emptyApplicationData" => ImageBytes.Concat(GifApplicationBlock("NETSCAPE2.0"), [0], GifCommentHidingADescriptor()),
            "loopCountWithAnotherSubBlock" => ImageBytes.Concat(
                GifApplicationBlock("NETSCAPE2.0"),
                [3, 1, 0, 0, 11],
                GifHiddenDescriptor(),
                [0, 0]
            ),
            "xmpWithoutItsTrailer" => ImageBytes.Concat(
                GifApplicationBlock("XMP DataXMP"),
                ImageBytes.GifSubBlocks([.. Enumerable.Repeat((byte)'a', 300)]),
                [0x21, 0xFE, 11],
                GifHiddenDescriptor(),
                [0, 0]
            ),
            "emptyComment" => ImageBytes.Concat([0x21, 0xFE, 0], GifCommentHidingADescriptor()),
            "plainTextOfAnotherBlockSize" => ImageBytes.Concat([0x21, 0x01, 11], GifHiddenDescriptor(), [0, 0]),
            "graphicControlOfSmallerSubBlocks" => [0x21, 0xF9, 1, 0, 2, 10, 0, 0],
            "loopSubBlockOfOneByte" => ImageBytes.Concat(GifApplicationBlock("NETSCAPE2.0"), [1, 1, 12, 0, 0], GifHiddenDescriptor(), [0]),
            "loopSubBlockOfTwoBytes" => ImageBytes.Concat(GifApplicationBlock("NETSCAPE2.0"), [2, 1, 0, 11, 0], GifHiddenDescriptor(), [0]),
            "laterLoopSubBlockOfTwoBytes" => ImageBytes.Concat(
                GifApplicationBlock("NETSCAPE2.0"),
                [5, 2, 0, 0, 0, 0, 2, 1, 0, 11, 0],
                GifHiddenDescriptor(),
                [0]
            ),
            "animextsSubBlockOfTwoBytes" => ImageBytes.Concat(
                GifApplicationBlock("ANIMEXTS1.0"),
                [2, 1, 0, 11, 0],
                GifHiddenDescriptor(),
                [0]
            ),
            "xmpOf257BytesBeforeItsFirstZero" => ImageBytes.Concat(
                GifApplicationBlock("XMP DataXMP"),
                [254],
                Enumerable.Repeat((byte)'a', 254).ToArray(),
                [1, (byte)'a', 0],
                [0x21, 0xFE, 11],
                GifHiddenDescriptor(),
                [0, 0]
            ),
            _ => ImageBytes.Concat([0x21, 0xFF, 10], ImageBytes.Ascii("NETSCAPE2."), [3, 1, 0, 0, 0])
        };

        Assert.Null(await ReadAsync(ImageBytes.GifAnimation(100, 80, ImageBytes.GifFrame(0, 0, 100, 80), content)));
    }

    [Theory]
    [InlineData("loopCount")]
    [InlineData("xmp")]
    [InlineData("shortXmpChain")]
    [InlineData("xmpOf256BytesBeforeItsFirstZero")]
    [InlineData("loopBufferingBlock")]
    [InlineData("animextsLoopCount")]
    [InlineData("comment")]
    [InlineData("plainText")]
    [InlineData("otherApplication")]
    public async Task TryReadAsync_WhenTheGifHasAnExtensionThatEveryDecoderReadsAlike_ReturnsTheScreenSize(string extension)
    {
        byte[] xmp = ImageBytes.Ascii("<?xpacket begin='' id='W5M0MpCehiHzreSzNTczkc9d'?><x:xmpmeta xmlns:x='adobe:ns:meta/'/>");

        // The magic trailer of XMP data: 1, then 255 down to 0, before the block terminator.
        byte[] trailer = [1, .. Enumerable.Range(0, 256).Reverse().Select(value => (byte)value)];

        byte[] content = extension switch
        {
            "loopCount" => ImageBytes.Concat(GifApplicationBlock("NETSCAPE2.0"), [3, 1, 5, 0, 0]),
            "xmp" => ImageBytes.Concat(GifApplicationBlock("XMP DataXMP"), xmp, trailer, [0]),
            "shortXmpChain" => ImageBytes.Concat(GifApplicationBlock("XMP DataXMP"), ImageBytes.GifSubBlocks(xmp)),
            "xmpOf256BytesBeforeItsFirstZero" => ImageBytes.Concat(
                GifApplicationBlock("XMP DataXMP"),
                [255],
                Enumerable.Repeat((byte)'a', 255).ToArray(),
                [0]
            ),
            "loopBufferingBlock" => ImageBytes.Concat(GifApplicationBlock("NETSCAPE2.0"), [5, 2, 0, 0, 1, 0, 0]),
            "animextsLoopCount" => ImageBytes.Concat(GifApplicationBlock("ANIMEXTS1.0"), [3, 1, 0, 0, 0]),
            "comment" => ImageBytes.Concat([0x21, 0xFE], ImageBytes.GifSubBlocks(ImageBytes.Ascii("A comment"))),
            "plainText" => ImageBytes.Concat([0x21, 0x01, 12], new byte[12], ImageBytes.GifSubBlocks(ImageBytes.Ascii("Text"))),
            _ => ImageBytes.Concat(GifApplicationBlock("ICCRGBG1012"), ImageBytes.GifSubBlocks(new byte[600]))
        };

        Assert.Equal(Size(100, 80), await ReadAsync(ImageBytes.GifAnimation(100, 80, ImageBytes.GifFrame(0, 0, 100, 80), content)));
    }

    // ImageMagick stops at the sub-block that gives the last pixel of the 1 x 1 frame and reads the bytes after it as blocks: the
    // size byte 0x2C of the next sub-block starts an image descriptor whose frame is wider than, or outside, the screen.
    [Theory]
    [InlineData(0, 300)]
    [InlineData(500, 2)]
    public async Task TryReadAsync_WhenAGifFrameHidesInTheImageDataOfAnother_ReturnsNull(int left, int width)
    {
        byte[] hidden = ImageBytes.Concat(
            ImageBytes.LittleEndian16((ushort)left),
            ImageBytes.LittleEndian16(0),
            ImageBytes.LittleEndian16((ushort)width),
            ImageBytes.LittleEndian16(1),
            [0],
            ImageBytes.GifImageData(2, new byte[width])
        );

        byte[] subBlock = ImageBytes.Concat([0x2C], hidden, new byte[0x2C - hidden.Length]);
        byte[] imageData = ImageBytes.Concat([2, 2, 0x44, 0x01], subBlock, [0]);

        Assert.Null(await ReadAsync(ImageBytes.GifAnimation(100, 100, ImageBytes.GifFrame(0, 0, 1, 1, imageData))));
    }

    // The 1 x 1 frame ends in its first sub-block; a decoder skips the bytes of the next one unless they start a block.
    [Theory]
    [InlineData(0x07, true)]
    [InlineData(0x3B, true)]
    [InlineData(0x2C, false)]
    [InlineData(0x21, false)]
    public async Task TryReadAsync_WhenSubBlocksFollowTheLastPixel_ChecksThemForBlockIntroducers(byte value, bool hasDimensions)
    {
        byte[] imageData = [2, 2, 0x44, 0x01, 3, 1, value, 3, 0];

        byte[] content = ImageBytes.GifAnimation(100, 100, ImageBytes.GifFrame(0, 0, 1, 1, imageData));

        Assert.Equal(hasDimensions ? Size(100, 100) : null, await ReadAsync(content));
    }

    [Theory]
    [InlineData("endCodeBeforeTheLastPixel")]
    [InlineData("dataEndsBeforeTheLastPixel")]
    [InlineData("codePastTheTable")]
    [InlineData("firstCodeIsNoPixel")]
    public async Task TryReadAsync_WhenTheGifImageDataIsMalformed_ReturnsNull(string imageData)
    {
        byte[] data = imageData switch
        {
            "endCodeBeforeTheLastPixel" => ImageBytes.GifImageData(2, new byte[50]),
            "dataEndsBeforeTheLastPixel" => [2, 1, 0x04, 0],
            "codePastTheTable" => [2, 2, 0xC4, 0x01, 0],
            _ => [2, 1, 0x34, 0]
        };

        Assert.Null(await ReadAsync(ImageBytes.GifAnimation(100, 100, ImageBytes.GifFrame(0, 0, 10, 10, data))));
    }

    // The second code, 7, lies past table slot 6; read as the next table entry, it would stand for the last 2 of the 3 pixels.
    [Fact]
    public async Task TryReadAsync_WhenAGifCodePastTheTableEndsTheFrame_ReturnsNull()
    {
        var writer = new GifCodeWriter(2);

        writer.WriteClear();
        writer.Write(0);
        writer.Write(7);

        byte[] data = ImageBytes.Concat([2], ImageBytes.GifSubBlocks(writer.ToArray()));

        Assert.Null(await ReadAsync(ImageBytes.GifAnimation(100, 100, ImageBytes.GifFrame(0, 0, 3, 1, data))));
    }

    // Codes widen up to 12 bits, which at size 11 the first codes already have. Below 2 decoders differ, so the GIF fails. At size
    // 0, zero bits are codes for pixel value 0, widening as the table grows.
    [Theory]
    [InlineData(11, true)]
    [InlineData(1, false)]
    [InlineData(0, false)]
    public async Task TryReadAsync_WhenTheGifMinimumCodeSizeIsAtTheLimits_AcceptsOnlyTwoToEleven(byte minimumCodeSize, bool hasDimensions)
    {
        var pixels = new byte[400];

        new Random(2).NextBytes(pixels);

        byte[] imageData = minimumCodeSize is 0
            ? ImageBytes.Concat([0], ImageBytes.GifSubBlocks(new byte[600]))
            : ImageBytes.GifImageData(minimumCodeSize, [.. pixels.Select(pixel => (byte)(pixel % (1 << minimumCodeSize)))]);

        byte[] frame = ImageBytes.GifFrame(0, 0, 20, 20, imageData);

        Assert.Equal(hasDimensions ? Size(20, 20) : null, await ReadAsync(ImageBytes.GifAnimation(20, 20, frame)));
    }

    // At size 12 the first code is 13 bits wide; 16 bits of data hold it, so only the size check rejects the 1 x 1 frame.
    [Fact]
    public async Task TryReadAsync_WhenTheGifMinimumCodeSizeIs12_ReturnsNull()
    {
        Assert.Null(await ReadAsync(ImageBytes.GifAnimation(100, 100, ImageBytes.GifFrame(0, 0, 1, 1, [12, 2, 0, 0, 0]))));
    }

    // A deferred clear code: after the table is full the encoder writes no clear code and goes on with 12-bit codes, which the
    // decoder reads without adding entries.
    [Fact]
    public async Task TryReadAsync_WhenTheGifCodeTableStaysFull_ReadsTheCodesAfterIt()
    {
        var pixels = new byte[256 * 64];

        new Random(3).NextBytes(pixels);

        byte[] frame = ImageBytes.GifFrame(0, 0, 256, 64, ImageBytes.GifImageData(8, pixels, isClearDeferred: true));

        Assert.Equal(Size(256, 64), await ReadAsync(ImageBytes.GifAnimation(256, 64, frame)));
    }

    // Random pixels at 8 bits fill the code table, so the codes widen to 12 bits and clear codes start new tables; sub-blocks of
    // 1 byte split every code across sub-blocks.
    [Theory]
    [InlineData(8, 255, false)]
    [InlineData(8, 1, false)]
    [InlineData(2, 1, false)]
    [InlineData(2, 255, true)]
    public async Task TryReadAsync_WhenTheGifImageDataIsValid_ReturnsTheScreenSize(
        byte minimumCodeSize,
        int subBlockSize,
        bool isInterlaced
    )
    {
        var random = new Random(1);
        var pixels = new byte[128 * 128];

        random.NextBytes(pixels);

        if (minimumCodeSize is 2)
        {
            pixels = [.. pixels.Select(pixel => (byte)(pixel & 0x03))];
        }

        byte[] frame = ImageBytes.GifFrame(0, 0, 128, 128, ImageBytes.GifImageData(minimumCodeSize, pixels, subBlockSize));

        if (isInterlaced)
        {
            frame[17] |= 0x40;
        }

        Assert.Equal(Size(128, 128), await ReadAsync(ImageBytes.GifAnimation(128, 128, frame, frame)));
    }

    // A 16 x 16 GIF of random colors that GDI+ encoded.
    [Fact]
    public async Task TryReadAsync_WhenTheGifComesFromAnotherEncoder_ReturnsItsSize()
    {
        byte[] content = Convert.FromBase64String(
            "R0lGODlhEAAQAPcAAAAAAAAAMwAAZgAAmQAAzAAA/wArAAArMwArZgArmQArzAAr/wBVAABVMwBVZgBVmQBVzABV/wCAAACAMwCAZgCAmQCAzACA"
            + "/wCqAACqMwCqZgCqmQCqzACq/wDVAADVMwDVZgDVmQDVzADV/wD/AAD/MwD/ZgD/mQD/zAD//zMAADMAMzMAZjMAmTMAzDMA/zMrADMrMzMrZjMr"
            + "mTMrzDMr/zNVADNVMzNVZjNVmTNVzDNV/zOAADOAMzOAZjOAmTOAzDOA/zOqADOqMzOqZjOqmTOqzDOq/zPVADPVMzPVZjPVmTPVzDPV/zP/ADP/"
            + "MzP/ZjP/mTP/zDP//2YAAGYAM2YAZmYAmWYAzGYA/2YrAGYrM2YrZmYrmWYrzGYr/2ZVAGZVM2ZVZmZVmWZVzGZV/2aAAGaAM2aAZmaAmWaAzGaA"
            + "/2aqAGaqM2aqZmaqmWaqzGaq/2bVAGbVM2bVZmbVmWbVzGbV/2b/AGb/M2b/Zmb/mWb/zGb//5kAAJkAM5kAZpkAmZkAzJkA/5krAJkrM5krZpkr"
            + "mZkrzJkr/5lVAJlVM5lVZplVmZlVzJlV/5mAAJmAM5mAZpmAmZmAzJmA/5mqAJmqM5mqZpmqmZmqzJmq/5nVAJnVM5nVZpnVmZnVzJnV/5n/AJn/"
            + "M5n/Zpn/mZn/zJn//8wAAMwAM8wAZswAmcwAzMwA/8wrAMwrM8wrZswrmcwrzMwr/8xVAMxVM8xVZsxVmcxVzMxV/8yAAMyAM8yAZsyAmcyAzMyA"
            + "/8yqAMyqM8yqZsyqmcyqzMyq/8zVAMzVM8zVZszVmczVzMzV/8z/AMz/M8z/Zsz/mcz/zMz///8AAP8AM/8AZv8Amf8AzP8A//8rAP8rM/8rZv8r"
            + "mf8rzP8r//9VAP9VM/9VZv9Vmf9VzP9V//+AAP+AM/+AZv+Amf+AzP+A//+qAP+qM/+qZv+qmf+qzP+q///VAP/VM//VZv/Vmf/VzP/V////AP//"
            + "M///Zv//mf//zP///wAAAAAAAAAAAAAAACH5BAEAAPwALAAAAAAQABAAAAj/AOu8miLvkI5ZL6Q0uNNDwrAtmyC440LjiJlGQ4AQWLXj3AkuRVCA"
            + "CiRAj5A7W3gQmzXBh7sVmHINEeRMUYJCr1A4aZQAEztwbb6o4vWJDKcV51DpOpPDC6Bk3eYEWMSoFowEpaYBmVao1hZKY1h5g1DhhYla0M7FCdFu"
            + "R54ymwwRG4KOGppRrLr0clfKUiNl67I0y1StwYsrRILYSkOqBjFPKyww+NWo2YUGVnwBicTOwBMF5Wh949BGy7BPgBg18UIKDCg4u1RwgfKpyhsu"
            + "cgJ4eEarUxcmjWLtwUHqRRQHYRhdOleAjpht2OYNOcatBjgmTgAZ0jFMU6QtGQa8JIH2oAWNTDcciFmRR9IZIWPa0aDlSk2aNg7UvHGUohEII2sE"
            + "BAA7"
        );

        Assert.Equal(Size(16, 16), await ReadAsync(content));
    }

    // libnsgif replaces these screens with 1 x 1 and grows that to the first frame's offset plus size, so libvips decodes the
    // GIF at that extent; the largest size stays the screen.
    [Theory]
    [InlineData(3000, 3000, 2, 3, 10, 10, 12, 13)]
    [InlineData(640, 480, 0, 0, 20, 10, 20, 10)]
    [InlineData(640, 512, 0, 0, 20, 10, 20, 10)]
    [InlineData(800, 600, 3, 4, 10, 10, 13, 14)]
    [InlineData(1024, 768, 0, 0, 30, 20, 30, 20)]
    [InlineData(1280, 1024, 0, 6, 10, 10, 10, 16)]
    [InlineData(1600, 1200, 5, 0, 10, 10, 15, 10)]
    [InlineData(801, 600, 0, 0, 10, 10, 801, 600)]
    [InlineData(100, 2049, 0, 0, 100, 40, 100, 40)]
    [InlineData(2048, 2048, 0, 0, 10, 10, 2048, 2048)]
    [InlineData(640, 481, 0, 0, 10, 10, 640, 481)]
    public async Task TryReadAsync_WhenLibnsgifReplacesTheGifScreen_CountsTheFirstFrameInTheSmallestSize(
        int screenWidth,
        int screenHeight,
        int left,
        int top,
        int width,
        int height,
        int smallestWidth,
        int smallestHeight
    )
    {
        byte[] firstFrame = ImageBytes.GifFrame(left, top, width, height);
        byte[] content = ImageBytes.GifAnimation(screenWidth, screenHeight, firstFrame, ImageBytes.GifFrame(0, 0, 30, 30));

        var expected = new ImageDimensionRange(smallestWidth, smallestHeight, screenWidth, screenHeight);

        Assert.Equal(expected, await ReadAsync(content));
    }

    [Theory]
    [MemberData(nameof(FrameMarkers))]
    public async Task TryReadAsync_WhenTheJpegHasAStartOfFrameMarker_ReturnsItsDimensions(byte marker)
    {
        Assert.Equal(Size(640, 480), await ReadAsync(ImageBytes.Jpeg(640, 480, marker)));
    }

    [Theory]
    [InlineData(0xDB)]
    [InlineData(0xDD)]
    [InlineData(0xE0)]
    [InlineData(0xE1)]
    [InlineData(0xEF)]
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

    [Theory]
    [InlineData("emptyArithmeticTables")]
    [InlineData("arithmeticTables")]
    [InlineData("emptyHuffmanTables")]
    [InlineData("huffmanTable")]
    [InlineData("huffmanTables")]
    [InlineData("huffmanTableOf256Codes")]
    public async Task TryReadAsync_WhenJpegTablesFillTheirSegment_SkipsIt(string tables)
    {
        byte[] segment = tables switch
        {
            "emptyArithmeticTables" => ImageBytes.JpegSegment(0xCC, []),
            "arithmeticTables" => ImageBytes.JpegSegment(0xCC, [0x00, 0x10, 0x10, 0x05]),
            "emptyHuffmanTables" => ImageBytes.JpegSegment(0xC4, []),
            "huffmanTable" => ImageBytes.JpegSegment(0xC4, HuffmanTable(0x00, 12)),
            "huffmanTables" => ImageBytes.JpegSegment(0xC4, ImageBytes.Concat(HuffmanTable(0x03, 12), HuffmanTable(0x13, 162))),
            _ => ImageBytes.JpegSegment(0xC4, HuffmanTable(0x11, 256))
        };

        byte[] content = ImageBytes.Concat([0xFF, 0xD8], segment, ImageBytes.Jpeg(7, 5)[2..]);

        Assert.Equal(Size(7, 5), await ReadAsync(content));
    }

    // ImageSharp reads arithmetic tables in pairs of bytes, so it reads the comment marker as the second byte of a pair and finds
    // the 2000 x 2000 frame header inside the comment.
    [Fact]
    public async Task TryReadAsync_WhenAJpegDacSegmentHasAnOddLength_ReturnsNull()
    {
        byte[] content = ImageBytes.Concat(
            [0xFF, 0xD8, 0xFF, 0xCC, 0x00, 0x03, 0x11],
            ImageBytes.JpegSegment(0xFE, ImageBytes.Jpeg(2000, 2000)[2..^2]),
            ImageBytes.Jpeg(16, 16)[2..]
        );

        Assert.Null(await ReadAsync(content));
    }

    // ImageSharp reads the 100 codes of the second table past the segment end, which takes the comment header and 96 filler
    // bytes, so it finds the 2000 x 2000 frame header inside the comment.
    [Fact]
    public async Task TryReadAsync_WhenAJpegHuffmanTableRunsPastItsSegment_ReturnsNull()
    {
        byte[] tables = ImageBytes.Concat(HuffmanTable(0x00, 100), HuffmanTable(0x01, 100)[..17]);
        byte[] comment = ImageBytes.Concat(new byte[96], ImageBytes.Jpeg(2000, 2000)[2..^2]);
        byte[] content = ImageBytes.Concat(
            [0xFF, 0xD8],
            ImageBytes.JpegSegment(0xC4, tables),
            ImageBytes.JpegSegment(0xFE, comment),
            ImageBytes.Jpeg(16, 16)[2..]
        );

        Assert.Equal(134, tables.Length);
        Assert.Null(await ReadAsync(content));
    }

    [Theory]
    [InlineData("tableClass")]
    [InlineData("tableId")]
    [InlineData("codeCount")]
    [InlineData("shortTableHeader")]
    [InlineData("bytesAfterTheTables")]
    public async Task TryReadAsync_WhenAJpegHuffmanTableIsMalformed_ReturnsNull(string table)
    {
        byte[] tables = table switch
        {
            "tableClass" => HuffmanTable(0x20, 12),
            "tableId" => HuffmanTable(0x04, 12),
            "codeCount" => HuffmanTable(0x00, 257),
            "shortTableHeader" => HuffmanTable(0x00, 0)[..16],
            _ => ImageBytes.Concat(HuffmanTable(0x00, 12), [0])
        };

        byte[] content = ImageBytes.Concat([0xFF, 0xD8], ImageBytes.JpegSegment(0xC4, tables), ImageBytes.Jpeg(7, 5)[2..]);

        Assert.Null(await ReadAsync(content));
    }

    // A decoder stops at or reads image data after any other marker, so the frame header behind it must not count.
    [Theory]
    [InlineData(0x00)]
    [InlineData(0x02)]
    [InlineData(0xBF)]
    [InlineData(0xC8)]
    [InlineData(0xD8)]
    [InlineData(0xDC)]
    [InlineData(0xDE)]
    [InlineData(0xDF)]
    [InlineData(0xF0)]
    [InlineData(0xFD)]
    public async Task TryReadAsync_WhenAnotherJpegMarkerPrecedesTheFrameHeader_ReturnsNull(byte marker)
    {
        byte[] content = ImageBytes.Concat([0xFF, 0xD8], ImageBytes.JpegSegment(marker, [0, 0, 0, 0]), ImageBytes.Jpeg(7, 5)[2..]);

        Assert.Null(await ReadAsync(content));
    }

    // FF 00 is a stuffed byte, not a segment: skipping it by a length hid the 1500 x 1500 frame a decoder reads behind it.
    [Fact]
    public async Task TryReadAsync_WhenAStuffedJpegByteHidesAFrameHeader_ReturnsNull()
    {
        byte[] hiddenFrame = ImageBytes.Jpeg(1500, 1500)[2..^2];
        byte[] content = ImageBytes.Concat(
            [0xFF, 0xD8, 0xFF, 0x00],
            ImageBytes.BigEndian16((ushort)(hiddenFrame.Length + 2)),
            hiddenFrame,
            ImageBytes.Jpeg(64, 64)[2..]
        );

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenJpegMarkersHaveFillBytesAndRestartMarkers_SkipsThem()
    {
        byte[] content = ImageBytes.Concat([0xFF, 0xD8, 0xFF, 0xD0, 0xFF, 0xD7, 0xFF, 0xFF, 0xFF], ImageBytes.Jpeg(7, 5)[3..]);

        Assert.Equal(Size(7, 5), await ReadAsync(content));
    }

    // ImageSharp reads a segment length after TEM, so it takes the comment segment's length bytes for the next marker and finds
    // the 2000 x 2000 frame header inside the comment.
    [Fact]
    public async Task TryReadAsync_WhenATemMarkerComesBeforeTheFrame_ReturnsNull()
    {
        byte[] hidden = ImageBytes.Jpeg(2000, 2000)[2..^2];
        byte[] comment = ImageBytes.Concat(hidden, new byte[65_533 - hidden.Length]);
        byte[] content = ImageBytes.Concat([0xFF, 0xD8, 0xFF, 0x01], ImageBytes.JpegSegment(0xFE, comment), ImageBytes.Jpeg(16, 16)[2..]);

        Assert.Null(await ReadAsync(content));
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
        byte[] content = ImageBytes.WebP(ImageBytes.Vp8X(7, 5), ImageBytes.WebPChunk("ICCP", [1, 2, 3]), ImageBytes.Vp8L(7, 5));

        Assert.Equal(Size(7, 5), await ReadAsync(content));
    }

    // Only an animation can use the full 24-bit canvas, as a still image's 14-bit image chunk must match it.
    // ImageSharp reads top-level chunks to the end of the file and decodes the last image chunk, so a still image may have
    // only one, an animation none, also after the RIFF container ends.
    [Theory]
    [InlineData("canvas", 3000, false)]
    [InlineData("canvas", 1, false)]
    [InlineData("simple", 3000, false)]
    [InlineData("animation", 3000, false)]
    [InlineData("afterTheContainer", 3000, false)]
    [InlineData("exif", 1, true)]
    public async Task TryReadAsync_WhenAWebPHasASecondTopLevelImageChunk_ReturnsNull(string layout, int side, bool hasDimensions)
    {
        byte[] secondImage = ImageBytes.Vp8L(side, side);

        byte[] content = layout switch
        {
            "canvas" => ImageBytes.WebP(ImageBytes.Vp8X(10, 10), ImageBytes.Vp8L(10, 10), secondImage),
            "simple" => ImageBytes.WebP(ImageBytes.Vp8L(10, 10), secondImage),
            "animation" => ImageBytes.WebPAnimation(10, 10, secondImage, ImageBytes.Anmf(0, 0, 10, 10, ImageBytes.Vp8L(10, 10))),
            "afterTheContainer" => ImageBytes.Concat(ImageBytes.WebPExtended(10, 10), secondImage),
            _ => ImageBytes.WebP(ImageBytes.Vp8X(10, 10), ImageBytes.Vp8L(10, 10), ImageBytes.WebPChunk("EXIF", [1, 2, 3]))
        };

        Assert.Equal(hasDimensions ? Size(10, 10) : null, await ReadAsync(content));
    }

    // The second image chunk lies past the first 1 MiB, behind a large EXIF chunk, so its header is read by seeking.
    [Theory]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    public async Task TryReadAsync_WhenAWebPChunkHeaderLiesPastTheFirstMebibyte_SeeksToIt(
        bool isSeekable,
        bool hasSecondImage,
        bool hasDimensions
    )
    {
        byte[] content = ImageBytes.WebP(
            ImageBytes.Vp8X(10, 10),
            ImageBytes.Vp8L(10, 10),
            ImageBytes.WebPChunk("EXIF", new byte[_mebibyte]),
            hasSecondImage ? ImageBytes.Vp8L(3000, 3000) : ImageBytes.WebPChunk("XMP ", [1, 2])
        );

        IFormFile file = isSeekable ? FileUpload.Create(content) : new NonSeekableFormFile(content);

        ImageDimensionRange? dimensions = await ImageDimensionsReader.TryReadAsync(file, TestContext.Current.CancellationToken);

        Assert.Equal(hasDimensions ? Size(10, 10) : null, dimensions);
    }

    [Theory]
    [InlineData(1024, true)]
    [InlineData(1025, false)]
    public async Task TryReadAsync_WhenAWebPHasManyChunks_ReadsAtMost1024(int chunkCount, bool hasDimensions)
    {
        byte[][] metadata = [.. Enumerable.Repeat(ImageBytes.WebPChunk("XMP ", []), chunkCount - 2)];
        byte[] content = ImageBytes.WebP([ImageBytes.Vp8X(10, 10), ImageBytes.Vp8L(10, 10), .. metadata]);

        Assert.Equal(hasDimensions ? Size(10, 10) : null, await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenAWebPChunkRunsPastTheEndOfTheFile_ReturnsNull()
    {
        byte[] content = ImageBytes.Concat(ImageBytes.WebPExtended(10, 10), ImageBytes.Ascii("EXIF"), ImageBytes.LittleEndian32(100), [1]);

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheLastWebPChunkOmitsItsPadByte_ReturnsItsSize()
    {
        byte[] content = ImageBytes.WebP(ImageBytes.Vp8X(10, 10), ImageBytes.Vp8L(10, 10), ImageBytes.WebPChunk("EXIF", [1, 2, 3]))[..^1];

        Assert.Equal(Size(10, 10), await ReadAsync(content));
    }

    // Files as libwebp writes them: lossy and lossless still images, a canvas with alpha, ICC, EXIF and XMP chunks, and an
    // animation.
    [Theory]
    [InlineData("lossy")]
    [InlineData("lossless")]
    [InlineData("extended")]
    [InlineData("animation")]
    public async Task TryReadAsync_WhenTheWebPIsLaidOutAsLibwebpWritesIt_ReturnsItsSize(string layout)
    {
        byte[] content = layout switch
        {
            "lossy" => ImageBytes.WebPLossy(16, 16),
            "lossless" => ImageBytes.WebPLossless(16, 16),
            "extended" => ImageBytes.WebP(
                ImageBytes.Vp8X(16, 16, 0x3C),
                ImageBytes.WebPChunk("ICCP", [1, 2, 3]),
                ImageBytes.WebPChunk("ALPH", [0, 1, 2, 3]),
                ImageBytes.Vp8(16, 16),
                ImageBytes.WebPChunk("EXIF", [1, 2, 3, 4, 5]),
                ImageBytes.WebPChunk("XMP ", [1])
            ),
            _ => ImageBytes.WebP(
                ImageBytes.Vp8X(16, 16, 0x22),
                ImageBytes.WebPChunk("ICCP", [1, 2]),
                ImageBytes.WebPChunk("ANIM", new byte[6]),
                ImageBytes.Anmf(0, 0, 16, 16, ImageBytes.WebPChunk("ALPH", [0, 1, 2]), ImageBytes.Vp8(16, 16)),
                ImageBytes.Anmf(2, 2, 8, 8, ImageBytes.Vp8L(8, 8)),
                ImageBytes.WebPChunk("EXIF", [1, 2])
            )
        };

        Assert.Equal(Size(16, 16), await ReadAsync(content));
    }

    // ImageSharp reads the EXIF or XMP chunk before the ANIM chunk, and the frames after it.
    [Theory]
    [InlineData("EXIF")]
    [InlineData("XMP ")]
    public async Task TryReadAsync_WhenAWebPAnimationHasMetadataBeforeItsAnimationChunk_ReturnsItsSize(string chunkType)
    {
        byte[] content = ImageBytes.WebP(
            ImageBytes.Vp8X(16, 16, 0x02),
            ImageBytes.WebPChunk(chunkType, [1, 2, 3]),
            ImageBytes.WebPChunk("ANIM", new byte[6]),
            ImageBytes.Anmf(0, 0, 16, 16, ImageBytes.Vp8L(16, 16))
        );

        Assert.Equal(Size(16, 16), await ReadAsync(content));
    }

    // The frame's image chunk ends at the end of the first 1 MiB, but the ANMF chunk holds a 3000 x 3000 VP8L chunk after it.
    [Fact]
    public async Task TryReadAsync_WhenAWebPFrameRunsPastTheFirstMebibyte_ReturnsNull()
    {
        byte[] frame = ImageBytes.Anmf(0, 0, 16, 16, ImageBytes.Vp8L(16, 16), ImageBytes.Vp8L(3000, 3000));
        byte[] metadata = ImageBytes.WebPChunk("EXIF", new byte[_mebibyte - 90]);
        byte[] content = ImageBytes.WebP(ImageBytes.Vp8X(16, 16, 0x02), ImageBytes.WebPChunk("ANIM", new byte[6]), metadata, frame);

        Assert.Equal(_mebibyte, content.Length - frame.Length + 8 + 16 + 14);
        Assert.Null(await ReadAsync(content));
    }

    // ImageSharp reads 10 bytes of a VP8X chunk and the next chunk header after them, here a 3000 x 3000 VP8L chunk.
    [Fact]
    public async Task TryReadAsync_WhenTheVp8XChunkIsLongerThan10Bytes_ReturnsNull()
    {
        byte[] canvas = ImageBytes.WebPChunk("VP8X", ImageBytes.Concat(ImageBytes.Vp8X(16, 16)[8..], ImageBytes.Vp8L(3000, 3000)));
        byte[] content = ImageBytes.WebP(canvas, ImageBytes.Vp8L(16, 16));

        Assert.Null(await ReadAsync(content));
    }

    // ImageSharp skips no pad byte after a VP8 chunk, so with an odd size it reads the next chunk header one byte early; libwebp
    // writes VP8 chunks of even size.
    [Theory]
    [InlineData("followedByAChunk", false)]
    [InlineData("followedByItsPadByte", false)]
    [InlineData("endsTheFile", true)]
    public async Task TryReadAsync_WhenAVp8ChunkHasAnOddSize_FailsWhenBytesFollowIt(string layout, bool hasDimensions)
    {
        byte[] oddChunk = ImageBytes.WebPChunk("VP8 ", ImageBytes.Concat(ImageBytes.Vp8(16, 16)[8..], [0]));

        byte[] content = layout switch
        {
            "followedByAChunk" => ImageBytes.WebP(ImageBytes.Vp8X(16, 16), oddChunk, ImageBytes.WebPChunk("EXIF", [1, 2])),
            "followedByItsPadByte" => ImageBytes.WebP(oddChunk),
            _ => ImageBytes.WebP(oddChunk)[..^1]
        };

        Assert.Equal(hasDimensions ? Size(16, 16) : null, await ReadAsync(content));
    }

    // ImageSharp decodes the frames of a still image that has an ANIM chunk.
    [Theory]
    [InlineData("ANIM")]
    [InlineData("ANMF")]
    public async Task TryReadAsync_WhenAWebPStillImageHasAnAnimationChunk_ReturnsNull(string chunkType)
    {
        byte[] chunk = chunkType is "ANIM"
            ? ImageBytes.WebPChunk("ANIM", new byte[6])
            : ImageBytes.Anmf(0, 0, 16, 16, ImageBytes.Vp8L(16, 16));

        byte[] frame = ImageBytes.Anmf(0, 0, 16, 16, ImageBytes.Vp8L(16, 16));
        byte[] content = ImageBytes.WebP(ImageBytes.Vp8X(16, 16), ImageBytes.Vp8L(16, 16), chunk, frame);

        Assert.Null(await ReadAsync(content));
    }

    // ImageSharp's frame loop skips no chunk but ANMF, EXIF and XMP, reads 6 bytes of ANIM, and reads the bytes after a frame's
    // image chunk as the next chunk.
    [Theory]
    [InlineData("unknownChunk")]
    [InlineData("iccAfterTheAnimationChunk")]
    [InlineData("secondAnimationChunk")]
    [InlineData("longAnimationChunk")]
    [InlineData("noAnimationChunk")]
    [InlineData("bytesAfterTheFrameImage")]
    [InlineData("oddLossyFrame")]
    [InlineData("twoAlphaChunks")]
    public async Task TryReadAsync_WhenAWebPAnimationHasAChunkImageSharpReadsDifferently_ReturnsNull(string layout)
    {
        byte[] frame = ImageBytes.Anmf(0, 0, 16, 16, ImageBytes.Vp8L(16, 16));
        byte[] animation = ImageBytes.WebPChunk("ANIM", new byte[6]);
        byte[] oddLossy = ImageBytes.WebPChunk("VP8 ", [.. ImageBytes.Vp8(16, 16)[8..], 0]);
        byte[] alpha = ImageBytes.WebPChunk("ALPH", [0]);

        byte[][] chunks = layout switch
        {
            "unknownChunk" => [animation, ImageBytes.WebPChunk("ABCD", [1, 2]), frame],
            "iccAfterTheAnimationChunk" => [animation, ImageBytes.WebPChunk("ICCP", [1, 2]), frame],
            "secondAnimationChunk" => [animation, animation, frame],
            "longAnimationChunk" => [ImageBytes.WebPChunk("ANIM", new byte[8]), frame],
            "noAnimationChunk" => [frame],
            "bytesAfterTheFrameImage" => [animation, ImageBytes.Anmf(0, 0, 16, 16, ImageBytes.Vp8L(16, 16), [1, 2])],
            "oddLossyFrame" => [animation, ImageBytes.Anmf(0, 0, 16, 16, oddLossy)],
            _ => [animation, ImageBytes.Anmf(0, 0, 16, 16, alpha, alpha, ImageBytes.Vp8(16, 16))]
        };

        Assert.Null(await ReadAsync(ImageBytes.WebP([ImageBytes.Vp8X(16, 16, 0x02), .. chunks])));
    }

    // The declared length ends with the RIFF container, but the stream holds a second image chunk after it.
    [Fact]
    public async Task TryReadAsync_WhenTheWebPUploadLengthDiffersFromItsStream_ReturnsNull()
    {
        byte[] still = ImageBytes.WebPExtended(16, 16);
        byte[] content = ImageBytes.Concat(still, ImageBytes.Vp8L(3000, 3000));

        var file = new SeekableFormFile(content, still.Length);

        Assert.Null(await ImageDimensionsReader.TryReadAsync(file, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheWebPAnimationCanvasIsAtItsMaximum_Returns24BitDimensions()
    {
        byte[] content = ImageBytes.WebPAnimation(16_777_216, 1, ImageBytes.Anmf(0, 0, 1, 1, ImageBytes.Vp8L(1, 1)));

        Assert.Equal(Size(16_777_216, 1), await ReadAsync(content));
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
        byte[] content = ImageBytes.WebP(ImageBytes.Vp8X(7, 5), ImageBytes.WebPChunk("EXIF", new byte[_mebibyte]), ImageBytes.Vp8L(7, 5));

        Assert.Null(await ReadAsync(content));
    }

    // A decoder reads a RIFF whose first chunk is not VP8, VP8L or VP8X as a raw bitstream, so the chunks after it do not count.
    [Theory]
    [InlineData("ICCP")]
    [InlineData("ALPH")]
    [InlineData("EXIF")]
    [InlineData("VP8x")]
    public async Task TryReadAsync_WhenTheFirstWebPChunkIsNotAnImageOrCanvasChunk_ReturnsNull(string chunkType)
    {
        byte[] content = ImageBytes.WebP(ImageBytes.WebPChunk(chunkType, [1, 2, 3, 4]), ImageBytes.Vp8X(7, 5), ImageBytes.Vp8L(7, 5));

        Assert.Null(await ReadAsync(content));
    }

    [Theory]
    [InlineData("lossless", 7, 5, true)]
    [InlineData("lossless", 70, 50, false)]
    [InlineData("lossy", 7, 5, true)]
    [InlineData("lossy", 7, 6, false)]
    [InlineData("none", 7, 5, false)]
    public async Task TryReadAsync_WhenAWebPStillImageHasACanvas_RequiresItsImageChunkToMatchIt(
        string image,
        int width,
        int height,
        bool hasDimensions
    )
    {
        byte[] imageChunk = image switch
        {
            "lossless" => ImageBytes.Vp8L(width, height),
            "lossy" => ImageBytes.Concat(ImageBytes.WebPChunk("ALPH", [0, 1, 2]), ImageBytes.Vp8(width, height)),
            _ => ImageBytes.WebPChunk("EXIF", [1, 2])
        };

        Assert.Equal(hasDimensions ? Size(7, 5) : null, await ReadAsync(ImageBytes.WebP(ImageBytes.Vp8X(7, 5), imageChunk)));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheWebPAnimationFramesLieInsideTheCanvas_ReturnsTheCanvas()
    {
        byte[] content = ImageBytes.WebPAnimation(
            100,
            80,
            ImageBytes.Anmf(0, 0, 100, 80, ImageBytes.Vp8L(100, 80)),
            ImageBytes.Anmf(10, 5, 80, 70, ImageBytes.WebPChunk("ALPH", [0, 1]), ImageBytes.Vp8(80, 70)),
            ImageBytes.WebPChunk("EXIF", [1, 2, 3])
        );

        Assert.Equal(Size(100, 80), await ReadAsync(content));
    }

    // The frame offsets are stored halved, so an offset of 11 places the frame at x = 22.
    [Theory]
    [InlineData(11, 0, 80, 80)]
    [InlineData(0, 1, 100, 79)]
    [InlineData(0, 0, 101, 80)]
    [InlineData(0, 0, 100, 81)]
    public async Task TryReadAsync_WhenAWebPAnimationFrameLeavesTheCanvas_ReturnsNull(int halfLeft, int halfTop, int width, int height)
    {
        byte[] content = ImageBytes.WebPAnimation(
            100,
            80,
            ImageBytes.Anmf(0, 0, 100, 80, ImageBytes.Vp8L(100, 80)),
            ImageBytes.Anmf(halfLeft, halfTop, width, height, ImageBytes.Vp8L(width, height))
        );

        Assert.Null(await ReadAsync(content));
    }

    [Theory]
    [InlineData("mismatch")]
    [InlineData("noImage")]
    [InlineData("noFrame")]
    [InlineData("shortFrame")]
    [InlineData("truncated")]
    [InlineData("pastTheReadLimit")]
    public async Task TryReadAsync_WhenAWebPAnimationCannotBeRead_ReturnsNull(string animation)
    {
        byte[] frame = ImageBytes.Anmf(0, 0, 100, 80, ImageBytes.Vp8L(100, 80));

        byte[] content = animation switch
        {
            "mismatch" => ImageBytes.WebPAnimation(100, 80, ImageBytes.Anmf(0, 0, 10, 8, ImageBytes.Vp8L(100, 80))),
            "noImage" => ImageBytes.WebPAnimation(100, 80, ImageBytes.Anmf(0, 0, 100, 80, ImageBytes.WebPChunk("ALPH", [0]))),
            "noFrame" => ImageBytes.WebPAnimation(100, 80),
            "shortFrame" => ImageBytes.WebPAnimation(100, 80, ImageBytes.WebPChunk("ANMF", new byte[12])),
            "truncated" => ImageBytes.WebPAnimation(100, 80, frame, frame)[..^4],
            _ => ImageBytes.WebPAnimation(100, 80, frame, ImageBytes.WebPChunk("EXIF", new byte[_mebibyte]), frame)
        };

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

    [Theory]
    [InlineData(16u, true)]
    [InlineData(40u, true)]
    [InlineData(52u, true)]
    [InlineData(56u, true)]
    [InlineData(64u, true)]
    [InlineData(108u, true)]
    [InlineData(124u, true)]
    [InlineData(20u, false)]
    [InlineData(41u, false)]
    [InlineData(200u, false)]
    [InlineData(0x2073726Eu, false)]
    public async Task TryReadAsync_WhenTheBmpHeaderHasASize_ReadsOnlyKnownHeaders(uint headerSize, bool hasDimensions)
    {
        byte[] content = ImageBytes.Bmp(7, 5);

        ImageBytes.LittleEndian32(headerSize).CopyTo(content, 14);

        Assert.Equal(hasDimensions ? Size(7, 5) : null, await ReadAsync(content));
    }

    [Theory]
    [InlineData(4u, false)]
    [InlineData(5u, false)]
    [InlineData(0u, true)]
    [InlineData(3u, true)]
    public async Task TryReadAsync_WhenTheBmpEmbedsAJpegOrPng_ReturnsNull(uint compression, bool hasDimensions)
    {
        byte[] content = ImageBytes.Bmp(7, 5);

        ImageBytes.LittleEndian32(compression).CopyTo(content, 30);

        Assert.Equal(hasDimensions ? Size(7, 5) : null, await ReadAsync(content));
    }

    // A decoder reads two bytes after the pixel data and decodes another bitmap while they are a BMP magic number.
    [Theory]
    [InlineData("BA", false)]
    [InlineData("BM", false)]
    [InlineData("IC", false)]
    [InlineData("PI", false)]
    [InlineData("CI", false)]
    [InlineData("CP", false)]
    [InlineData("bm", false)]
    [InlineData("Ba", false)]
    [InlineData("cP", false)]
    [InlineData("XY", true)]
    [InlineData("zeros", true)]
    public async Task TryReadAsync_WhenABmpMagicFollowsThePixelData_ReturnsNull(string magic, bool hasDimensions)
    {
        byte[] trailing = magic is "zeros" ? [0, 0] : ImageBytes.Concat(ImageBytes.Ascii(magic), ImageBytes.Bmp(30_000, 30_000)[2..]);

        Assert.Equal(hasDimensions ? Size(10, 10) : null, await ReadAsync(BmpWithPixels(10, 10, trailing)));
    }

    // A decoder reads the pixels from the end of the 54-byte header when the pixel data offset points inside it.
    [Theory]
    [InlineData(40u, false, "BM", false)]
    [InlineData(50u, false, "BM", false)]
    [InlineData(40u, true, "BM", false)]
    [InlineData(50u, true, "BM", false)]
    [InlineData(40u, false, "XY", true)]
    [InlineData(40u, true, "XY", true)]
    public async Task TryReadAsync_WhenTheBmpPixelDataOffsetIsInsideTheHeader_ReadsThePixelsAfterTheHeader(
        uint pixelDataOffset,
        bool isRunLength,
        string magic,
        bool hasDimensions
    )
    {
        byte[] trailing = ImageBytes.Concat(ImageBytes.Ascii(magic), ImageBytes.Bmp(2000, 2000)[2..]);
        byte[] content = isRunLength
            ? ImageBytes.Concat(RunLengthBmp(false, [4, 7, 0, 0, 4, 7, 0, 1]), trailing)
            : BmpWithPixels(4, 4, trailing);

        ImageBytes.LittleEndian32(pixelDataOffset).CopyTo(content, 10);

        ImageDimensionRange expected = isRunLength ? Size(4, 2) : Size(4, 4);

        Assert.Equal(hasDimensions ? expected : null, await ReadAsync(content));
    }

    // The declared length ends right after the pixel data, but the stream holds a second bitmap there.
    [Fact]
    public async Task TryReadAsync_WhenTheBmpUploadLengthDiffersFromItsStream_ReturnsNull()
    {
        byte[] content = BmpWithPixels(10, 10, ImageBytes.Bmp(30_000, 30_000));

        var file = new SeekableFormFile(content, BmpWithPixels(10, 10, []).Length);

        Assert.Null(await ImageDimensionsReader.TryReadAsync(file, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task TryReadAsync_WhenTheBmpEndsWithinTwoBytesOfItsPixelData_ReturnsItsSize(int trailingBytes)
    {
        Assert.Equal(Size(10, 10), await ReadAsync(BmpWithPixels(10, 10, new byte[trailingBytes])));
    }

    // 1024 x 400 pixels of 24 bits end past the first 1 MiB, so the two bytes after them are read by seeking.
    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    public async Task TryReadAsync_WhenTheBmpPixelDataEndsPastTheFirstMebibyte_SeeksToTheNextBytes(
        bool isSeekable,
        bool hasTrailingImage,
        bool hasDimensions
    )
    {
        byte[] content = BmpWithPixels(1024, 400, hasTrailingImage ? ImageBytes.Bmp(30_000, 30_000) : [0, 0]);

        IFormFile file = isSeekable ? FileUpload.Create(content) : new NonSeekableFormFile(content);

        ImageDimensionRange? dimensions = await ImageDimensionsReader.TryReadAsync(file, TestContext.Current.CancellationToken);

        Assert.Equal(hasDimensions ? Size(1024, 400) : null, dimensions);
    }

    // Two rows of four pixels: RLE8 as an encoded run of 2 and an absolute run of 3 with its pad byte, then a delta and a run;
    // RLE4 as encoded runs of 4 nibbles. Each stream ends with the end-of-bitmap escape.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TryReadAsync_WhenTheBmpIsRunLengthEncoded_ReturnsItsSize(bool isFourBit)
    {
        byte[] pixels = isFourBit
            ? [4, 0x12, 0, 0, 4, 0x34, 0, 1]
            : [2, 5, 0, 3, 1, 2, 3, 0, 0, 2, 0, 1, 2, 7, 0, 1];

        Assert.Equal(Size(4, 2), await ReadAsync(RunLengthBmp(isFourBit, pixels)));
    }

    // A decoder reads the next magic number right after an end-of-bitmap escape that comes before the last pixel, or two bytes
    // after the end-of-line escape of the last row.
    [Theory]
    [InlineData(false, "BM", false)]
    [InlineData(false, "XY", true)]
    [InlineData(true, "BM", false)]
    [InlineData(true, "XY", true)]
    [InlineData(true, "bm", false)]
    [InlineData(false, "iC", false)]
    public async Task TryReadAsync_WhenABmpMagicFollowsRunLengthData_ReturnsNull(bool hasEndOfBitmap, string magic, bool hasDimensions)
    {
        byte[] pixels = hasEndOfBitmap ? [4, 7, 0, 0, 2, 7, 0, 1] : [4, 7, 0, 0, 2, 7, 0, 0, 0, 1];
        byte[] content = ImageBytes.Concat(RunLengthBmp(false, pixels), ImageBytes.Ascii(magic), ImageBytes.Bmp(30_000, 30_000)[2..]);

        Assert.Equal(hasDimensions ? Size(4, 2) : null, await ReadAsync(content));
    }

    // A run of 255 pixels or an absolute run of 20 is cut at the eighth and last pixel; the decoder then reads two more bytes,
    // normally the end-of-bitmap escape, and the next magic number after them.
    [Theory]
    [InlineData(false, "BM", false)]
    [InlineData(false, "XY", true)]
    [InlineData(true, "BM", false)]
    [InlineData(true, "XY", true)]
    public async Task TryReadAsync_WhenARunLengthRunPassesTheLastPixel_StopsAtTheLastPixel(
        bool isAbsolute,
        string magic,
        bool hasDimensions
    )
    {
        byte[] pixels = isAbsolute ? [0, 20, 1, 2, 3, 4, 5, 6, 7, 8, 0, 1] : [255, 7, 0, 1];
        byte[] content = ImageBytes.Concat(RunLengthBmp(false, pixels), ImageBytes.Ascii(magic), ImageBytes.Bmp(30_000, 30_000)[2..]);

        Assert.Equal(hasDimensions ? Size(4, 2) : null, await ReadAsync(content));
    }

    [Theory]
    [InlineData("truncated")]
    [InlineData("truncatedLiteral")]
    [InlineData("truncatedDelta")]
    [InlineData("empty")]
    [InlineData("bitDepth")]
    [InlineData("topDown")]
    [InlineData("pastTheReadLimit")]
    public async Task TryReadAsync_WhenTheRunLengthDataIsMalformed_ReturnsNull(string stream)
    {
        byte[] content = stream switch
        {
            "truncated" => RunLengthBmp(false, [4, 7, 0, 0, 4]),
            "truncatedLiteral" => RunLengthBmp(false, [0, 4, 1, 2]),
            "truncatedDelta" => RunLengthBmp(false, [0, 2, 1]),
            "empty" => RunLengthBmp(false, []),
            "bitDepth" => RunLengthBmp(true, [4, 0x12, 0, 0, 4, 0x34, 0, 1], 8),
            "topDown" => RunLengthBmp(false, [4, 7, 0, 0, 4, 7, 0, 1], height: -2),
            _ => RunLengthBmp(false, [.. Enumerable.Repeat<byte[]>([0, 2, 0, 0], _mebibyte / 4).SelectMany(delta => delta), 0, 1])
        };

        Assert.Null(await ReadAsync(content));
    }

    // A decoder reads a version 5 header's embedded ICC profile after the pixel data, and the next magic number after the profile.
    [Theory]
    [InlineData("BM", false)]
    [InlineData("bM", false)]
    [InlineData("pi", false)]
    [InlineData("XY", true)]
    public async Task TryReadAsync_WhenABmpMagicFollowsTheEmbeddedProfile_ReturnsNull(string magic, bool hasDimensions)
    {
        byte[] trailing = ImageBytes.Concat(ImageBytes.Ascii(magic), ImageBytes.Bmp(30_000, 30_000)[2..]);
        byte[] content = ImageBytes.Concat(EmbeddedProfileBmp(124 + 24, 8), ImageBytes.Ascii("ABCDEFGH"), trailing);

        Assert.Equal(hasDimensions ? Size(4, 2) : null, await ReadAsync(content));
    }

    // A decoder skips a profile that starts within the pixel data, and reads the next magic number right after the pixels.
    [Theory]
    [InlineData("BM", false)]
    [InlineData("XY", true)]
    public async Task TryReadAsync_WhenTheEmbeddedProfileStartsBeforeThePixelDataEnds_SkipsTheProfile(string magic, bool hasDimensions)
    {
        byte[] content = ImageBytes.Concat(EmbeddedProfileBmp(124, 8), ImageBytes.Ascii(magic), ImageBytes.Bmp(30_000, 30_000)[2..]);

        Assert.Equal(hasDimensions ? Size(4, 2) : null, await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheEmbeddedProfileRunsPastTheEndOfTheFile_ReturnsNull()
    {
        byte[] content = ImageBytes.Concat(EmbeddedProfileBmp(124 + 24, 100), ImageBytes.Ascii("ABCDEFGH"));

        Assert.Null(await ReadAsync(content));
    }

    // A decoder reads no profile smaller than 4 bytes, so it reads the next magic number right after the pixel data, here inside
    // the 3 bytes the profile claims.
    [Fact]
    public async Task TryReadAsync_WhenTheEmbeddedProfileIsSmallerThan4Bytes_ReadsTheMagicAfterThePixelData()
    {
        byte[] content = ImageBytes.Concat(EmbeddedProfileBmp(124 + 24, 3), ImageBytes.Ascii("BM"), ImageBytes.Bmp(30_000, 30_000)[2..]);

        Assert.Null(await ReadAsync(content));
    }

    // Compression 11 is one whose end of pixel data is unknown, so any byte after the pixel data offset fails.
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    public async Task TryReadAsync_WhenTheBmpCompressionIsUnknown_FailsWhenBytesFollowThePixelDataOffset(
        int trailingBytes,
        bool hasDimensions
    )
    {
        byte[] content = ImageBytes.Concat(ImageBytes.Bmp(4, 2), new byte[trailingBytes]);

        ImageBytes.LittleEndian32(11).CopyTo(content, 30);

        Assert.Equal(hasDimensions ? Size(4, 2) : null, await ReadAsync(content));
    }

    // RLE4 absolute runs of 5 and 3 pixels take 3 and 2 bytes, and only the run of 5 is padded to 16 bits: RLE4 pads a count of 1
    // or 2 modulo 4. After the last pixel the decoder reads two more bytes, here the end-of-bitmap escape, then the next magic.
    [Theory]
    [InlineData("BM", false)]
    [InlineData("XY", true)]
    public async Task TryReadAsync_WhenRunLength4DataHasAbsoluteRuns_PadsThemAsTheDecoderDoes(string magic, bool hasDimensions)
    {
        byte[] pixels = [0, 5, 0x12, 0x34, 0x50, 0, 0, 3, 0x67, 0x80, 0, 1];
        byte[] content = ImageBytes.Concat(RunLengthBmp(true, pixels), ImageBytes.Ascii(magic), ImageBytes.Bmp(30_000, 30_000)[2..]);

        Assert.Equal(hasDimensions ? Size(4, 2) : null, await ReadAsync(content));
    }

    // A delta past the last row, or past the last pixel of its row, ends the pixels; the decoder then reads two more bytes.
    [Theory]
    [InlineData(true, "BM", false)]
    [InlineData(true, "XY", true)]
    [InlineData(false, "BM", false)]
    [InlineData(false, "XY", true)]
    public async Task TryReadAsync_WhenARunLengthDeltaPassesTheLastPixel_StopsAtTheDelta(
        bool isPastTheLastRow,
        string magic,
        bool hasDimensions
    )
    {
        byte[] pixels = isPastTheLastRow ? [0, 2, 0, 5, 0, 1] : [4, 7, 0, 0, 0, 2, 9, 0, 0, 1];
        byte[] content = ImageBytes.Concat(RunLengthBmp(false, pixels), ImageBytes.Ascii(magic), ImageBytes.Bmp(30_000, 30_000)[2..]);

        Assert.Equal(hasDimensions ? Size(4, 2) : null, await ReadAsync(content));
    }

    // A decoder takes an icon image for a PNG when its bytes 12 to 16 are IHDR or it starts with the PNG signature's first four
    // bytes, and decodes the IHDR size, so a 30000 x 30000 IHDR behind a 32 x 32 bitmap header counts.
    [Theory]
    [InlineData(false, 30_000u, true)]
    [InlineData(true, 30_000u, true)]
    [InlineData(false, 0u, false)]
    [InlineData(true, 0u, false)]
    public async Task TryReadAsync_WhenAnIconImageIsAPngWithoutItsSignature_CountsItsHeaderSize(
        bool hasSignatureStart,
        uint size,
        bool hasDimensions
    )
    {
        byte[] image = ImageBytes.Concat(
            hasSignatureStart ? [0x89, 0x50, 0x4E, 0x47] : ImageBytes.LittleEndian32(40),
            ImageBytes.LittleEndian32(32),
            ImageBytes.LittleEndian32(64),
            hasSignatureStart ? new byte[4] : ImageBytes.Ascii("IHDR"),
            ImageBytes.BigEndian32(size),
            ImageBytes.BigEndian32(size),
            new byte[20]
        );

        ImageDimensionRange? expected = hasDimensions ? new ImageDimensionRange(32, 32, 30_000, 30_000) : null;

        Assert.Equal(expected, await ReadAsync(ImageBytes.Icon(new IconImage(32, 32, image))));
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

    // ImageMagick reads an OS/2 core size as signed and GDI+ as unsigned, so a size of 32768 or more is ambiguous.
    [Theory]
    [InlineData(4, 0xFFFF)]
    [InlineData(4, 0x8000)]
    [InlineData(0xFFFC, 1)]
    [InlineData(0x8000, 4)]
    [InlineData(4, 0)]
    [InlineData(0, 4)]
    public async Task TryReadAsync_WhenTheCoreBmpSizeIsZeroOr32768OrMore_ReturnsNull(int width, int height)
    {
        Assert.Null(await ReadAsync(ImageBytes.BmpCore(width, height)));
    }

    [Fact]
    public async Task TryReadAsync_WhenTheCoreBmpSizeIsBelow32768_ReturnsItsSize()
    {
        Assert.Equal(Size(0x7FFF, 0x7FFF), await ReadAsync(ImageBytes.BmpCore(0x7FFF, 0x7FFF)));
    }

    // A 4 x 0xFFFF core header is 4 x 1 top-down to ImageMagick, which then decodes the bitmap after its single row.
    [Fact]
    public async Task TryReadAsync_WhenACoreBmpWithANegativeHeightHidesABitmap_ReturnsNull()
    {
        byte[] content = ImageBytes.Concat(ImageBytes.BmpCore(4, 0xFFFF), new byte[12], ImageBytes.Bmp(3000, 3000), new byte[64]);

        Assert.Null(await ReadAsync(content));
    }

    [Theory]
    [InlineData("BM", false)]
    [InlineData("XY", true)]
    public async Task TryReadAsync_WhenABmpMagicFollowsCorePixelData_ReturnsNull(string magic, bool hasDimensions)
    {
        byte[] trailing = ImageBytes.Concat(ImageBytes.Ascii(magic), ImageBytes.Bmp(30_000, 30_000)[2..]);
        byte[] content = ImageBytes.Concat(ImageBytes.BmpCore(4, 1), new byte[12], trailing);

        Assert.Equal(hasDimensions ? Size(4, 1) : null, await ReadAsync(content));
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

    // A decoder adds each Photoshop layer of tag 37724 as a frame at its own size, whatever the page size.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TryReadAsync_WhenTheTiffHasPhotoshopLayers_ReturnsNull(bool isLittleEndian)
    {
        byte[] content = Tiff(
            isLittleEndian,
            ImageBytes.TiffEntry(isLittleEndian, 256, 3, 1, 16),
            ImageBytes.TiffEntry(isLittleEndian, 257, 3, 1, 16),
            ImageBytes.TiffEntry(isLittleEndian, 37724, 7, 4, 0)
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

    // A decoder allocates a whole tile, so a 16384 x 16384 tile of a 16 x 16 page counts in the largest size.
    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    public async Task TryReadAsync_WhenATiffTileIsLargerThanItsPage_ReturnsTheTileAsTheLargestSize(ushort type)
    {
        byte[] content = Tiff(
            true,
            ImageBytes.TiffEntry(true, 256, 3, 1, 16),
            ImageBytes.TiffEntry(true, 257, 3, 1, 16),
            ImageBytes.TiffEntry(true, 322, type, 1, 16_384),
            ImageBytes.TiffEntry(true, 323, type, 1, 16_384)
        );

        Assert.Equal(new ImageDimensionRange(16, 16, 16_384, 16_384), await ReadAsync(content));
    }

    // A tile side counts only past the larger of 512 and the page side rounded up to a multiple of 16, as writers pad to that.
    [Theory]
    [InlineData(1024u, 768u, 256u, 256u, 1024, 768)]
    [InlineData(100u, 100u, 256u, 256u, 100, 100)]
    [InlineData(100u, 100u, 512u, 512u, 100, 100)]
    [InlineData(100u, 100u, 1024u, 1024u, 1024, 1024)]
    [InlineData(100u, 100u, 1024u, 256u, 1024, 100)]
    [InlineData(1000u, 600u, 1008u, 1008u, 1000, 1008)]
    [InlineData(1000u, 600u, 1024u, 512u, 1024, 600)]
    public async Task TryReadAsync_WhenATiffPageIsTiled_CountsOnlyAnUnusuallyLargeTile(
        uint width,
        uint height,
        uint tileWidth,
        uint tileLength,
        int largestWidth,
        int largestHeight
    )
    {
        byte[] content = Tiff(
            false,
            ImageBytes.TiffEntry(false, 256, 4, 1, width),
            ImageBytes.TiffEntry(false, 257, 4, 1, height),
            ImageBytes.TiffEntry(false, 322, 3, 1, tileWidth),
            ImageBytes.TiffEntry(false, 323, 3, 1, tileLength)
        );

        Assert.Equal(new ImageDimensionRange((int)width, (int)height, largestWidth, largestHeight), await ReadAsync(content));
    }

    [Theory]
    [InlineData("count")]
    [InlineData("repeat")]
    [InlineData("widthOnly")]
    [InlineData("lengthOnly")]
    [InlineData("zero")]
    [InlineData("type")]
    public async Task TryReadAsync_WhenATiffTileTagIsMalformed_ReturnsNull(string tile)
    {
        byte[] width = ImageBytes.TiffEntry(true, 322, 3, 1, 256);
        byte[] length = ImageBytes.TiffEntry(true, 323, 3, 1, 256);

        byte[][] tileEntries = tile switch
        {
            "count" => [ImageBytes.TiffEntry(true, 322, 3, 2, 256), length],
            "repeat" => [width, length, length],
            "widthOnly" => [width],
            "lengthOnly" => [length],
            "zero" => [width, ImageBytes.TiffEntry(true, 323, 3, 1, 0)],
            _ => [ImageBytes.TiffEntry(true, 322, 2, 1, 256), length]
        };

        byte[] content = Tiff(true, [ImageBytes.TiffEntry(true, 256, 3, 1, 16), ImageBytes.TiffEntry(true, 257, 3, 1, 16), .. tileEntries]);

        Assert.Null(await ReadAsync(content));
    }

    // JPEG (7) and WebP (50001) are allowed too; the tests of embedded images cover them.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(8)]
    [InlineData(32773)]
    [InlineData(32946)]
    [InlineData(34887)]
    public async Task TryReadAsync_WhenTheTiffCompressionIsAllowed_ReturnsThePageSize(uint compression)
    {
        byte[] content = Tiff(
            true,
            ImageBytes.TiffEntry(true, 256, 3, 1, 7),
            ImageBytes.TiffEntry(true, 257, 3, 1, 5),
            ImageBytes.TiffEntry(true, 259, 3, 1, compression)
        );

        Assert.Equal(Size(7, 5), await ReadAsync(content));
    }

    // Old-style JPEG, JBIG, JPEG 2000, JPEG XL, LZMA and ZSTD decoders size their buffers from the data they decode, not from
    // the strip or tile.
    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    [InlineData(9)]
    [InlineData(33003)]
    [InlineData(33005)]
    [InlineData(34661)]
    [InlineData(34712)]
    [InlineData(34925)]
    [InlineData(50000)]
    [InlineData(50002)]
    [InlineData(65535)]
    public async Task TryReadAsync_WhenTheTiffCompressionIsNotAllowed_ReturnsNull(uint compression)
    {
        byte[] content = Tiff(
            true,
            ImageBytes.TiffEntry(true, 256, 3, 1, 7),
            ImageBytes.TiffEntry(true, 257, 3, 1, 5),
            ImageBytes.TiffEntry(true, 259, 3, 1, compression)
        );

        Assert.Null(await ReadAsync(content));
    }

    [Theory]
    [InlineData("jpeg")]
    [InlineData("jpegWithTables")]
    [InlineData("smallerJpeg")]
    [InlineData("strips")]
    [InlineData("1024Strips")]
    [InlineData("tiles")]
    [InlineData("lossyWebP")]
    [InlineData("losslessWebP")]
    public async Task TryReadAsync_WhenTiffPartsEmbedImagesThatFitThem_ReturnsThePageSize(string layout)
    {
        byte[] eightRows = ImageBytes.TiffEntry(true, 278, 3, 1, 8);
        byte[] tables = ImageBytes.TiffEntry(true, 347, 7, 4, 0);
        byte[][] tile = [ImageBytes.TiffEntry(true, 322, 3, 1, 16), ImageBytes.TiffEntry(true, 323, 3, 1, 16)];

        (byte[] content, ImageDimensionRange expected) = layout switch
        {
            "jpeg" => (TiffWithParts(16, 16, 7, [], [ImageBytes.Jpeg(16, 16)]), Size(16, 16)),
            "jpegWithTables" => (TiffWithParts(16, 16, 7, [tables], [ImageBytes.Jpeg(16, 16)]), Size(16, 16)),
            "smallerJpeg" => (TiffWithParts(16, 16, 7, [], [ImageBytes.Jpeg(8, 8)]), Size(16, 16)),
            "strips" => (TiffWithParts(16, 12, 7, [eightRows], [ImageBytes.Jpeg(16, 8), ImageBytes.Jpeg(16, 4)]), Size(16, 12)),
            "1024Strips" => (TiffWithParts(1, 1024, 7, [ImageBytes.TiffEntry(true, 278, 3, 1, 1)], JpegStrips(1024)), Size(1, 1024)),
            "tiles" => (TiffWithParts(32, 32, 7, tile, [.. Enumerable.Repeat(ImageBytes.Jpeg(16, 16), 4)], true), Size(32, 32)),
            "lossyWebP" => (TiffWithParts(16, 16, 50001, [], [ImageBytes.WebPLossy(16, 16)]), Size(16, 16)),
            _ => (TiffWithParts(16, 16, 50001, [], [ImageBytes.WebPLossless(16, 16)]), Size(16, 16))
        };

        Assert.Equal(expected, await ReadAsync(content));
    }

    // ImageSharp decodes the JPEG or WebP image of each strip or tile at its own size before it copies it into the strip or tile.
    [Theory]
    [InlineData("jpeg")]
    [InlineData("jpegWithTables")]
    [InlineData("lossyWebP")]
    [InlineData("losslessWebP")]
    [InlineData("wideStrip")]
    [InlineData("tallStrip")]
    [InlineData("lastStrip")]
    [InlineData("tile")]
    public async Task TryReadAsync_WhenATiffPartEmbedsALargerImage_ReturnsNull(string layout)
    {
        byte[] eightRows = ImageBytes.TiffEntry(true, 278, 3, 1, 8);
        byte[][] tile = [ImageBytes.TiffEntry(true, 322, 3, 1, 16), ImageBytes.TiffEntry(true, 323, 3, 1, 16)];
        byte[][] tiles = [ImageBytes.Jpeg(16, 16), ImageBytes.Jpeg(16, 17), ImageBytes.Jpeg(16, 16), ImageBytes.Jpeg(16, 16)];

        byte[] content = layout switch
        {
            "jpeg" => TiffWithParts(1, 1, 7, [], [ImageBytes.Jpeg(8000, 8000)]),
            "jpegWithTables" => TiffWithParts(1, 1, 7, [ImageBytes.TiffEntry(true, 347, 7, 4, 0)], [ImageBytes.Jpeg(8000, 8000)]),
            "lossyWebP" => TiffWithParts(1, 1, 50001, [], [ImageBytes.WebPLossy(3000, 3000)]),
            "losslessWebP" => TiffWithParts(1, 1, 50001, [], [ImageBytes.WebPLossless(3000, 3000)]),
            "wideStrip" => TiffWithParts(16, 16, 7, [], [ImageBytes.Jpeg(17, 16)]),
            "tallStrip" => TiffWithParts(16, 16, 7, [eightRows], [ImageBytes.Jpeg(16, 9), ImageBytes.Jpeg(16, 8)]),
            "lastStrip" => TiffWithParts(16, 12, 7, [eightRows], [ImageBytes.Jpeg(16, 8), ImageBytes.Jpeg(16, 8)]),
            _ => TiffWithParts(32, 32, 7, tile, tiles, true)
        };

        Assert.Null(await ReadAsync(content));
    }

    [Theory]
    [InlineData("pastTheFirstMebibyte")]
    [InlineData("fewerStrips")]
    [InlineData("moreStrips")]
    [InlineData("tooManyStrips")]
    [InlineData("noByteCounts")]
    [InlineData("zeroByteCount")]
    [InlineData("overlappingStrips")]
    [InlineData("stripTagsOfATiledPage")]
    [InlineData("png")]
    [InlineData("extendedWebP")]
    [InlineData("planar")]
    public async Task TryReadAsync_WhenTiffPartsCannotBeChecked_ReturnsNull(string layout)
    {
        byte[] jpeg = ImageBytes.Jpeg(16, 16);
        byte[] eightRows = ImageBytes.TiffEntry(true, 278, 3, 1, 8);
        byte[][] page =
        [
            ImageBytes.TiffEntry(true, 256, 3, 1, 16),
            ImageBytes.TiffEntry(true, 257, 3, 1, 16),
            ImageBytes.TiffEntry(true, 259, 3, 1, 7)
        ];

        // The data starts after a directory of 4 entries, or of 5 with the byte counts.
        byte[] offsetOnly = ImageBytes.TiffEntry(true, 273, 4, 1, 62);
        byte[][] zeroByteCount = [ImageBytes.TiffEntry(true, 273, 4, 1, 74), ImageBytes.TiffEntry(true, 279, 4, 1, 0)];
        byte[][] tile = [ImageBytes.TiffEntry(true, 322, 3, 1, 16), ImageBytes.TiffEntry(true, 323, 3, 1, 16)];

        byte[] content = layout switch
        {
            "pastTheFirstMebibyte" => TiffWithParts(16, 16, 7, [], [jpeg], gap: _mebibyte),
            "fewerStrips" => TiffWithParts(16, 16, 7, [eightRows], [ImageBytes.Jpeg(16, 8)]),
            "moreStrips" => TiffWithParts(16, 16, 7, [], [jpeg, jpeg]),
            "tooManyStrips" => TiffWithParts(1, 1025, 7, [ImageBytes.TiffEntry(true, 278, 3, 1, 1)], JpegStrips(1025)),
            "noByteCounts" => ImageBytes.Concat(Tiff(true, [.. page, offsetOnly]), jpeg),
            "zeroByteCount" => ImageBytes.Concat(Tiff(true, [.. page, .. zeroByteCount]), jpeg),
            "overlappingStrips" => OverlappingJpegStrips(),
            "stripTagsOfATiledPage" => TiffWithParts(16, 16, 7, tile, [jpeg]),
            "png" => TiffWithParts(16, 16, 7, [], [ImageBytes.Png(16, 16)]),
            "extendedWebP" => TiffWithParts(16, 16, 50001, [], [ImageBytes.WebPExtended(16, 16)]),
            _ => TiffWithParts(16, 16, 7, [ImageBytes.TiffEntry(true, 284, 3, 1, 2)], [jpeg])
        };

        Assert.Null(await ReadAsync(content));
    }

    // libvips writes the tiles of a tiled or pyramid TIFF out of order.
    [Fact]
    public async Task TryReadAsync_WhenTiffTilesAreStoredOutOfOrder_ReturnsThePageSize()
    {
        byte[] content = TiffWithTilesInOrder([.. Enumerable.Repeat(ImageBytes.Jpeg(16, 16), 4)], 3, 1, 0, 2);

        Assert.Equal(Size(32, 32), await ReadAsync(content));
    }

    [Theory]
    [InlineData("overlappingTiles")]
    [InlineData("largerTile")]
    public async Task TryReadAsync_WhenOutOfOrderTiffTilesCannotBeChecked_ReturnsNull(string layout)
    {
        byte[][] tiles = [ImageBytes.Jpeg(16, 16), ImageBytes.Jpeg(16, 16), ImageBytes.Jpeg(16, 16), ImageBytes.Jpeg(16, 17)];

        byte[] content = layout is "overlappingTiles"
            ? TiffWithTilesInOrder(tiles[..3], 2, 1, 0, 1)
            : TiffWithTilesInOrder(tiles, 3, 1, 0, 2);

        Assert.Null(await ReadAsync(content));
    }

    // ImageSharp merges the tags of the Exif and GPS directories, and of those they point at, into the page.
    [Theory]
    [InlineData("exif")]
    [InlineData("gps")]
    [InlineData("nestedNormalDirectory")]
    [InlineData("eightNestedDirectories")]
    public async Task TryReadAsync_WhenTheTiffHasNormalExifAndGpsDirectories_ReturnsThePageSize(string layout)
    {
        byte[] exifVersion = ImageBytes.TiffEntry(true, 36864, 7, 4, 0x30333230);
        byte[] gpsVersion = ImageBytes.TiffEntry(true, 0, 1, 4, 0x00000202);
        byte[] pixelWidth = ImageBytes.TiffEntry(true, 40962, 4, 1, 7);

        byte[] content = layout switch
        {
            "exif" => TiffWithSubDirectory(34665, 50, ImageBytes.TiffDirectory(true, exifVersion, pixelWidth)),
            "gps" => TiffWithSubDirectory(34853, 50, ImageBytes.TiffDirectory(true, gpsVersion)),
            "eightNestedDirectories" => TiffWithSubDirectory(34665, 50, NestedExifDirectories(50, 8)),
            _ => TiffWithSubDirectory(
                34665,
                50,
                ImageBytes.TiffDirectory(true, exifVersion, ImageBytes.TiffEntry(true, 34853, 4, 1, 80)),
                ImageBytes.TiffDirectory(true, gpsVersion)
            )
        };

        Assert.Equal(Size(7, 5), await ReadAsync(content));
    }

    [Theory]
    [InlineData("rowsPerStripInTheExifDirectory")]
    [InlineData("rowsPerStripInTheGpsDirectory")]
    [InlineData("tilesInTheExifDirectory")]
    [InlineData("jpegCompressionInTheExifDirectory")]
    [InlineData("nestedDirectory")]
    [InlineData("pointerLoop")]
    [InlineData("pointerToThePage")]
    [InlineData("pastTheFirstMebibyte")]
    [InlineData("entriesPastTheData")]
    [InlineData("pointerType")]
    [InlineData("deeperThanTheDecoderReads")]
    public async Task TryReadAsync_WhenATiffExifOrGpsDirectoryCannotBeChecked_ReturnsNull(string layout)
    {
        byte[] exifVersion = ImageBytes.TiffEntry(true, 36864, 7, 4, 0x30333230);
        byte[] rows = ImageBytes.TiffEntry(true, 278, 4, 1, 4_000_000);
        byte[] loop = ImageBytes.TiffEntry(true, 34665, 4, 1, 50);
        byte[] jpeg = ImageBytes.Jpeg(3000, 3000);

        // The JPEG strip starts after a directory of 3 entries at offset 50.
        byte[][] jpegStrip =
        [
            ImageBytes.TiffEntry(true, 259, 3, 1, 7),
            ImageBytes.TiffEntry(true, 273, 4, 1, 92),
            ImageBytes.TiffEntry(true, 279, 4, 1, (uint)jpeg.Length)
        ];

        byte[] content = layout switch
        {
            "rowsPerStripInTheExifDirectory" => TiffWithSubDirectory(34665, 50, ImageBytes.TiffDirectory(true, rows)),
            "rowsPerStripInTheGpsDirectory" => TiffWithSubDirectory(34853, 50, ImageBytes.TiffDirectory(true, rows)),
            "tilesInTheExifDirectory" => TiffWithSubDirectory(
                34665,
                50,
                ImageBytes.TiffDirectory(true, ImageBytes.TiffEntry(true, 322, 3, 1, 1024), ImageBytes.TiffEntry(true, 323, 3, 1, 1024))
            ),
            "jpegCompressionInTheExifDirectory" => TiffWithSubDirectory(34665, 50, ImageBytes.TiffDirectory(true, jpegStrip), jpeg),
            "nestedDirectory" => TiffWithSubDirectory(
                34665,
                50,
                ImageBytes.TiffDirectory(true, exifVersion, ImageBytes.TiffEntry(true, 34665, 4, 1, 80)),
                ImageBytes.TiffDirectory(true, rows)
            ),
            "pointerLoop" => TiffWithSubDirectory(34665, 50, ImageBytes.TiffDirectory(true, exifVersion, loop)),
            "pointerToThePage" => TiffWithSubDirectory(34665, 8),
            "pastTheFirstMebibyte" => TiffWithSubDirectory(
                34665,
                50 + _mebibyte,
                new byte[_mebibyte],
                ImageBytes.TiffDirectory(true, exifVersion)
            ),
            "entriesPastTheData" => TiffWithSubDirectory(34665, 50, [5, 0], new byte[48]),
            "pointerType" => Tiff(
                true,
                ImageBytes.TiffEntry(true, 256, 3, 1, 7),
                ImageBytes.TiffEntry(true, 257, 3, 1, 5),
                ImageBytes.TiffEntry(true, 34665, 2, 1, 50)
            ),
            _ => TiffWithSubDirectory(34665, 50, NestedExifDirectories(50, 9))
        };

        Assert.Null(await ReadAsync(content));
    }

    // ImageSharp follows at most 8 pointers in one round.
    [Theory]
    [InlineData(8)]
    [InlineData(9)]
    public async Task TryReadAsync_WhenATiffPageHasSeveralExifPointers_ReadsAtMostEight(int pointerCount)
    {
        byte[] exifVersion = ImageBytes.TiffEntry(true, 36864, 7, 4, 0x30333230);
        var firstOffset = (uint)(38 + 12 * pointerCount);

        byte[][] pointers =
        [
            .. Enumerable.Range(0, pointerCount).Select(index => ImageBytes.TiffEntry(true, 34665, 4, 1, firstOffset + (uint)index * 18))
        ];
        byte[][] directories = [.. Enumerable.Repeat(ImageBytes.TiffDirectory(true, exifVersion), pointerCount)];

        ImageDimensionRange? dimensions = await ReadAsync(TiffWithPointers(true, pointers, directories));

        Assert.Equal(pointerCount is 8 ? Size(7, 5) : null, dimensions);
    }

    [Theory]
    [InlineData(true, (ushort)3)]
    [InlineData(true, (ushort)4)]
    [InlineData(true, (ushort)13)]
    [InlineData(false, (ushort)3)]
    [InlineData(false, (ushort)4)]
    [InlineData(false, (ushort)13)]
    public async Task TryReadAsync_WhenATiffExifPointerIsAShortLongOrIfdValue_FollowsIt(bool isLittleEndian, ushort type)
    {
        byte[] pointer = ImageBytes.TiffEntry(isLittleEndian, 34665, type, 1, 50);
        byte[] exifVersion = ImageBytes.TiffEntry(isLittleEndian, 36864, 7, 4, 0x30333230);
        byte[] rows = ImageBytes.TiffEntry(isLittleEndian, 278, 4, 1, 4_000_000);

        byte[] normal = TiffWithPointers(isLittleEndian, [pointer], ImageBytes.TiffDirectory(isLittleEndian, exifVersion));
        byte[] withRows = TiffWithPointers(isLittleEndian, [pointer], ImageBytes.TiffDirectory(isLittleEndian, exifVersion, rows));

        Assert.Equal(Size(7, 5), await ReadAsync(normal));
        Assert.Null(await ReadAsync(withRows));
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(2u)]
    public async Task TryReadAsync_WhenATiffExifPointerHasAnotherCount_ReturnsNull(uint count)
    {
        byte[] pointer = ImageBytes.TiffEntry(true, 34665, 4, count, 50);
        byte[] exifVersion = ImageBytes.TiffEntry(true, 36864, 7, 4, 0x30333230);
        byte[] content = TiffWithPointers(true, [pointer], ImageBytes.TiffDirectory(true, exifVersion));

        Assert.Null(await ReadAsync(content));
    }

    // 64 pages that each point at 8 Exif directories inside 0xFF filler, each of which claims 65535 entries: the directories
    // overlap and would take about 33.5 million entry checks.
    [Fact]
    public async Task TryReadAsync_WhenTiffDirectoriesHoldMoreEntriesThanTheFileHasRoomFor_ReturnsNull()
    {
        const int pageCount = 64;
        const int directoryLength = 2 + 10 * 12 + 4;
        const uint fillerOffset = 8 + pageCount * directoryLength;

        var pages = new byte[pageCount][];

        for (var page = 0; page < pageCount; page++)
        {
            uint nextOffset = page == pageCount - 1 ? 0 : (uint)(8 + (page + 1) * directoryLength);
            byte[][] pointers =
            [
                .. Enumerable.Range(0, 8).Select(index => ImageBytes.TiffEntry(true, 34665, 4, 1, fillerOffset + (uint)index))
            ];

            pages[page] = ImageBytes.TiffDirectoryLinkedTo(
                true,
                nextOffset,
                [ImageBytes.TiffEntry(true, 256, 3, 1, 1), ImageBytes.TiffEntry(true, 257, 3, 1, 1), .. pointers]
            );
        }

        byte[] filler = [.. Enumerable.Repeat((byte)0xFF, 2 + 65_535 * 12 + 8)];
        byte[] content = ImageBytes.Concat(ImageBytes.TiffHeader(true, 8), ImageBytes.Concat(pages), filler);

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenEachTiffPageHasItsOwnJpegStrip_ReturnsThePageSize()
    {
        Assert.Equal(Size(16, 16), await ReadAsync(JpegTiffPages(64, 1, ImageBytes.Jpeg(16, 16))));
    }

    // 64 pages share one strip of 260,000 empty APP0 segments before a 1 x 1 frame header, so every page rescans about 1 MB.
    [Fact]
    public async Task TryReadAsync_WhenTiffPagesShareALongJpegStrip_ReturnsNull()
    {
        byte[] segments = [.. Enumerable.Range(0, 260_000).SelectMany(_ => new byte[] { 0xFF, 0xE0, 0x00, 0x02 })];
        byte[] strip = ImageBytes.Concat([0xFF, 0xD8], segments, ImageBytes.Jpeg(1, 1)[2..]);

        Assert.Null(await ReadAsync(JpegTiffPages(64, 64, strip)));
    }

    // Page 2 starts inside the entries of page 1 and reads 8 of its 10 entries again, which is more entries in total than the
    // 134-byte file has room for.
    [Fact]
    public async Task TryReadAsync_WhenTiffPageDirectoriesOverlap_ReturnsNull()
    {
        byte[][] filler = [.. Enumerable.Range(0, 6).Select(index => ImageBytes.TiffEntry(true, (ushort)(1000 + index), 4, 1, 0))];

        byte[] content = ImageBytes.Concat(
            ImageBytes.TiffHeader(true, 8),
            ImageBytes.TiffDirectoryLinkedTo(
                true,
                20,
                [
                    ImageBytes.TiffEntry(true, 999, 4, 1, 8u << 16),
                    ImageBytes.TiffEntry(true, 256, 3, 1, 7),
                    ImageBytes.TiffEntry(true, 257, 3, 1, 5),
                    .. filler,
                    new byte[12]
                ]
            )
        );

        Assert.Equal(134, content.Length);
        Assert.Null(await ReadAsync(content));
    }

    // ImageSharp allocates each strip at RowsPerStrip rows. It takes a value above int.MaxValue and a missing tag as int.MaxValue,
    // and reads int.MaxValue as the page height only for a chunky page.
    [Theory]
    [InlineData(false, (ushort)4, 1_000_000_000L, 1u, 1_000_000_000)]
    [InlineData(false, (ushort)4, 0xFFFFFFFFL, 1u, 1)]
    [InlineData(false, (ushort)4, 0x80000000L, 1u, 1)]
    [InlineData(false, (ushort)4, 0x7FFFFFFFL, 1u, 1)]
    [InlineData(false, (ushort)4, -1L, 1u, 1)]
    [InlineData(false, (ushort)4, 16L, 16u, 16)]
    [InlineData(false, (ushort)3, 8L, 16u, 16)]
    [InlineData(false, (ushort)3, 1000L, 16u, 1000)]
    [InlineData(true, (ushort)3, 8L, 16u, 16)]
    [InlineData(true, (ushort)4, 16L, 16u, 16)]
    [InlineData(true, (ushort)4, 1_000_000_000L, 1u, 1_000_000_000)]
    [InlineData(true, (ushort)4, 0xFFFFFFFFL, 1u, int.MaxValue)]
    [InlineData(true, (ushort)4, -1L, 1u, int.MaxValue)]
    public async Task TryReadAsync_WhenTiffStripsHaveMoreRowsThanThePage_CountsThemInTheLargestSize(
        bool isPlanar,
        ushort type,
        long rowsPerStrip,
        uint height,
        int largestHeight
    )
    {
        byte[][] entries =
        [
            ImageBytes.TiffEntry(true, 256, 3, 1, 1),
            ImageBytes.TiffEntry(true, 257, 4, 1, height),
            .. isPlanar ? [ImageBytes.TiffEntry(true, 284, 3, 1, 2)] : Array.Empty<byte[]>(),
            .. rowsPerStrip < 0 ? Array.Empty<byte[]>() : [ImageBytes.TiffEntry(true, 278, type, 1, (uint)rowsPerStrip)]
        ];

        Assert.Equal(new ImageDimensionRange(1, (int)height, 1, largestHeight), await ReadAsync(Tiff(true, entries)));
    }

    [Theory]
    [InlineData(278, 0)]
    [InlineData(284, 0)]
    [InlineData(284, 3)]
    public async Task TryReadAsync_WhenTiffStripsHaveNoRowsOrAnUnknownPlanarConfiguration_ReturnsNull(ushort tag, uint value)
    {
        byte[] content = Tiff(
            true,
            ImageBytes.TiffEntry(true, 256, 3, 1, 7),
            ImageBytes.TiffEntry(true, 257, 3, 1, 5),
            ImageBytes.TiffEntry(true, tag, 3, 1, value)
        );

        Assert.Null(await ReadAsync(content));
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

    // Some ImageMagick versions decode a bitmap whose entry size byte is 0 at 256 on that axis.
    [Fact]
    public async Task TryReadAsync_WhenTheIconBitmapIsLargerThan256_Counts256InTheSmallestSize()
    {
        byte[] content = ImageBytes.Icon(new IconImage(0, 0, ImageBytes.IconBitmap(300, 800)));

        Assert.Equal(new ImageDimensionRange(256, 256, 300, 400), await ReadAsync(content));
    }

    [Theory]
    [InlineData(0, 16, 256, 16, 300, 16)]
    [InlineData(16, 0, 16, 256, 16, 400)]
    public async Task TryReadAsync_WhenOneIconBitmapEntrySideIs0_Counts256OnThatAxis(
        byte entryWidth,
        byte entryHeight,
        int smallestWidth,
        int smallestHeight,
        int largestWidth,
        int largestHeight
    )
    {
        int width = entryWidth is 0 ? 300 : entryWidth;
        int height = entryHeight is 0 ? 400 : entryHeight;
        byte[] content = ImageBytes.Icon(new IconImage(entryWidth, entryHeight, ImageBytes.IconBitmap(width, height * 2)));

        Assert.Equal(new ImageDimensionRange(smallestWidth, smallestHeight, largestWidth, largestHeight), await ReadAsync(content));
    }

    // ImageMagick decodes a PNG entry at its IHDR size, whatever the entry says.
    [Fact]
    public async Task TryReadAsync_WhenTheIconPngIsLargerThan256_ReturnsItsSize()
    {
        Assert.Equal(Size(300, 400), await ReadAsync(ImageBytes.Icon(new IconImage(0, 0, ImageBytes.Png(300, 400)))));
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
                ImageBytes.Iinf(ImageBytes.Infe(1, "grid"), ImageBytes.Infe(2, "hvc1", true), ImageBytes.Infe(3, "hvc1", true)),
                ImageBytes.Box(
                    "iprp",
                    ImageBytes.Box("ipco", ImageBytes.Ispe(4032, 3024), ImageBytes.Ispe(2016, 3024), ImageBytes.Box("irot", [3])),
                    ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81, 0x83), ImageBytes.IpmaEntry(2, 0x82), ImageBytes.IpmaEntry(3, 0x82))
                ),
                ImageBytes.Iref(false, ImageBytes.Dimg(1, 2, 3)),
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
            ImageBytes.Concat(ImageBytes.Ispe(300, 200), ImageBytes.Ispe(100, 100)),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81), ImageBytes.IpmaEntry(2, 0x82)),
            ImageBytes.Iref(false, ImageBytes.Dimg(1, 2)),
            ImageBytes.Iloc(1, 1, 0, (uint)overlay.Length),
            ImageBytes.Box("idat", overlay)
        );

        Assert.Equal(matches ? Size(300, 200) : null, await ReadAsync(content));
    }

    // A decoder decodes every tile at its full size, so a 20000 x 20000 tile of a 1024 x 768 canvas counts in the largest size.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TryReadAsync_WhenAHeifGridTileIsLargerThanItsCanvas_ReturnsTheTileAsTheLargestSize(bool hasWideIds)
    {
        byte[] content = DerivedHeif(
            ["grid", "av01"],
            ImageBytes.Concat(ImageBytes.Ispe(1024, 768), ImageBytes.Ispe(20_000, 20_000)),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81), ImageBytes.IpmaEntry(2, 0x82)),
            ImageBytes.Iref(hasWideIds, ImageBytes.ItemReference("dimg", hasWideIds, 1, 2, 2)),
            (1, ImageBytes.Grid(1024, 768))
        );

        Assert.Equal(new ImageDimensionRange(1024, 768, 20_000, 20_000), await ReadAsync(content));
    }

    // A phone photo: 6 rows of 8 HEVC tiles of 512 x 512 pixels, each its own item, cover the 4032 x 3024 canvas.
    [Fact]
    public async Task TryReadAsync_WhenTheHeifGridTilesAreSmallerThanItsCanvas_ReturnsTheCanvasSize()
    {
        uint[] tiles = [.. Enumerable.Range(2, 48).Select(itemId => (uint)itemId)];

        byte[] content = DerivedHeif(
            ["grid", .. tiles.Select(_ => "hvc1")],
            ImageBytes.Concat(ImageBytes.Ispe(4032, 3024), ImageBytes.Ispe(512, 512)),
            ImageBytes.Ipma([ImageBytes.IpmaEntry(1, 0x81), .. tiles.Select(tile => ImageBytes.IpmaEntry((ushort)tile, 0x82))]),
            ImageBytes.Iref(false, ImageBytes.Dimg(1, tiles)),
            (1, ImageBytes.Grid(4032, 3024, rows: 6, columns: 8))
        );

        Assert.Equal(Size(4032, 3024), await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenAHeifOverlayInputIsLargerThanItsCanvas_ReturnsTheInputAsTheLargestSize()
    {
        byte[] content = DerivedHeif(
            ["iovl", "av01"],
            ImageBytes.Concat(ImageBytes.Ispe(300, 200), ImageBytes.Ispe(5000, 4000)),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81), ImageBytes.IpmaEntry(2, 0x82)),
            ImageBytes.Iref(false, ImageBytes.Dimg(1, 2)),
            (1, ImageBytes.Overlay(300, 200))
        );

        Assert.Equal(new ImageDimensionRange(300, 200, 5000, 4000), await ReadAsync(content));
    }

    // The 512 x 768 grid of item 2 is a cell of the primary grid, and its own cells reference the 9000 x 9000 item 3.
    [Fact]
    public async Task TryReadAsync_WhenAHeifGridHasANestedGrid_CountsTheNestedInputsInTheLargestSize()
    {
        byte[] content = DerivedHeif(
            ["grid", "grid", "av01"],
            ImageBytes.Concat(ImageBytes.Ispe(1024, 768), ImageBytes.Ispe(512, 768), ImageBytes.Ispe(9000, 9000)),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81), ImageBytes.IpmaEntry(2, 0x82), ImageBytes.IpmaEntry(3, 0x83)),
            ImageBytes.Iref(false, ImageBytes.Dimg(1, 2, 2), ImageBytes.Dimg(2, 3, 3)),
            (1, ImageBytes.Grid(1024, 768)),
            (2, ImageBytes.Grid(512, 768))
        );

        Assert.Equal(new ImageDimensionRange(1024, 768, 9000, 9000), await ReadAsync(content));
    }

    // Each grid's two cells reference the next item; four nested grids are the limit.
    [Theory]
    [InlineData(4, true)]
    [InlineData(5, false)]
    public async Task TryReadAsync_WhenHeifGridsAreNestedDeeply_ReadsThemUpToTheDepthLimit(int gridCount, bool hasDimensions)
    {
        uint[] grids = [.. Enumerable.Range(1, gridCount).Select(itemId => (uint)itemId)];

        byte[] content = DerivedHeif(
            [.. grids.Select(_ => "grid"), "av01"],
            ImageBytes.Concat(ImageBytes.Ispe(1024, 768), ImageBytes.Ispe(512, 384)),
            ImageBytes.Ipma([
                .. grids.Select(grid => ImageBytes.IpmaEntry((ushort)grid, 0x81)),
                ImageBytes.IpmaEntry((ushort)(gridCount + 1), 0x82)
            ]),
            ImageBytes.Iref(false, [.. grids.Select(grid => ImageBytes.Dimg(grid, grid + 1, grid + 1))]),
            [.. grids.Select(grid => ((ushort)grid, ImageBytes.Grid(1024, 768)))]
        );

        Assert.Equal(hasDimensions ? Size(1024, 768) : null, await ReadAsync(content));
    }

    // 64 x 64 cells of the same tile are the most inputs read for one primary item.
    [Theory]
    [InlineData(64, true)]
    [InlineData(65, false)]
    public async Task TryReadAsync_WhenAHeifGridHasManyCells_ReadsThemUpToTheInputLimit(int rows, bool hasDimensions)
    {
        byte[] content = DerivedHeif(
            ["grid", "av01"],
            ImageBytes.Concat(ImageBytes.Ispe(1024, 768), ImageBytes.Ispe(16, 12)),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81), ImageBytes.IpmaEntry(2, 0x82)),
            ImageBytes.Iref(false, ImageBytes.Dimg(1, [.. Enumerable.Repeat(2u, rows * 64)])),
            (1, ImageBytes.Grid(1024, 768, rows: rows, columns: 64))
        );

        Assert.Equal(hasDimensions ? Size(1024, 768) : null, await ReadAsync(content));
    }

    // Item 2 is a second grid, item 3 an av01 tile, and item 4 an av01 item without properties.
    [Theory]
    [InlineData("loop")]
    [InlineData("self")]
    [InlineData("fewer")]
    [InlineData("more")]
    [InlineData("none")]
    [InlineData("other")]
    [InlineData("missing")]
    [InlineData("unsized")]
    [InlineData("twice")]
    [InlineData("second")]
    [InlineData("version")]
    [InlineData("count")]
    public async Task TryReadAsync_WhenAHeifGridInputCannotBeRead_ReturnsNull(string reference)
    {
        byte[] Grids(params byte[][] references) => DerivedHeif(
            ["grid", "grid", "av01", "av01"],
            ImageBytes.Concat(ImageBytes.Ispe(1024, 768), ImageBytes.Ispe(512, 384)),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81), ImageBytes.IpmaEntry(2, 0x81), ImageBytes.IpmaEntry(3, 0x82)),
            ImageBytes.Concat(references),
            (1, ImageBytes.Grid(1024, 768)),
            (2, ImageBytes.Grid(1024, 768))
        );

        byte[] content = reference switch
        {
            "loop" => Grids(ImageBytes.Iref(false, ImageBytes.Dimg(1, 2, 2), ImageBytes.Dimg(2, 1, 1))),
            "self" => Grids(ImageBytes.Iref(false, ImageBytes.Dimg(1, 1, 1))),
            "fewer" => Grids(ImageBytes.Iref(false, ImageBytes.Dimg(1, 3))),
            "more" => Grids(ImageBytes.Iref(false, ImageBytes.Dimg(1, 3, 3, 3))),
            "none" => Grids(),
            "other" => Grids(ImageBytes.Iref(false, ImageBytes.ItemReference("thmb", false, 1, 3, 3))),
            "missing" => Grids(ImageBytes.Iref(false, ImageBytes.Dimg(1, 3, 9))),
            "unsized" => Grids(ImageBytes.Iref(false, ImageBytes.Dimg(1, 3, 4))),
            "twice" => Grids(ImageBytes.Iref(false, ImageBytes.Dimg(1, 3), ImageBytes.Dimg(1, 3))),
            "second" => Grids(ImageBytes.Iref(false, ImageBytes.Dimg(1, 3, 3)), ImageBytes.Iref(false)),
            "version" => Grids(ImageBytes.FullBox("iref", 2, ImageBytes.ItemReference("dimg", true, 1, 3, 3))),
            _ => Grids(ImageBytes.Iref(false, ImageBytes.Box("dimg", ImageBytes.BigEndian16(1), ImageBytes.BigEndian16(3), new byte[2])))
        };

        Assert.Null(await ReadAsync(content));
    }

    [Theory]
    [InlineData("av01", true)]
    [InlineData("hvc1", true)]
    [InlineData("jpeg", false)]
    [InlineData("Exif", false)]
    public async Task TryReadAsync_WhenAHeifGridInputHasAnItemType_ReadsOnlyCodedAndDerivedInputs(string itemType, bool hasDimensions)
    {
        byte[] content = DerivedHeif(
            ["grid", itemType],
            ImageBytes.Concat(ImageBytes.Ispe(1024, 768), ImageBytes.Ispe(512, 384)),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81), ImageBytes.IpmaEntry(2, 0x82)),
            ImageBytes.Iref(false, ImageBytes.Dimg(1, 2, 2)),
            (1, ImageBytes.Grid(1024, 768))
        );

        Assert.Equal(hasDimensions ? Size(1024, 768) : null, await ReadAsync(content));
    }

    // A decoder decodes the alpha plane at its own size, so a 2048 x 2048 alpha item of a 1024 x 768 image counts.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TryReadAsync_WhenAHeifAuxiliaryItemIsLargerThanThePrimaryItem_ReturnsItAsTheLargestSize(bool hasWideIds)
    {
        byte[] content = Heif(
            "av01",
            ImageBytes.Concat(ImageBytes.Ispe(1024, 768), ImageBytes.Ispe(2048, 2048)),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81), ImageBytes.IpmaEntry(2, 0x82)),
            ImageBytes.Iref(hasWideIds, ImageBytes.ItemReference("auxl", hasWideIds, 2, 1))
        );

        Assert.Equal(new ImageDimensionRange(1024, 768, 2048, 2048), await ReadAsync(content));
    }

    // The alpha plane of a grid is a grid itself, and its 20000 x 20000 tile counts in the largest size.
    [Fact]
    public async Task TryReadAsync_WhenAHeifAuxiliaryItemIsAGrid_CountsItsInputsInTheLargestSize()
    {
        byte[] content = DerivedHeif(
            ["grid", "av01", "grid", "av01"],
            ImageBytes.Concat(ImageBytes.Ispe(1024, 768), ImageBytes.Ispe(512, 384), ImageBytes.Ispe(20_000, 20_000)),
            ImageBytes.Ipma(
                ImageBytes.IpmaEntry(1, 0x81),
                ImageBytes.IpmaEntry(2, 0x82),
                ImageBytes.IpmaEntry(3, 0x81),
                ImageBytes.IpmaEntry(4, 0x83)
            ),
            ImageBytes.Iref(false, ImageBytes.Dimg(1, 2, 2), ImageBytes.ItemReference("auxl", false, 3, 1), ImageBytes.Dimg(3, 4, 4)),
            (1, ImageBytes.Grid(1024, 768)),
            (3, ImageBytes.Grid(1024, 768))
        );

        Assert.Equal(new ImageDimensionRange(1024, 768, 20_000, 20_000), await ReadAsync(content));
    }

    // Item 2 is the av01 auxiliary item of the primary item.
    [Theory]
    [InlineData("unsized")]
    [InlineData("unknown")]
    [InlineData("type")]
    public async Task TryReadAsync_WhenAHeifAuxiliaryItemCannotBeRead_ReturnsNull(string auxiliary)
    {
        byte[] content = ImageBytes.Concat(
            ImageBytes.Ftyp("avif"),
            ImageBytes.Meta(
                ImageBytes.Pitm(1),
                ImageBytes.Iinf(ImageBytes.Infe(1, "av01"), ImageBytes.Infe(2, auxiliary is "type" ? "jpeg" : "av01")),
                ImageBytes.Box(
                    "iprp",
                    ImageBytes.Box("ipco", ImageBytes.Ispe(1024, 768), ImageBytes.Ispe(2048, 2048)),
                    auxiliary is "unsized"
                        ? ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81))
                        : ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81), ImageBytes.IpmaEntry(2, 0x82))
                ),
                ImageBytes.Iref(false, auxiliary is "unknown"
                    ? ImageBytes.ItemReference("auxl", false, 9, 1)
                    : ImageBytes.ItemReference("auxl", false, 2, 1))
            )
        );

        Assert.Null(await ReadAsync(content));
    }

    // A decoder such as ImageMagick decodes every top-level image: libheif lists each item that is not hidden, except a thumbnail
    // or an auxiliary image of an existing master. Item 2 is a visible 30000 x 30000 item next to the 100 x 100 primary item.
    // A thumbnail of an existing master counts in the largest size only, as the thumbnail tests show.
    [Theory]
    [InlineData("none", true)]
    [InlineData("hidden", false)]
    [InlineData("auxiliary", false)]
    [InlineData("orphanThumbnail", true)]
    [InlineData("orphanAuxiliary", true)]
    [InlineData("input", true)]
    public async Task TryReadAsync_WhenAHeifHasAnotherTopLevelImage_CountsItInBothSizes(string reference, bool isTopLevel)
    {
        byte[] references = reference switch
        {
            "auxiliary" => ImageBytes.Iref(false, ImageBytes.ItemReference("auxl", false, 2, 3)),
            "orphanThumbnail" => ImageBytes.Iref(false, ImageBytes.ItemReference("thmb", false, 2, 9)),
            "orphanAuxiliary" => ImageBytes.Iref(false, ImageBytes.ItemReference("auxl", false, 2, 9)),
            "input" => ImageBytes.Iref(false, ImageBytes.Dimg(3, 2)),
            _ => []
        };

        byte[] content = ImageBytes.Concat(
            ImageBytes.Ftyp("heic"),
            ImageBytes.Meta(
                ImageBytes.Pitm(1),
                ImageBytes.Iinf(
                    ImageBytes.Infe(1, "hvc1"),
                    ImageBytes.Infe(2, "hvc1", reference is "hidden"),
                    ImageBytes.Infe(3, "hvc1", true)
                ),
                ImageBytes.Box(
                    "iprp",
                    ImageBytes.Box("ipco", ImageBytes.Ispe(100, 100), ImageBytes.Ispe(30_000, 30_000)),
                    ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81), ImageBytes.IpmaEntry(2, 0x82), ImageBytes.IpmaEntry(3, 0x81))
                ),
                references
            )
        );

        ImageDimensionRange expected = isTopLevel
            ? new ImageDimensionRange(100, 100, 30_000, 30_000)
            : Size(100, 100);

        Assert.Equal(expected, await ReadAsync(content));
    }

    // The primary item and 4096 other top-level images reach the input limit, so one more top-level image is too many.
    [Theory]
    [InlineData(4096)]
    [InlineData(4097)]
    public async Task TryReadAsync_WhenAHeifHasManyTopLevelImages_ReadsAtMost4096Others(int otherImages)
    {
        ushort[] itemIds = [.. Enumerable.Range(1, otherImages + 1).Select(itemId => (ushort)itemId)];

        byte[] content = ImageBytes.Concat(
            ImageBytes.Ftyp("heic"),
            ImageBytes.Meta(
                ImageBytes.Pitm(1),
                ImageBytes.Iinf([.. itemIds.Select(itemId => ImageBytes.Infe(itemId, "hvc1"))]),
                ImageBytes.Box(
                    "iprp",
                    ImageBytes.Box("ipco", ImageBytes.Ispe(100, 100)),
                    ImageBytes.Ipma([.. itemIds.Select(itemId => ImageBytes.IpmaEntry(itemId, 0x81))])
                )
            )
        );

        Assert.Equal(otherImages is 4096 ? Size(100, 100) : null, await ReadAsync(content));
    }

    // libvips decodes the primary item's first thumbnail at its own size, so a thumbnail counts in the largest size, and a small
    // one leaves the smallest size alone.
    [Theory]
    [InlineData("hvc1", 30_000u, 100, 30_000)]
    [InlineData("av01", 10u, 100, 100)]
    public async Task TryReadAsync_WhenAHeifItemHasAThumbnail_CountsItInTheLargestSize(
        string thumbnailType,
        uint thumbnailSide,
        int smallestSide,
        int largestSide
    )
    {
        var expected = new ImageDimensionRange(smallestSide, smallestSide, largestSide, largestSide);

        Assert.Equal(expected, await ReadAsync(ThumbnailHeif(thumbnailType, thumbnailSide)));
    }

    [Theory]
    [InlineData("jpeg")]
    [InlineData("unci")]
    [InlineData("Exif")]
    public async Task TryReadAsync_WhenAHeifThumbnailHasAnUnsupportedType_ReturnsNull(string thumbnailType)
    {
        Assert.Null(await ReadAsync(ThumbnailHeif(thumbnailType, 10)));
    }

    // Item 3 is a 9000 x 9000 thumbnail of the grid's tile, item 2, which is counted too.
    [Fact]
    public async Task TryReadAsync_WhenAHeifThumbnailBelongsToAGridTile_CountsItInTheLargestSize()
    {
        byte[] content = DerivedHeif(
            ["grid", "av01", "av01+"],
            ImageBytes.Concat(ImageBytes.Ispe(1024, 768), ImageBytes.Ispe(512, 384), ImageBytes.Ispe(9000, 9000)),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81), ImageBytes.IpmaEntry(2, 0x82), ImageBytes.IpmaEntry(3, 0x83)),
            ImageBytes.Iref(false, ImageBytes.Dimg(1, 2, 2), ImageBytes.ItemReference("thmb", false, 3, 2)),
            (1, ImageBytes.Grid(1024, 768))
        );

        Assert.Equal(new ImageDimensionRange(1024, 768, 9000, 9000), await ReadAsync(content));
    }

    // SkiaSharp checks for ICO and WBMP before AVIF, and a 32-bit ftyp size of 256 or more can form either header.
    [Theory]
    [InlineData(0x100u, false)]
    [InlineData(0x7F7Fu, false)]
    [InlineData(0x83FFu, false)]
    [InlineData(0xFFu, true)]
    public async Task TryReadAsync_WhenTheFtypBoxSizeIs256OrMore_ReturnsNull(uint boxSize, bool hasDimensions)
    {
        byte[] fileType = ImageBytes.Concat(ImageBytes.Ftyp("avif", "mif1"), new byte[boxSize - 20]);

        ImageBytes.BigEndian32(boxSize).CopyTo(fileType, 0);

        byte[] content = ImageBytes.Concat(fileType, ImageBytes.Sample("avif")[16..]);

        Assert.Equal(hasDimensions ? Size(7, 5) : null, await ReadAsync(content));
    }

    // A 64-bit size starts with the bytes 00 00 00 01, which form no ICO or WBMP header, so a long box still passes.
    [Fact]
    public async Task TryReadAsync_WhenTheFtypBoxHasA64BitSizeOf256OrMore_ReturnsItsSize()
    {
        byte[] fileType = ImageBytes.Concat(ImageBytes.LargeBoxHeader("ftyp", 300), ImageBytes.Ascii("avif"), new byte[280]);

        Assert.Equal(Size(7, 5), await ReadAsync(ImageBytes.Concat(fileType, ImageBytes.Sample("avif")[16..])));
    }

    // Metadata items are no images, but any other visible item type must be one this reader can bound.
    [Theory]
    [InlineData("Exif", true)]
    [InlineData("mime", true)]
    [InlineData("uri ", true)]
    [InlineData("jpeg", false)]
    [InlineData("iden", false)]
    [InlineData("unci", false)]
    public async Task TryReadAsync_WhenAVisibleHeifItemHasAType_FailsClosedOnUnsupportedImages(string itemType, bool hasDimensions)
    {
        byte[] content = ImageBytes.Concat(
            ImageBytes.Ftyp("heic"),
            ImageBytes.Meta(
                ImageBytes.Pitm(1),
                ImageBytes.Iinf(ImageBytes.Infe(1, "hvc1"), ImageBytes.Infe(2, itemType)),
                ImageBytes.Box(
                    "iprp",
                    ImageBytes.Box("ipco", ImageBytes.Ispe(100, 100)),
                    ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81), ImageBytes.IpmaEntry(2, 0x81))
                )
            )
        );

        Assert.Equal(hasDimensions ? Size(100, 100) : null, await ReadAsync(content));
    }

    // A phone photo: a 4032 x 3024 grid of 48 hidden 512 x 512 tiles, a visible 320 x 240 thumbnail, a 2016 x 1512 gain map
    // linked by auxl, and an Exif item; only the primary grid is a top-level image, so the photo passes an exact size.
    [Fact]
    public async Task TryReadAsync_WhenAHeicPhotoHasAThumbnailGainMapAndExif_ReturnsThePrimarySize()
    {
        uint[] tiles = [.. Enumerable.Range(2, 48).Select(itemId => (uint)itemId)];

        byte[] content = DerivedHeif(
            ["grid", .. tiles.Select(_ => "hvc1"), "hvc1+", "hvc1+", "Exif+"],
            ImageBytes.Concat(
                ImageBytes.Ispe(4032, 3024),
                ImageBytes.Ispe(512, 512),
                ImageBytes.Ispe(320, 240),
                ImageBytes.Ispe(2016, 1512)
            ),
            ImageBytes.Ipma([
                ImageBytes.IpmaEntry(1, 0x81),
                .. tiles.Select(tile => ImageBytes.IpmaEntry((ushort)tile, 0x82)),
                ImageBytes.IpmaEntry(50, 0x83),
                ImageBytes.IpmaEntry(51, 0x84)
            ]),
            ImageBytes.Iref(
                false,
                ImageBytes.Dimg(1, tiles),
                ImageBytes.ItemReference("thmb", false, 50, 1),
                ImageBytes.ItemReference("auxl", false, 51, 1),
                ImageBytes.ItemReference("cdsc", false, 52, 1)
            ),
            (1, ImageBytes.Grid(4032, 3024, rows: 6, columns: 8))
        );

        Assert.Equal(Size(4032, 3024), await ReadAsync(content));
    }

    // The 8000 x 8000 auxiliary item 3 belongs to the grid's tile, item 2, which a decoder decodes too.
    [Fact]
    public async Task TryReadAsync_WhenAHeifAuxiliaryItemBelongsToAGridTile_CountsItInTheLargestSize()
    {
        byte[] content = DerivedHeif(
            ["grid", "av01", "av01"],
            ImageBytes.Concat(ImageBytes.Ispe(1024, 768), ImageBytes.Ispe(512, 384), ImageBytes.Ispe(8000, 8000)),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81), ImageBytes.IpmaEntry(2, 0x82), ImageBytes.IpmaEntry(3, 0x83)),
            ImageBytes.Iref(false, ImageBytes.Dimg(1, 2, 2), ImageBytes.ItemReference("auxl", false, 3, 2)),
            (1, ImageBytes.Grid(1024, 768))
        );

        Assert.Equal(new ImageDimensionRange(1024, 768, 8000, 8000), await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenHeifAuxiliaryItemsReferenceEachOther_ReturnsNull()
    {
        byte[] content = Heif(
            "av01",
            ImageBytes.Concat(ImageBytes.Ispe(1024, 768), ImageBytes.Ispe(512, 384)),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81), ImageBytes.IpmaEntry(2, 0x82)),
            ImageBytes.Iref(false, ImageBytes.ItemReference("auxl", false, 2, 1), ImageBytes.ItemReference("auxl", false, 1, 2))
        );

        Assert.Null(await ReadAsync(content));
    }

    // 64 x 64 cells of one tile reach the input limit, so an alpha item of the primary item is one input too many.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TryReadAsync_WhenAHeifAuxiliaryItemPassesTheInputLimit_ReturnsNull(bool hasAuxiliaryItem)
    {
        byte[] auxiliary = hasAuxiliaryItem ? ImageBytes.ItemReference("auxl", false, 3, 1) : [];

        byte[] content = DerivedHeif(
            ["grid", "av01", "av01"],
            ImageBytes.Concat(ImageBytes.Ispe(1024, 768), ImageBytes.Ispe(16, 12)),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81), ImageBytes.IpmaEntry(2, 0x82), ImageBytes.IpmaEntry(3, 0x82)),
            ImageBytes.Iref(false, ImageBytes.Dimg(1, [.. Enumerable.Repeat(2u, 64 * 64)]), auxiliary),
            (1, ImageBytes.Grid(1024, 768, rows: 64, columns: 64))
        );

        Assert.Equal(hasAuxiliaryItem ? null : Size(1024, 768), await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenAnotherHeifItemHasTwoAssociationEntries_ReturnsNull()
    {
        byte[] content = Heif(
            "av01",
            ImageBytes.Concat(ImageBytes.Ispe(1024, 768), ImageBytes.Ispe(512, 384)),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81), ImageBytes.IpmaEntry(2, 0x82), ImageBytes.IpmaEntry(2, 0x82))
        );

        Assert.Null(await ReadAsync(content));
    }

    [Fact]
    public async Task TryReadAsync_WhenANestedHeifGridHasTwoItemLocations_ReturnsNull()
    {
        byte[] content = DerivedHeif(
            ["grid", "grid", "av01"],
            ImageBytes.Concat(ImageBytes.Ispe(1024, 768), ImageBytes.Ispe(512, 768), ImageBytes.Ispe(256, 768)),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81), ImageBytes.IpmaEntry(2, 0x82), ImageBytes.IpmaEntry(3, 0x83)),
            ImageBytes.Iref(false, ImageBytes.Dimg(1, 2, 2), ImageBytes.Dimg(2, 3, 3)),
            (1, ImageBytes.Grid(1024, 768)),
            (2, ImageBytes.Grid(512, 768)),
            (2, ImageBytes.Grid(512, 768))
        );

        Assert.Null(await ReadAsync(content));
    }

    // A tile's own irot turns its 2000 x 100 extent to 100 x 2000; its own clap does not shrink the 3000 x 3000 it decodes.
    [Theory]
    [InlineData("rotated", 1024, 2000)]
    [InlineData("cropped", 3000, 3000)]
    public async Task TryReadAsync_WhenAHeifGridTileHasItsOwnTransforms_CountsItsTransformedLargestSize(
        string transform,
        int width,
        int height
    )
    {
        byte[] tileProperties = transform is "rotated"
            ? ImageBytes.Concat(ImageBytes.Ispe(2000, 100), ImageBytes.Box("irot", [1]))
            : ImageBytes.Concat(ImageBytes.Ispe(3000, 3000), ImageBytes.Clap(100, 1, 100, 1));

        byte[] content = DerivedHeif(
            ["grid", "av01"],
            ImageBytes.Concat(ImageBytes.Ispe(1024, 768), tileProperties),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81), ImageBytes.IpmaEntry(2, 0x82, 0x83)),
            ImageBytes.Iref(false, ImageBytes.Dimg(1, 2, 2)),
            (1, ImageBytes.Grid(1024, 768))
        );

        Assert.Equal(new ImageDimensionRange(1024, 768, width, height), await ReadAsync(content));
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
    public async Task TryReadAsync_WhenTheHeifPrimaryItemHasTwoRotations_ReturnsNull()
    {
        byte[] content = Heif(
            "av01",
            ImageBytes.Concat(ImageBytes.Ispe(100, 10), ImageBytes.Box("irot", [1]), ImageBytes.Box("irot", [1])),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81, 0x82, 0x83))
        );

        Assert.Null(await ReadAsync(content));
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

    // Extents of 0 bytes leave no way to tell where the next item location starts; a hidden grid item makes the reader read the
    // item locations.
    [Fact]
    public async Task TryReadAsync_WhenAHeifItemLocationHasSeveralEmptyExtents_ReturnsNull()
    {
        byte[] locations = IlocBox(
            1,
            0x00,
            0x00,
            ImageBytes.BigEndian16(1),
            ImageBytes.BigEndian16(2),
            ImageBytes.BigEndian16(0),
            ImageBytes.BigEndian16(0),
            ImageBytes.BigEndian16(2)
        );

        byte[] content = ImageBytes.Concat(
            ImageBytes.Ftyp("avif"),
            ImageBytes.Meta(
                ImageBytes.Pitm(1),
                ImageBytes.Iinf(ImageBytes.Infe(1, "av01"), ImageBytes.Infe(2, "grid", true)),
                ImageBytes.Box("iprp", ImageBytes.Box("ipco", ImageBytes.Ispe(100, 50)), ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81))),
                locations
            )
        );

        Assert.Null(await ReadAsync(content));
    }

    // Data in another file, which a data reference index other than 0 points at, cannot be read.
    [Fact]
    public async Task TryReadAsync_WhenTheHeifGridDataIsInAnotherFile_ReturnsNull()
    {
        byte[] grid = ImageBytes.Grid(1024, 768);

        byte[] locations = IlocBox(
            1,
            0x44,
            0x00,
            ImageBytes.BigEndian16(1),
            ImageBytes.BigEndian16(1),
            ImageBytes.BigEndian16(1),
            ImageBytes.BigEndian16(1),
            ImageBytes.BigEndian16(1),
            ImageBytes.BigEndian32(0),
            ImageBytes.BigEndian32((uint)grid.Length)
        );

        Assert.Null(await ReadAsync(GridHeif(locations, ImageBytes.Box("idat", grid))));
    }

    [Fact]
    public async Task TryReadAsync_WhenAHeifItemHasTwoInputReferences_ReturnsNull()
    {
        byte[] content = DerivedHeif(
            ["grid", "av01"],
            ImageBytes.Concat(ImageBytes.Ispe(1024, 768), ImageBytes.Ispe(512, 384)),
            ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81), ImageBytes.IpmaEntry(2, 0x82)),
            ImageBytes.Iref(false, ImageBytes.Dimg(1, 2, 2), ImageBytes.Dimg(1, 2, 2)),
            (1, ImageBytes.Grid(1024, 768))
        );

        Assert.Null(await ReadAsync(content));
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

    // A little-endian TIFF page with the compression and the entries, whose strips, or tiles when isTiled is set, hold the parts
    // in order after the directory, the offset and byte count arrays of more than one part, and the gap.
    private static byte[] TiffWithParts(
        uint width,
        uint height,
        ushort compression,
        byte[][] entries,
        byte[][] parts,
        bool isTiled = false,
        int gap = 0
    )
    {
        int arraysOffset = 8 + 2 + (5 + entries.Length) * 12 + 4;
        int arraysLength = parts.Length > 1 ? parts.Length * 8 : 0;
        var partOffset = (uint)(arraysOffset + arraysLength + gap);

        var offsets = new byte[parts.Length][];
        var byteCounts = new byte[parts.Length][];

        for (var i = 0; i < parts.Length; i++)
        {
            offsets[i] = ImageBytes.LittleEndian32(partOffset);
            byteCounts[i] = ImageBytes.LittleEndian32((uint)parts[i].Length);
            partOffset += (uint)parts[i].Length;
        }

        var count = (uint)parts.Length;
        uint offsetsValue = count > 1 ? (uint)arraysOffset : (uint)(arraysOffset + gap);
        uint byteCountsValue = count > 1 ? (uint)(arraysOffset + parts.Length * 4) : (uint)parts[0].Length;

        byte[] directory = Tiff(
            true,
            [
                ImageBytes.TiffEntry(true, 256, 4, 1, width),
                ImageBytes.TiffEntry(true, 257, 4, 1, height),
                ImageBytes.TiffEntry(true, 259, 3, 1, compression),
                .. entries,
                ImageBytes.TiffEntry(true, (ushort)(isTiled ? 324 : 273), 4, count, offsetsValue),
                ImageBytes.TiffEntry(true, (ushort)(isTiled ? 325 : 279), 4, count, byteCountsValue)
            ]
        );

        byte[] arrays = count > 1 ? ImageBytes.Concat(ImageBytes.Concat(offsets), ImageBytes.Concat(byteCounts)) : [];

        return ImageBytes.Concat(directory, arrays, new byte[gap], ImageBytes.Concat(parts));
    }

    // A 32 x 32 page of 16 x 16 JPEG tiles, stored in order, whose offset and byte count arrays list the stored tiles in the order
    // given.
    private static byte[] TiffWithTilesInOrder(byte[][] tiles, params int[] order)
    {
        const int arraysOffset = 8 + 2 + 7 * 12 + 4;

        int storedOffset = arraysOffset + order.Length * 8;
        var tileOffsets = new uint[tiles.Length];

        for (var i = 0; i < tiles.Length; i++)
        {
            tileOffsets[i] = (uint)storedOffset;
            storedOffset += tiles[i].Length;
        }

        byte[][] offsets = [.. order.Select(index => ImageBytes.LittleEndian32(tileOffsets[index]))];
        byte[][] byteCounts = [.. order.Select(index => ImageBytes.LittleEndian32((uint)tiles[index].Length))];
        var count = (uint)order.Length;

        byte[] directory = Tiff(
            true,
            ImageBytes.TiffEntry(true, 256, 3, 1, 32),
            ImageBytes.TiffEntry(true, 257, 3, 1, 32),
            ImageBytes.TiffEntry(true, 259, 3, 1, 7),
            ImageBytes.TiffEntry(true, 322, 3, 1, 16),
            ImageBytes.TiffEntry(true, 323, 3, 1, 16),
            ImageBytes.TiffEntry(true, 324, 4, count, arraysOffset),
            ImageBytes.TiffEntry(true, 325, 4, count, arraysOffset + count * 4)
        );

        return ImageBytes.Concat(directory, ImageBytes.Concat(offsets), ImageBytes.Concat(byteCounts), ImageBytes.Concat(tiles));
    }

    // A little-endian 7 x 5 page whose directory of 3 entries, which ends at offset 50, points at an Exif or GPS directory at the
    // offset; the rest of the file follows the page directory.
    private static byte[] TiffWithSubDirectory(ushort pointerTag, uint subDirectoryOffset, params byte[][] rest) => ImageBytes.Concat(
        Tiff(
            true,
            ImageBytes.TiffEntry(true, 256, 3, 1, 7),
            ImageBytes.TiffEntry(true, 257, 3, 1, 5),
            ImageBytes.TiffEntry(true, pointerTag, 4, 1, subDirectoryOffset)
        ),
        ImageBytes.Concat(rest)
    );

    // A 7 x 5 page whose directory holds the pointer entries after its size; the rest of the file follows the page directory, from
    // offset 38 plus 12 for each pointer.
    private static byte[] TiffWithPointers(bool isLittleEndian, byte[][] pointers, params byte[][] rest) => ImageBytes.Concat(
        Tiff(
            isLittleEndian,
            [ImageBytes.TiffEntry(isLittleEndian, 256, 3, 1, 7), ImageBytes.TiffEntry(isLittleEndian, 257, 3, 1, 5), .. pointers]
        ),
        ImageBytes.Concat(rest)
    );

    // A chain of little-endian 16 x 16 pages with JPEG compression after the header, whose single strips point at the strips that
    // follow the directories in turn, so 64 pages with one strip all share it.
    private static byte[] JpegTiffPages(int pageCount, int pagesPerStrip, byte[] strip)
    {
        const int directoryLength = 2 + 5 * 12 + 4;
        int stripsOffset = 8 + pageCount * directoryLength;
        var pages = new byte[pageCount][];

        for (var page = 0; page < pageCount; page++)
        {
            uint nextOffset = page == pageCount - 1 ? 0 : (uint)(8 + (page + 1) * directoryLength);
            var stripOffset = (uint)(stripsOffset + page / pagesPerStrip * strip.Length);

            pages[page] = ImageBytes.TiffDirectoryLinkedTo(
                true,
                nextOffset,
                ImageBytes.TiffEntry(true, 256, 3, 1, 16),
                ImageBytes.TiffEntry(true, 257, 3, 1, 16),
                ImageBytes.TiffEntry(true, 259, 3, 1, 7),
                ImageBytes.TiffEntry(true, 273, 4, 1, stripOffset),
                ImageBytes.TiffEntry(true, 279, 4, 1, (uint)strip.Length)
            );
        }

        byte[][] strips = [.. Enumerable.Repeat(strip, pageCount / pagesPerStrip)];

        return ImageBytes.Concat(ImageBytes.TiffHeader(true, 8), ImageBytes.Concat(pages), ImageBytes.Concat(strips));
    }

    // A chain of Exif directories of one pointer entry each, from the offset, whose last one holds an Exif version instead.
    private static byte[] NestedExifDirectories(uint offset, int count)
    {
        var directories = new byte[count][];

        for (var i = 0; i < count; i++)
        {
            uint nextOffset = offset + (uint)(i + 1) * 18;

            directories[i] = i == count - 1
                ? ImageBytes.TiffDirectory(true, ImageBytes.TiffEntry(true, 36864, 7, 4, 0x30333230))
                : ImageBytes.TiffDirectory(true, ImageBytes.TiffEntry(true, 34665, 4, 1, nextOffset));
        }

        return ImageBytes.Concat(directories);
    }

    private static byte[][] JpegStrips(int count) => [.. Enumerable.Repeat(ImageBytes.Jpeg(1, 1), count)];

    // A 16 x 16 page of two 8-row JPEG strips whose second offset points at the first strip.
    private static byte[] OverlappingJpegStrips()
    {
        byte[] strip = ImageBytes.Jpeg(16, 8);
        byte[] content = TiffWithParts(16, 16, 7, [ImageBytes.TiffEntry(true, 278, 3, 1, 8)], [strip, strip]);
        const int arraysOffset = 8 + 2 + 6 * 12 + 4;

        ImageBytes.LittleEndian32(arraysOffset + 16).CopyTo(content, arraysOffset + 4);

        return content;
    }

    private static byte[] TiffWithDirectoryAt(int directoryOffset) => ImageBytes.Concat(
        ImageBytes.TiffHeader(true, (uint)directoryOffset),
        new byte[directoryOffset - 8],
        ImageBytes.TiffDirectory(true, ImageBytes.TiffEntry(true, 256, 3, 1, 7), ImageBytes.TiffEntry(true, 257, 3, 1, 5))
    );

    // An AVIF file whose primary item 1 has the item type, next to a hidden av01 item 2, with the properties, associations and meta
    // boxes.
    private static byte[] Heif(string itemType, byte[] properties, byte[] associations, params byte[][] metaBoxes) => ImageBytes.Concat(
        ImageBytes.Ftyp("avif"),
        ImageBytes.Meta([
            ImageBytes.Pitm(1),
            ImageBytes.Iinf(ImageBytes.Infe(1, itemType), ImageBytes.Infe(2, "av01", true)),
            ImageBytes.Box("iprp", ImageBytes.Box("ipco", properties), associations),
            .. metaBoxes
        ])
    );

    // A 1024 x 768 grid primary item whose two cells both reference item 2, which has a 512 x 384 extent.
    private static byte[] GridHeif(params byte[][] metaBoxes) => Heif(
        "grid",
        ImageBytes.Concat(ImageBytes.Ispe(1024, 768), ImageBytes.Ispe(512, 384)),
        ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81), ImageBytes.IpmaEntry(2, 0x82)),
        [ImageBytes.Iref(false, ImageBytes.Dimg(1, 2, 2)), .. metaBoxes]
    );

    // An AVIF file whose primary item 1 and the hidden items after it have the item types, with the properties, associations and
    // references, and the data of the derived items stored in idat in the order given. A type that ends in '+' is not hidden.
    private static byte[] DerivedHeif(
        string[] itemTypes,
        byte[] properties,
        byte[] associations,
        byte[] references,
        params (ushort ItemId, byte[] Data)[] itemData
    )
    {
        var dataOffset = 0u;
        List<byte[]> locations = [];

        foreach ((ushort itemId, byte[] data) in itemData)
        {
            locations.Add(ImageBytes.Concat(
                ImageBytes.BigEndian16(itemId),
                ImageBytes.BigEndian16(1),
                ImageBytes.BigEndian16(0),
                ImageBytes.BigEndian16(1),
                ImageBytes.BigEndian32(dataOffset),
                ImageBytes.BigEndian32((uint)data.Length)
            ));

            dataOffset += (uint)data.Length;
        }

        byte[][] itemInfoEntries =
        [
            .. itemTypes.Select((itemType, index) => ImageBytes.Infe(
                (ushort)(index + 1),
                itemType.TrimEnd('+'),
                index > 0 && !itemType.EndsWith('+')
            ))
        ];

        return ImageBytes.Concat(
            ImageBytes.Ftyp("avif"),
            ImageBytes.Meta(
                ImageBytes.Pitm(1),
                ImageBytes.Iinf(itemInfoEntries),
                ImageBytes.Box("iprp", ImageBytes.Box("ipco", properties), associations),
                references,
                IlocBox(1, 0x44, 0x00, ImageBytes.BigEndian16((ushort)itemData.Length), ImageBytes.Concat([.. locations])),
                ImageBytes.Box("idat", ImageBytes.Concat([.. itemData.Select(item => item.Data)]))
            )
        );
    }

    // An iloc box written field by field: offset and length sizes in the high and low half of the first size byte, base offset
    // and index sizes in those of the second.
    private static byte[] IlocBox(byte version, byte sizes, byte baseAndIndexSizes, params byte[][] fields)
        => ImageBytes.FullBox("iloc", version, [sizes, baseAndIndexSizes], ImageBytes.Concat(fields));

    // A 100 x 100 primary item 1 with a visible thumbnail, item 2, of the given type and side.
    private static byte[] ThumbnailHeif(string thumbnailType, uint thumbnailSide) => ImageBytes.Concat(
        ImageBytes.Ftyp("heic"),
        ImageBytes.Meta(
            ImageBytes.Pitm(1),
            ImageBytes.Iinf(ImageBytes.Infe(1, "hvc1"), ImageBytes.Infe(2, thumbnailType)),
            ImageBytes.Box(
                "iprp",
                ImageBytes.Box("ipco", ImageBytes.Ispe(100, 100), ImageBytes.Ispe(thumbnailSide, thumbnailSide)),
                ImageBytes.Ipma(ImageBytes.IpmaEntry(1, 0x81), ImageBytes.IpmaEntry(2, 0x82))
            ),
            ImageBytes.Iref(false, ImageBytes.ItemReference("thmb", false, 2, 1))
        )
    );

    // A 4 x 2 run-length BMP: RLE8 at 8 bits per pixel or RLE4 at 4, with its pixel stream right after the 54-byte header.
    private static byte[] RunLengthBmp(bool isFourBit, byte[] pixels, ushort? bitsPerPixel = null, int height = 2)
    {
        byte[] content = ImageBytes.Concat(ImageBytes.Bmp(4, height), pixels);

        ImageBytes.LittleEndian16(bitsPerPixel ?? (ushort)(isFourBit ? 4 : 8)).CopyTo(content, 28);
        ImageBytes.LittleEndian32(isFourBit ? 2u : 1u).CopyTo(content, 30);

        return content;
    }

    // A 4 x 2 BMP with a version 5 header, 24 bytes of pixels and an embedded profile at an offset from the DIB header.
    private static byte[] EmbeddedProfileBmp(uint profileOffset, uint profileSize)
    {
        byte[] header = ImageBytes.Concat(ImageBytes.Bmp(4, 2), new byte[84]);

        ImageBytes.LittleEndian32(138).CopyTo(header, 10);
        ImageBytes.LittleEndian32(124).CopyTo(header, 14);
        ImageBytes.LittleEndian32(0x4D424544).CopyTo(header, 70);
        ImageBytes.LittleEndian32(profileOffset).CopyTo(header, 126);
        ImageBytes.LittleEndian32(profileSize).CopyTo(header, 130);

        return ImageBytes.Concat(header, new byte[24]);
    }

    // A 24-bit BMP with its rows of pixels, each padded to a multiple of 4 bytes, and the bytes after them.
    private static byte[] BmpWithPixels(int width, int height, byte[] trailing)
        => ImageBytes.Concat(ImageBytes.Bmp(width, height), new byte[(width * 24 + 31) / 32 * 4 * height], trailing);

    // A Huffman table with its class and identifier byte, the code counts per length from the longest length down, and a zero
    // value per code.
    private static byte[] HuffmanTable(byte classAndId, int codeCount)
    {
        var counts = new byte[16];
        int remaining = codeCount;

        for (int length = 15; length >= 0 && remaining > 0; length--)
        {
            counts[length] = (byte)Math.Min(remaining, 255);
            remaining -= counts[length];
        }

        return ImageBytes.Concat([classAndId], counts, new byte[codeCount]);
    }

    // The introducer and 11-byte block of a GIF application extension with the identifier and authentication code.
    private static byte[] GifApplicationBlock(string identifier) => ImageBytes.Concat([0x21, 0xFF, 11], ImageBytes.Ascii(identifier));

    // A GIF image descriptor of 65535 x 65535 at the origin, with no local color table.
    private static byte[] GifHiddenDescriptor() => [0x2C, 0, 0, 0, 0, 0xFF, 0xFF, 0xFF, 0xFF, 0];

    // A comment of one 64-byte sub-block. A decoder that reads a sub-block chain from its introducer 0x21 skips 34 bytes and
    // lands on a 0 byte in the data, the terminator of that chain, which an image descriptor follows.
    private static byte[] GifCommentHidingADescriptor()
    {
        var data = new byte[64];

        GifHiddenDescriptor().CopyTo(data, 32);

        return ImageBytes.Concat([0x21, 0xFE, 64], data, [0]);
    }

    private static ImageDimensionRange Size(int width, int height) => new(width, height, width, height);

    private static Task<ImageDimensionRange?> ReadAsync(byte[] content)
        => ImageDimensionsReader.TryReadAsync(FileUpload.Create(content), TestContext.Current.CancellationToken);
}
