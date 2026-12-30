using System.Text;
using System.Buffers.Binary;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

// Builds the smallest byte sequences each image reader accepts, so a test can change one field and see the reader react.
internal static class ImageBytes
{
    public const int SampleWidth = 7;

    public const int SampleHeight = 5;

    // Every format the signature check and the dimension reader support, each SampleWidth x SampleHeight.
    public static byte[] Sample(string format) => format switch
    {
        "png" => Png(SampleWidth, SampleHeight),
        "gif87a" => Gif(SampleWidth, SampleHeight, "87a"),
        "gif89a" => Gif(SampleWidth, SampleHeight),
        "jpeg" => Jpeg(SampleWidth, SampleHeight),
        "jpeg-progressive" => Jpeg(SampleWidth, SampleHeight, 0xC2),
        "webp-lossy" => WebPLossy(SampleWidth, SampleHeight),
        "webp-lossless" => WebPLossless(SampleWidth, SampleHeight),
        "webp-extended" => WebPExtended(SampleWidth, SampleHeight),
        "bmp" => Bmp(SampleWidth, SampleHeight),
        "bmp-core" => BmpCore(SampleWidth, SampleHeight),
        "tiff-little-endian" => Tiff(true, SampleWidth, SampleHeight),
        "tiff-big-endian" => Tiff(false, SampleWidth, SampleHeight),
        "ico" => Icon(new IconImage(SampleWidth, SampleHeight, Png(SampleWidth, SampleHeight))),
        "avif" or "avis" or "heic" or "heix" or "heim" or "heis" or "hevc" or "mif1" or "msf1"
            => Heif(format, SampleWidth, SampleHeight),
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unknown sample format.")
    };

    public static byte[] Png(int width, int height) => Concat(
        [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A],
        BigEndian32(13),
        Ascii("IHDR"),
        BigEndian32((uint)width),
        BigEndian32((uint)height),
        [8, 6, 0, 0, 0],
        BigEndian32(0)
    );

    public static byte[] Gif(int width, int height, string version = "89a") => Concat(
        Ascii("GIF" + version),
        LittleEndian16((ushort)width),
        LittleEndian16((ushort)height),
        [0, 0, 0, 0x3B]
    );

    // An animated GIF89a with a global color table of 2 colors and a looping extension, the frames and the trailer.
    public static byte[] GifAnimation(int width, int height, params byte[][] frames) => Concat(
        Ascii("GIF89a"),
        LittleEndian16((ushort)width),
        LittleEndian16((ushort)height),
        [0x80, 0, 0],
        new byte[6],
        [0x21, 0xFF, 11],
        Ascii("NETSCAPE2.0"),
        [3, 1, 0, 0, 0],
        Concat(frames),
        [0x3B]
    );

    // A graphic control extension and an image descriptor with a local color table of 4 colors, and LZW data for every pixel
    // unless other image data is given.
    public static byte[] GifFrame(int left, int top, int width, int height, byte[]? imageData = null) => Concat(
        [0x21, 0xF9, 4, 0, 10, 0, 0, 0],
        [0x2C],
        LittleEndian16((ushort)left),
        LittleEndian16((ushort)top),
        LittleEndian16((ushort)width),
        LittleEndian16((ushort)height),
        [0x81],
        new byte[12],
        imageData ?? GifImageData(2, new byte[width * height])
    );

    // GIF image data: the LZW minimum code size, the LZW codes of the pixels in sub-blocks and the block terminator. The codes
    // widen when the decoder's table reaches the next power of two, and a clear code starts a new table when it is full, unless
    // the clear is deferred and the full table stays in use.
    public static byte[] GifImageData(byte minimumCodeSize, byte[] pixels, int subBlockSize = 255, bool isClearDeferred = false)
    {
        var writer = new GifCodeWriter(minimumCodeSize);
        var table = new Dictionary<(int Prefix, byte Suffix), int>();
        int clearCode = 1 << minimumCodeSize;
        int nextCode = clearCode + 2;
        int prefix = pixels[0];

        writer.WriteClear();

        foreach (byte pixel in pixels.Skip(1))
        {
            if (table.TryGetValue((prefix, pixel), out int code))
            {
                prefix = code;

                continue;
            }

            writer.Write(prefix);

            if (nextCode < 4096)
            {
                table[(prefix, pixel)] = nextCode++;
            }
            else if (!isClearDeferred)
            {
                writer.WriteClear();
                table.Clear();
                nextCode = clearCode + 2;
            }

            prefix = pixel;
        }

        writer.Write(prefix);
        writer.Write(clearCode + 1);

        return Concat([minimumCodeSize], GifSubBlocks(writer.ToArray(), subBlockSize));
    }

