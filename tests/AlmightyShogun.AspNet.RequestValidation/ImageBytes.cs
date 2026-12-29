using System.Text;
using System.Buffers.Binary;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

// Builds the smallest byte sequences each image reader accepts, so a test can change one field and see the reader react.
public static class ImageBytes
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
        "ico" => Icon(IconEntry(SampleWidth, SampleHeight)),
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

    public static byte[] Jpeg(int width, int height, byte frameMarker = 0xC0) => Concat(
        [0xFF, 0xD8],
        JpegSegment(0xE0, Concat(Ascii("JFIF\0"), [1, 1, 0, 0, 1, 0, 1, 0, 0])),
        JpegSegment(frameMarker, Concat([8], BigEndian16((ushort)height), BigEndian16((ushort)width), [1, 1, 0x11, 0])),
        [0xFF, 0xD9]
    );

    // A marker followed by its length (which counts the two length bytes) and its data.
    public static byte[] JpegSegment(byte marker, byte[] data)
        => Concat([0xFF, marker], BigEndian16((ushort)(data.Length + 2)), data);

    public static byte[] WebPLossy(int width, int height) => WebP(WebPChunk(
        "VP8 ",
        Concat([0, 0, 0, 0x9D, 0x01, 0x2A], LittleEndian16((ushort)width), LittleEndian16((ushort)height))
    ));

    public static byte[] WebPLossless(int width, int height)
    {
        int storedWidth = width - 1;
        int storedHeight = height - 1;

        return WebP(WebPChunk("VP8L", [
            0x2F,
            (byte)(storedWidth & 0xFF),
            (byte)(((storedWidth >> 8) & 0x3F) | ((storedHeight & 0x03) << 6)),
            (byte)((storedHeight >> 2) & 0xFF),
            (byte)((storedHeight >> 10) & 0x0F)
        ]));
    }

    public static byte[] WebPExtended(int width, int height)
        => WebP(WebPChunk("VP8X", Concat([0, 0, 0, 0], LittleEndian24(width - 1), LittleEndian24(height - 1))));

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

    public static byte[] TiffHeader(bool isLittleEndian, uint directoryOffset) => isLittleEndian
        ? Concat([0x49, 0x49, 0x2A, 0x00], LittleEndian32(directoryOffset))
        : Concat([0x4D, 0x4D, 0x00, 0x2A], BigEndian32(directoryOffset));

    public static byte[] TiffDirectory(bool isLittleEndian, params byte[][] entries)
        => Concat(TiffUInt16(isLittleEndian, (ushort)entries.Length), Concat(entries), TiffUInt32(isLittleEndian, 0));

    // Type 3 (SHORT) stores its value in the first two of the four value bytes; type 4 (LONG) and others use all four.
    public static byte[] TiffEntry(bool isLittleEndian, ushort tag, ushort type, uint count, uint value) => Concat(
        TiffUInt16(isLittleEndian, tag),
        TiffUInt16(isLittleEndian, type),
        TiffUInt32(isLittleEndian, count),
        type is 3 ? Concat(TiffUInt16(isLittleEndian, (ushort)value), [0, 0]) : TiffUInt32(isLittleEndian, value)
    );

    public static byte[] Icon(params byte[][] entries)
        => Concat([0x00, 0x00, 0x01, 0x00], LittleEndian16((ushort)entries.Length), Concat(entries));

    // A directory entry: a width or height byte of 0 means 256 pixels.
    public static byte[] IconEntry(byte width, byte height)
        => Concat([width, height, 0, 0], LittleEndian16(1), LittleEndian16(32), LittleEndian32(0), LittleEndian32(22));

    public static byte[] Heif(string brand, int width, int height) => Concat(
        Ftyp(brand),
        Meta(Pitm(1), Box("iprp", Box("ipco", Ispe((uint)width, (uint)height)), Ipma(IpmaEntry(1, 0x81))))
    );

    public static byte[] Ftyp(string majorBrand, params string[] compatibleBrands)
        => Box("ftyp", Ascii(majorBrand), BigEndian32(0), Concat([.. compatibleBrands.Select(Ascii)]));

    public static byte[] Meta(params byte[][] children) => FullBox("meta", 0, children);

    public static byte[] Pitm(ushort itemId) => FullBox("pitm", 0, BigEndian16(itemId));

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

    private static byte[] LittleEndian24(int value) => [(byte)(value & 0xFF), (byte)((value >> 8) & 0xFF), (byte)((value >> 16) & 0xFF)];

    private static byte[] TiffUInt16(bool isLittleEndian, ushort value) => isLittleEndian ? LittleEndian16(value) : BigEndian16(value);

    private static byte[] TiffUInt32(bool isLittleEndian, uint value) => isLittleEndian ? LittleEndian32(value) : BigEndian32(value);
}
