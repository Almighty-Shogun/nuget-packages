using System.Text;
using System.Buffers.Binary;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Checks that a BMP upload holds no second image after its pixel data, which a decoder such as ImageMagick reads too.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
internal static class BmpTrailingImageReader
{
    /// <summary>
    /// The <c>MBED</c> color space value of a version 5 header whose ICC profile is embedded in the file.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private const uint _embeddedProfile = 0x4D424544;

    /// <summary>
    /// The magic numbers that make a decoder read another bitmap after the pixel data.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static readonly string[] _bitmapMagics = ["BA", "BM", "IC", "PI", "CI", "CP"];

    /// <summary>
    /// Determines whether no BMP magic number follows the data of the first image, where ImageMagick reads the next one.
    /// </summary>
    ///
    /// <param name="stream">The upload stream.</param>
    /// <param name="length">The upload length.</param>
    /// <param name="header">The bytes already read from the start of the file, holding a valid BMP header.</param>
    /// <param name="cancellationToken">The cancellation token for the read operation.</param>
    ///
    /// <returns>
    /// <c>true</c> if the two bytes after the pixel data, or after an embedded ICC profile that follows it and ends within the
    /// file, are no magic number or lie past the end of the file, or, for a compression whose end is unknown, no bytes follow
    /// the header and the pixel data offset; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <exception cref="IOException">
    /// The file could not be read.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Run-length pixel data must end within <paramref name="header"/>. A seekable stream that is not
    /// <paramref name="length"/> bytes long gives <c>false</c>. Seeks to the two bytes when they lie past
    /// <paramref name="header"/>; a stream that cannot seek then gives <c>false</c>.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public static async Task<bool> HasNoTrailingImageAsync(Stream stream, long length, byte[] header, CancellationToken cancellationToken)
    {
        if (stream.CanSeek && stream.Length != length)
            return false;

        uint dibHeaderSize = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(14, 4));
        uint compression = dibHeaderSize >= 40 ? BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(30, 4)) : 0;

        long position;

        if (compression is 1 or 2)
        {
            if (!TryFindRunLengthEnd(header, out position))
                return false;
        }
        else if (TryGetPixelDataEnd(header, compression, out Int128 end))
        {
            // A decoder stops with an error when the file is shorter than its pixel data, so no image can follow.
            if (end > length)
                return true;

            position = (long)end;
        }
        else
        {
            return length <= GetPixelDataStart(header);
        }

        if (!TrySkipEmbeddedProfile(header, length, ref position))
            return false;

        if (position + 2 > length)
            return true;

        var magic = new byte[2];

        if (position + 2 <= header.Length)
        {
            Array.Copy(header, position, magic, 0, 2);
        }
        else
        {
            if (!stream.CanSeek)
                return false;

            stream.Seek(position, SeekOrigin.Begin);

            if (await stream.ReadAtLeastAsync(magic, 2, false, cancellationToken) < 2)
                return false;
        }

        return !IsBitmapMagic(magic);
    }

    /// <summary>
    /// Attempts to compute the end of uncompressed pixel data: the start of the pixel data plus the row size times the row count.
    /// </summary>
    ///
    /// <param name="header">The bytes from the start of the file, holding a valid BMP header.</param>
    /// <param name="compression">The compression of the DIB header, or 0 for a header without one.</param>
    /// <param name="end">The offset of the first byte after the pixel data when successful.</param>
    ///
    /// <returns>
    /// <c>true</c> if the bitmap is uncompressed or uses bit fields, so each row has a fixed size, the header holds its bits per
    /// pixel, and an OS/2 core header has a width and height from 1 to 32767; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <remarks>
    /// A row holds <c>width * bitsPerPixel</c> bits rounded up to a multiple of 32.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryGetPixelDataEnd(byte[] header, uint compression, out Int128 end)
    {
        end = 0;

        if (compression is not (0 or 3 or 6))
            return false;

        uint dibHeaderSize = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(14, 4));

        long width;
        long height;
        int bitsPerPixel;

        if (dibHeaderSize is 12)
        {
            width = BinaryPrimitives.ReadInt16LittleEndian(header.AsSpan(18, 2));
            height = BinaryPrimitives.ReadInt16LittleEndian(header.AsSpan(20, 2));
            bitsPerPixel = BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(24, 2));

            if (width <= 0 || height <= 0)
                return false;
        }
        else
        {
            if (header.Length < 30)
                return false;

            width = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(18, 4));
            height = Math.Abs((long)BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(22, 4)));
            bitsPerPixel = BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(28, 2));
        }

        Int128 rowSize = ((Int128)width * bitsPerPixel + 31) / 32 * 4;

        end = GetPixelDataStart(header) + rowSize * height;

        return true;
    }

    /// <summary>
    /// Attempts to find where ImageMagick stops reading run-length pixel data, by walking its opcodes as its decoder does.
    /// </summary>
    ///
    /// <param name="header">The bytes from the start of the file, holding a valid BMP header with compression 1 or 2.</param>
    /// <param name="end">The offset where the decoder reads the next magic number when successful.</param>
    ///
    /// <returns>
    /// <c>true</c> if the bits per pixel match the compression, the height is positive, and the decoder stops within
    /// <paramref name="header"/>; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <remarks>
    /// The decoder stops at an end-of-bitmap escape, or when all rows or all pixels are done and then reads two more bytes.
    /// Encoded and absolute runs are cut at the last pixel, and an absolute run is padded to a 16-bit boundary.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryFindRunLengthEnd(byte[] header, out long end)
    {
        end = 0;

        if (header.Length < 34)
            return false;

        bool isFourBit = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(30, 4)) is 2;
        int bitsPerPixel = BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(28, 2));
        long columns = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(18, 4));
        long rows = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(22, 4));

        if (bitsPerPixel != (isFourBit ? 4 : 8) || rows <= 0)
            return false;

        long offset = GetPixelDataStart(header);
        long pixelCount = columns * rows;
        long pixel = 0;
        long column = 0;
        long row = 0;

        while (row < rows && pixel < pixelCount)
        {
            if (!TryReadByte(header, ref offset, out int count))
                return false;

            if (count > 0)
            {
                long run = Math.Min(count, pixelCount - pixel);

                if (!TryReadByte(header, ref offset, out _))
                    return false;

                pixel += run;
                column += run;

                continue;
            }

            if (!TryReadByte(header, ref offset, out int escape))
                return false;

            switch (escape)
            {
                case 0:
                    column = 0;
                    row++;
                    pixel = row * columns;
                    break;
                case 1:
                    end = offset;

                    return true;
                case 2:
                {
                    if (!TryReadByte(header, ref offset, out int columnDelta) || !TryReadByte(header, ref offset, out int rowDelta))
                        return false;

                    column += columnDelta;
                    row += rowDelta;

                    long rowStart = row * columns;

                    pixel = row >= rows || column >= pixelCount - rowStart ? pixelCount : rowStart + column;
                    break;
                }
                default:
                {
                    long literal = Math.Min(escape, pixelCount - pixel);
                    long literalBytes = isFourBit ? (literal + 1) / 2 : literal;
                    bool hasPad = isFourBit ? (literal & 0x03) is 1 or 2 : (literal & 0x01) is 1;

                    offset += literalBytes + (hasPad ? 1 : 0);

                    if (offset > header.Length)
                        return false;

                    pixel += literal;
                    column += literal;

                    break;
                }
            }
        }

        // Without an end-of-bitmap escape, the decoder reads two more bytes, normally that escape, and ignores them.
        end = offset + 2;

        return true;
    }

    /// <summary>
    /// Attempts to move past an embedded ICC profile that ImageMagick reads after the pixel data of a version 5 header.
    /// </summary>
    ///
    /// <param name="header">The bytes from the start of the file, holding a valid BMP header.</param>
    /// <param name="length">The upload length.</param>
    /// <param name="position">The position after the pixel data, moved to the end of a profile that starts at or after it.</param>
    ///
    /// <returns>
    /// <c>true</c> if the header has no embedded profile, the profile starts before <paramref name="position"/>, or it ends
    /// within the file; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <remarks>
    /// The decoder reads a profile whose color space is <c>MBED</c>, whose offset is positive and whose size is at least 4.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TrySkipEmbeddedProfile(byte[] header, long length, ref long position)
    {
        if (BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(14, 4)) < 124)
            return true;

        if (header.Length < 134)
            return false;

        uint colorSpace = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(70, 4));
        uint profileOffset = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(126, 4));
        uint profileSize = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(130, 4));

        if (colorSpace is not _embeddedProfile || profileOffset is 0 || profileSize < 4)
            return true;

        long profileStart = 14L + profileOffset;

        // The decoder skips a profile behind the pixel data, and a profile past the end of the file is ambiguous.
        if (profileStart < position)
            return true;

        if (profileStart + profileSize > length)
            return false;

        position = profileStart + profileSize;

        return true;
    }

    /// <summary>
    /// Attempts to read one byte within the header bytes and move the offset past it.
    /// </summary>
    ///
    /// <param name="header">The bytes from the start of the file.</param>
    /// <param name="offset">The byte offset, moved past the byte when successful.</param>
    /// <param name="value">The byte when successful.</param>
    ///
    /// <returns><c>true</c> if the byte lies within <paramref name="header"/>; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadByte(byte[] header, ref long offset, out int value)
    {
        value = 0;

        if (offset >= header.Length)
            return false;

        value = header[offset];
        offset++;

        return true;
    }

    /// <summary>
    /// Gets the offset where a decoder starts to read the pixel data: the larger of the end of the DIB header and the pixel data
    /// offset.
    /// </summary>
    ///
    /// <param name="header">The bytes from the start of the file, holding a valid BMP header.</param>
    ///
    /// <returns>The offset in bytes.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static long GetPixelDataStart(byte[] header)
    {
        uint dibHeaderSize = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(14, 4));
        uint pixelDataOffset = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(10, 4));

        return Math.Max(14L + dibHeaderSize, pixelDataOffset);
    }

    /// <summary>
    /// Determines whether two bytes are a BMP magic number that makes a decoder read another bitmap, in any letter case.
    /// </summary>
    ///
    /// <param name="magic">The two bytes.</param>
    ///
    /// <returns>
    /// <c>true</c> if the bytes match a value of <see cref="_bitmapMagics"/> in any letter case; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool IsBitmapMagic(byte[] magic)
        => _bitmapMagics.Any(bitmapMagic => Ascii.EqualsIgnoreCase(magic, bitmapMagic));
}