    // A chain of GIF data sub-blocks of at most the given size, and the block terminator.
    public static byte[] GifSubBlocks(byte[] data, int subBlockSize = 255) => Concat(
        Concat(data.Chunk(subBlockSize).Select(block => Concat([(byte)block.Length], block)).ToArray()),
        [0]
    );

    public static byte[] Jpeg(int width, int height, byte frameMarker = 0xC0) => Concat(
        [0xFF, 0xD8],
        JpegSegment(0xE0, Concat(Ascii("JFIF\0"), [1, 1, 0, 0, 1, 0, 1, 0, 0])),
        JpegSegment(frameMarker, Concat([8], BigEndian16((ushort)height), BigEndian16((ushort)width), [1, 1, 0x11, 0])),
        [0xFF, 0xD9]
    );

    // A marker followed by its length (which counts the two length bytes) and its data.
    public static byte[] JpegSegment(byte marker, byte[] data)
        => Concat([0xFF, marker], BigEndian16((ushort)(data.Length + 2)), data);

    public static byte[] WebPLossy(int width, int height) => WebP(Vp8(width, height));

    public static byte[] WebPLossless(int width, int height) => WebP(Vp8L(width, height));

    // A still image: a VP8X canvas followed by a lossless image chunk of the same size.
    public static byte[] WebPExtended(int width, int height) => WebP(Vp8X(width, height), Vp8L(width, height));

    public static byte[] Vp8L(int width, int height)
    {
        int storedWidth = width - 1;
        int storedHeight = height - 1;

        return WebPChunk("VP8L", [
            0x2F,
            (byte)(storedWidth & 0xFF),
            (byte)(((storedWidth >> 8) & 0x3F) | ((storedHeight & 0x03) << 6)),
            (byte)((storedHeight >> 2) & 0xFF),
            (byte)((storedHeight >> 10) & 0x0F)
        ]);
    }

    public static byte[] Vp8(int width, int height)
        => WebPChunk("VP8 ", Concat([0, 0, 0, 0x9D, 0x01, 0x2A], LittleEndian16((ushort)width), LittleEndian16((ushort)height)));

    // A VP8X canvas chunk; flag 0x02 marks an animation.
    public static byte[] Vp8X(int width, int height, byte flags = 0)
        => WebPChunk("VP8X", Concat([flags, 0, 0, 0], LittleEndian24(width - 1), LittleEndian24(height - 1)));

    // An animation frame at twice the stored offsets, with a zero duration and flags, holding the frame's image chunks.
    public static byte[] Anmf(int halfLeft, int halfTop, int width, int height, params byte[][] imageChunks) => WebPChunk(
        "ANMF",
        Concat(
            LittleEndian24(halfLeft),
            LittleEndian24(halfTop),
            LittleEndian24(width - 1),
            LittleEndian24(height - 1),
            new byte[4],
            Concat(imageChunks)
        )
    );

    // An animated WebP whose canvas holds the frames, with an ANIM chunk of a zero background and loop count.
    public static byte[] WebPAnimation(int width, int height, params byte[][] frames)
        => WebP([Vp8X(width, height, 0x02), WebPChunk("ANIM", new byte[6]), .. frames]);

    public static byte[] WebP(params byte[][] chunks)
    {
        byte[] body = Concat(chunks);

        return Concat(Ascii("RIFF"), LittleEndian32((uint)(body.Length + 4)), Ascii("WEBP"), body);
    }

    // A RIFF chunk, padded to an even length as RIFF requires.
    public static byte[] WebPChunk(string type, byte[] data)
        => Concat(Ascii(type), LittleEndian32((uint)data.Length), data, data.Length % 2 is 1 ? [0] : []);

    public static byte[] Bmp(int width, int height) => Concat(
        Ascii("BM"),
        LittleEndian32(54),
        LittleEndian32(0),
        LittleEndian32(54),
        LittleEndian32(40),
        LittleEndian32((uint)width),
        LittleEndian32((uint)height),
        LittleEndian16(1),
        LittleEndian16(24),
        new byte[24]
    );

    public static byte[] BmpCore(int width, int height) => Concat(
        Ascii("BM"),
        LittleEndian32(26),
        LittleEndian32(0),
        LittleEndian32(26),
        LittleEndian32(12),
        LittleEndian16((ushort)width),
        LittleEndian16((ushort)height),
        LittleEndian16(1),
        LittleEndian16(24)
    );

    public static byte[] Tiff(bool isLittleEndian, int width, int height) => Concat(
        TiffHeader(isLittleEndian, 8),
        TiffDirectory(
            isLittleEndian,
            TiffEntry(isLittleEndian, 256, 3, 1, (uint)width),
            TiffEntry(isLittleEndian, 257, 3, 1, (uint)height)
        )
    );

    // Each page is a two-entry directory of 30 bytes, chained in order from offset 8.
    public static byte[] TiffPages(bool isLittleEndian, params ImageDimensions[] pages)
    {
        var directories = new byte[pages.Length][];

        for (var i = 0; i < pages.Length; i++)
        {
            uint nextOffset = i == pages.Length - 1 ? 0 : (uint)(8 + (i + 1) * 30);

            directories[i] = TiffDirectoryLinkedTo(
                isLittleEndian,
                nextOffset,
                TiffEntry(isLittleEndian, 256, 4, 1, (uint)pages[i].Width),
                TiffEntry(isLittleEndian, 257, 4, 1, (uint)pages[i].Height)
            );
        }

        return Concat(TiffHeader(isLittleEndian, 8), Concat(directories));
    }

    public static byte[] TiffHeader(bool isLittleEndian, uint directoryOffset) => isLittleEndian
        ? Concat([0x49, 0x49, 0x2A, 0x00], LittleEndian32(directoryOffset))
        : Concat([0x4D, 0x4D, 0x00, 0x2A], BigEndian32(directoryOffset));

    public static byte[] TiffDirectory(bool isLittleEndian, params byte[][] entries) => TiffDirectoryLinkedTo(isLittleEndian, 0, entries);

    // A directory whose last four bytes point at the next directory; 0 ends the chain.
    public static byte[] TiffDirectoryLinkedTo(bool isLittleEndian, uint nextOffset, params byte[][] entries)
        => Concat(TiffUInt16(isLittleEndian, (ushort)entries.Length), Concat(entries), TiffUInt32(isLittleEndian, nextOffset));

    // Type 3 (SHORT) stores its value in the first two of the four value bytes; type 4 (LONG) and others use all four.
    public static byte[] TiffEntry(bool isLittleEndian, ushort tag, ushort type, uint count, uint value) => Concat(
        TiffUInt16(isLittleEndian, tag),
        TiffUInt16(isLittleEndian, type),
        TiffUInt32(isLittleEndian, count),
        type is 3 ? Concat(TiffUInt16(isLittleEndian, (ushort)value), [0, 0]) : TiffUInt32(isLittleEndian, value)
    );

    // An icon directory followed by its images, each entry pointing at its own image.
    public static byte[] Icon(params IconImage[] images)
    {
        var offset = 6 + images.Length * 16;
        var entries = new byte[images.Length][];

        for (var i = 0; i < images.Length; i++)
        {
            entries[i] = IconEntry(images[i].Width, images[i].Height, (uint)images[i].Content.Length, (uint)offset);
            offset += images[i].Content.Length;
        }

        return Concat(IconDirectory(entries), Concat([.. images.Select(image => image.Content)]));
    }

    public static byte[] IconDirectory(params byte[][] entries)
        => Concat([0x00, 0x00, 0x01, 0x00], LittleEndian16((ushort)entries.Length), Concat(entries));

    // A directory entry: a width or height byte of 0 means 256 pixels or more.
    public static byte[] IconEntry(byte width, byte height, uint size, uint offset)
        => Concat([width, height, 0, 0], LittleEndian16(1), LittleEndian16(32), LittleEndian32(size), LittleEndian32(offset));

    // The BITMAPINFOHEADER of an icon image; its height counts the AND mask too, so it is twice the image height.
    public static byte[] IconBitmap(int width, int storedHeight) => Concat(
        LittleEndian32(40),
        LittleEndian32((uint)width),
        LittleEndian32((uint)storedHeight),
        LittleEndian16(1),
        LittleEndian16(32),
        new byte[24]
    );

    public static byte[] Heif(string brand, int width, int height) => Concat(
        Ftyp(brand),
        Meta(
            Pitm(1),
            Iinf(Infe(1, brand.StartsWith("avi") ? "av01" : "hvc1")),
            Box("iprp", Box("ipco", Ispe((uint)width, (uint)height)), Ipma(IpmaEntry(1, 0x81)))
        )
    );

    public static byte[] Ftyp(string majorBrand, params string[] compatibleBrands)
        => Box("ftyp", Ascii(majorBrand), BigEndian32(0), Concat([.. compatibleBrands.Select(Ascii)]));

    public static byte[] Meta(params byte[][] children) => FullBox("meta", 0, children);

    public static byte[] Pitm(ushort itemId) => FullBox("pitm", 0, BigEndian16(itemId));

    public static byte[] Iinf(params byte[][] entries) => FullBox("iinf", 0, BigEndian16((ushort)entries.Length), Concat(entries));

    // An item info entry of version 2 with an empty item name; flag 1 hides the item.
    public static byte[] Infe(ushort itemId, string itemType, bool isHidden = false)
        => Box("infe", [2, 0, 0, (byte)(isHidden ? 1 : 0)], BigEndian16(itemId), BigEndian16(0), Ascii(itemType), [0]);

    // An item location box of version 1 with 4-byte offsets and lengths, no base offset, and one extent for the item.
    public static byte[] Iloc(ushort itemId, ushort constructionMethod, uint offset, uint length) => FullBox(
        "iloc",
        1,
        [0x44, 0x00],
        BigEndian16(1),
        BigEndian16(itemId),
        BigEndian16(constructionMethod),
        BigEndian16(0),
        BigEndian16(1),
        BigEndian32(offset),
        BigEndian32(length)
    );

    // ImageGrid data of rows by columns cells, one row of two by default; flag 1 selects 32-bit output sizes.
    public static byte[] Grid(uint width, uint height, bool hasLargeFields = false, int rows = 1, int columns = 2) => Concat(
        [0, (byte)(hasLargeFields ? 1 : 0), (byte)(rows - 1), (byte)(columns - 1)],
        DerivedImageSize(width, height, hasLargeFields)
    );

    // ImageOverlay data with a zero canvas fill value; flag 1 selects 32-bit output sizes.
    public static byte[] Overlay(uint width, uint height, bool hasLargeFields = false)
        => Concat([0, (byte)(hasLargeFields ? 1 : 0)], new byte[8], DerivedImageSize(width, height, hasLargeFields));

    // An item reference box of version 0 with 16-bit item IDs, or of version 1 with 32-bit ones.
    public static byte[] Iref(bool hasWideIds, params byte[][] references) => FullBox("iref", (byte)(hasWideIds ? 1 : 0), references);

    // A dimg reference with 16-bit item IDs from a derived item to its inputs.
    public static byte[] Dimg(uint fromItemId, params uint[] toItemIds) => ItemReference("dimg", false, fromItemId, toItemIds);

    public static byte[] ItemReference(string type, bool hasWideIds, uint fromItemId, params uint[] toItemIds)
    {
        byte[] ItemId(uint itemId) => hasWideIds ? BigEndian32(itemId) : BigEndian16((ushort)itemId);

        return Box(type, ItemId(fromItemId), BigEndian16((ushort)toItemIds.Length), Concat([.. toItemIds.Select(ItemId)]));
    }

    // A clean aperture of widthN/widthD by heightN/heightD pixels, moved from the centre by the offset fractions.
    public static byte[] Clap(
        uint widthN,
        uint widthD,
        uint heightN,
        uint heightD,
        int horizontalOffsetN = 0,
        uint horizontalOffsetD = 1,
        int verticalOffsetN = 0,
        uint verticalOffsetD = 1
    ) => Box(
        "clap",
        BigEndian32(widthN),
        BigEndian32(widthD),
        BigEndian32(heightN),
        BigEndian32(heightD),
        BigEndian32((uint)horizontalOffsetN),
        BigEndian32(horizontalOffsetD),
        BigEndian32((uint)verticalOffsetN),
        BigEndian32(verticalOffsetD)
    );

    public static byte[] Ispe(uint width, uint height) => FullBox("ispe", 0, BigEndian32(width), BigEndian32(height));

    public static byte[] Ipma(params byte[][] entries) => FullBox("ipma", 0, BigEndian32((uint)entries.Length), Concat(entries));

    // An association entry with one-byte property indices; bit 7 of an index marks the property essential.
    public static byte[] IpmaEntry(ushort itemId, params byte[] propertyIndices)
        => Concat(BigEndian16(itemId), [(byte)propertyIndices.Length], propertyIndices);

    public static byte[] Box(string type, params byte[][] content)
    {
        byte[] body = Concat(content);

        return Concat(BigEndian32((uint)(body.Length + 8)), Ascii(type), body);
    }

    public static byte[] FullBox(string type, byte version, params byte[][] content)
        => Box(type, [version, 0, 0, 0], Concat(content));

    // A box header with size 1, so the real size follows as a 64-bit value; the box has no content of its own.
    public static byte[] LargeBoxHeader(string type, ulong size) => Concat(BigEndian32(1), Ascii(type), BigEndian64(size));

    public static byte[] Concat(params byte[][] parts) => [.. parts.SelectMany(part => part)];

    public static byte[] Ascii(string text) => Encoding.ASCII.GetBytes(text);

    public static byte[] BigEndian16(ushort value)
    {
        var bytes = new byte[2];

        BinaryPrimitives.WriteUInt16BigEndian(bytes, value);

        return bytes;
    }

    public static byte[] BigEndian32(uint value)
    {
        var bytes = new byte[4];

        BinaryPrimitives.WriteUInt32BigEndian(bytes, value);

        return bytes;
    }

    public static byte[] BigEndian64(ulong value)
    {
        var bytes = new byte[8];

        BinaryPrimitives.WriteUInt64BigEndian(bytes, value);

        return bytes;
    }

    public static byte[] LittleEndian16(ushort value)
    {
        var bytes = new byte[2];

        BinaryPrimitives.WriteUInt16LittleEndian(bytes, value);

        return bytes;
    }

    public static byte[] LittleEndian32(uint value)
    {
        var bytes = new byte[4];

        BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);

        return bytes;
    }

    private static byte[] DerivedImageSize(uint width, uint height, bool hasLargeFields) => hasLargeFields
        ? Concat(BigEndian32(width), BigEndian32(height))
        : Concat(BigEndian16((ushort)width), BigEndian16((ushort)height));

    private static byte[] LittleEndian24(int value) => [(byte)(value & 0xFF), (byte)((value >> 8) & 0xFF), (byte)((value >> 16) & 0xFF)];

    private static byte[] TiffUInt16(bool isLittleEndian, ushort value) => isLittleEndian ? LittleEndian16(value) : BigEndian16(value);

    private static byte[] TiffUInt32(bool isLittleEndian, uint value) => isLittleEndian ? LittleEndian32(value) : BigEndian32(value);
}
