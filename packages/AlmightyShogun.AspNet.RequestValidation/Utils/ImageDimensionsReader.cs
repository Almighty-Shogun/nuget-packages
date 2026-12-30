using System.Text;
using System.Buffers.Binary;
using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Reads PNG, GIF, JPEG, WebP, BMP, TIFF, ICO, AVIF and HEIC/HEIF image dimensions without decoding image data.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal static class ImageDimensionsReader
{
    /// <summary>
    /// The maximum number of TIFF image file directories read from one file.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private const int _maximumTiffPages = 64;

    /// <summary>
    /// The maximum depth of <c>dimg</c>, <c>auxl</c> and <c>thmb</c> references followed below a HEIF top-level image.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private const int _maximumDerivedDepth = 4;

    /// <summary>
    /// The maximum number of referenced items and other top-level images read from one HEIF file.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private const int _maximumDerivedInputs = 4096;

    /// <summary>
    /// The maximum number of TIFF Exif and GPS directories a decoder follows in one round of pointers.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private const int _maximumTiffSubDirectories = 8;

    /// <summary>
    /// The maximum number of JPEG or WebP strips or tiles read from one TIFF page.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private const int _maximumTiffEmbeddedImages = 1024;

    /// <summary>
    /// The maximum number of bytes read from an image header.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private const int _maximumHeaderBytes = 1024 * 1024;

    /// <summary>
    /// The maximum number of rounds of TIFF Exif and GPS directory pointers a decoder follows.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private const int _maximumTiffSubDirectoryRounds = 8;

    /// <summary>
    /// JPEG start-of-frame markers containing image dimensions.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static readonly byte[] _startOfFrameJpegMarkers =
    [
        0xC0, 0xC1, 0xC2, 0xC3,
        0xC5, 0xC6, 0xC7,
        0xC9, 0xCA, 0xCB,
        0xCD, 0xCE, 0xCF
    ];

    /// <summary>
    /// The Windows icon file signature.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static readonly byte[] _iconSignature = [0x00, 0x00, 0x01, 0x00];

    /// <summary>
    /// The big-endian TIFF file signature.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static readonly byte[] _tiffBigEndianSignature = [0x4D, 0x4D, 0x00, 0x2A];

    /// <summary>
    /// The little-endian TIFF file signature.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static readonly byte[] _tiffLittleEndianSignature = [0x49, 0x49, 0x2A, 0x00];

    /// <summary>
    /// The PNG file signature.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static readonly byte[] _pngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>
    /// Attempts to read image dimensions from the uploaded file's header.
    /// </summary>
    ///
    /// <param name="file">The uploaded image file.</param>
    /// <param name="cancellationToken">The cancellation token for the read operation.</param>
    ///
    /// <returns>The smallest and largest image dimensions, or <c>null</c> if they cannot be determined.</returns>
    ///
    /// <exception cref="IOException">
    /// The file could not be read.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Reads at most the first 1 MiB, for an ISO base-media file also the header of each top-level box, for a WebP file the
    /// header of each top-level chunk, and for a BMP the two bytes after its pixel data, or after its embedded ICC profile when
    /// it has one.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static async Task<ImageDimensionRange?> TryReadAsync(IFormFile file, CancellationToken cancellationToken)
    {
        if (file.Length <= 0)
            return null;

        await using Stream stream = file.OpenReadStream();

        byte[] header = await ReadHeaderAsync(stream, file.Length, cancellationToken);

        ImageDimensionRange? dimensions = TryRead(header, header.Length == file.Length);

        if (dimensions is null)
            return null;

        if (HasFileTypeBox(header))
            return await IsoBmffTopLevelBoxReader.HasSingleMetaAsync(stream, file.Length, header, cancellationToken) ? dimensions : null;

        if (HasWebPHeader(header))
            return await WebPTopLevelChunkReader.HasSingleImageAsync(stream, file.Length, header, cancellationToken) ? dimensions : null;

        if (!header.AsSpan(0, 2).SequenceEqual("BM"u8))
            return dimensions;

        return await BmpTrailingImageReader.HasNoTrailingImageAsync(stream, file.Length, header, cancellationToken) ? dimensions : null;
    }

    /// <summary>
    /// Determines whether the header starts with an ISO base-media <c>ftyp</c> box.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    ///
    /// <returns><c>true</c> if the second four bytes are <c>ftyp</c>; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool HasFileTypeBox(byte[] header) => header.Length >= 8 && header.AsSpan(4, 4).SequenceEqual("ftyp"u8);

    /// <summary>
    /// Reads the file header, up to the first 1 MiB, from the current stream position.
    /// </summary>
    ///
    /// <param name="stream">The upload stream, at its start.</param>
    /// <param name="length">The upload length.</param>
    /// <param name="cancellationToken">The cancellation token for the read operation.</param>
    ///
    /// <returns>The bytes successfully read from the file.</returns>
    ///
    /// <exception cref="IOException">
    /// The file could not be read.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static async Task<byte[]> ReadHeaderAsync(Stream stream, long length, CancellationToken cancellationToken)
    {
        var buffer = new byte[(int)Math.Min(length, _maximumHeaderBytes)];
        var offset = 0;

        while (offset < buffer.Length)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(offset, buffer.Length - offset), cancellationToken);

            if (read is 0) break;

            offset += read;
        }

        return offset == buffer.Length ? buffer : buffer[..offset];
    }

    /// <summary>
    /// Attempts to read dimensions using the supported image format readers.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="isWholeFile">Whether <paramref name="header"/> holds the whole file.</param>
    ///
    /// <returns>The smallest and largest image dimensions, or <c>null</c> if no reader succeeds.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static ImageDimensionRange? TryRead(ReadOnlySpan<byte> header, bool isWholeFile)
    {
        if (TryReadGif(header, out ImageDimensionRange screen))
            return screen;

        bool hasDimensions = TryReadPng(header, out ImageDimensions dimensions)
                             || TryReadJpeg(header, out dimensions)
                             || TryReadWebP(header, out dimensions)
                             || TryReadBmp(header, out dimensions);

        if (hasDimensions)
            return new ImageDimensionRange(dimensions);

        if (TryReadTiff(header, out ImageDimensionRange pages))
            return pages;

        if (TryReadIsoBmff(header, isWholeFile, out ImageDimensionRange primaryItem))
            return primaryItem;

        return TryReadIcon(header, out ImageDimensionRange images) ? images : null;
    }

    /// <summary>
    /// Attempts to read PNG dimensions from the IHDR chunk.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="dimensions">The parsed dimensions when successful.</param>
    ///
    /// <returns><c>true</c> if valid dimensions were read; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool TryReadPng(ReadOnlySpan<byte> header, out ImageDimensions dimensions)
    {
        dimensions = new ImageDimensions(0, 0);

        if (!HasPngHeader(header))
            return false;

        int width = BinaryPrimitives.ReadInt32BigEndian(header.Slice(16, 4));
        int height = BinaryPrimitives.ReadInt32BigEndian(header.Slice(20, 4));

        return TryCreateDimensions(width, height, out dimensions);
    }

    /// <summary>
    /// Attempts to read GIF dimensions from the logical screen descriptor, after checking every block up to the trailer.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="dimensions">The smallest and largest dimensions when successful.</param>
    ///
    /// <returns><c>true</c> if valid dimensions were read; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Every frame must lie inside the logical screen and hold LZW data for each of its pixels, with no other block inside
    /// that data, every extension must pass <see cref="TrySkipGifExtension"/>, and the trailer must be within
    /// <paramref name="header"/>. For a screen that libnsgif replaces with 1 x 1, the smallest size is the extent of the first
    /// frame, its offset plus its size.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool TryReadGif(ReadOnlySpan<byte> header, out ImageDimensionRange dimensions)
    {
        dimensions = new ImageDimensionRange(0, 0, 0, 0);

        if (!HasGifHeader(header))
            return false;

        int width = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(6, 2));
        int height = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(8, 2));

        if (!TryCreateDimensions(width, height, out ImageDimensions screen) || header.Length < 13)
            return false;

        int offset = 13 + GifColorTableSize(header[10]);

        ImageDimensions? firstFrameExtent = null;

        ushort[]? codeLengths = null;

        while (offset < header.Length)
        {
            byte introducer = header[offset];

            switch (introducer)
            {
                case 0x3B:
                {
                    dimensions = new ImageDimensionRange(screen);

                    // libnsgif, which libvips uses, replaces some screens with 1 x 1 and grows that to the first frame's extent.
                    if (IsScreenReplacedByLibnsgif(screen) && firstFrameExtent is { } extent)
                    {
                        dimensions = new ImageDimensionRange(extent.Width, extent.Height, screen.Width, screen.Height);
                    }

                    return true;
                }
                case 0x21 when offset + 2 <= header.Length:
                {
                    if (!TrySkipGifExtension(header, offset + 1, out int extensionEnd))
                        return false;

                    offset = extensionEnd;

                    break;
                }
                case 0x2C when offset + 10 <= header.Length:
                {
                    if (!IsGifFrameInsideScreen(header.Slice(offset + 1, 8), screen))
                        return false;

                    int frameWidth = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(offset + 5, 2));
                    int frameHeight = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(offset + 7, 2));
                    long pixelCount = (long)frameWidth * frameHeight;
                    int dataOffset = offset + 10 + GifColorTableSize(header[offset + 9]);

                    codeLengths ??= new ushort[GifImageDataReader.TableSize];

                    // The image data comes after the local color table.
                    if (!GifImageDataReader.TrySkip(header, dataOffset, pixelCount, codeLengths, out int dataEnd))
                        return false;

                    int left = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(offset + 1, 2));
                    int top = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(offset + 3, 2));

                    firstFrameExtent ??= new ImageDimensions(left + frameWidth, top + frameHeight);
                    offset = dataEnd;

                    break;
                }
                default:
                    return false;
            }
        }

        return false;
    }

    /// <summary>
    /// Determines whether libnsgif replaces a GIF logical screen with 1 x 1.
    /// </summary>
    ///
    /// <param name="screen">The logical screen size.</param>
    ///
    /// <returns>
    /// <c>true</c> if the screen is 640 x 480, 640 x 512, 800 x 600, 1024 x 768, 1280 x 1024 or 1600 x 1200, or a side is
    /// larger than 2048; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool IsScreenReplacedByLibnsgif(ImageDimensions screen) => screen.Width > 2048
        || screen.Height > 2048
        || (screen.Width, screen.Height) is (640, 480) or (640, 512) or (800, 600) or (1024, 768) or (1280, 1024) or (1600, 1200);

    /// <summary>
    /// Determines whether a GIF image descriptor places its frame inside the logical screen.
    /// </summary>
    ///
    /// <param name="frame">The left, top, width and height of the image descriptor, as four little-endian 16-bit values.</param>
    /// <param name="screen">The logical screen size.</param>
    ///
    /// <returns><c>true</c> if <c>left + width</c> and <c>top + height</c> stay within the screen; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool IsGifFrameInsideScreen(ReadOnlySpan<byte> frame, ImageDimensions screen)
    {
        int left = BinaryPrimitives.ReadUInt16LittleEndian(frame[..2]);
        int top = BinaryPrimitives.ReadUInt16LittleEndian(frame.Slice(2, 2));
        int width = BinaryPrimitives.ReadUInt16LittleEndian(frame.Slice(4, 2));
        int height = BinaryPrimitives.ReadUInt16LittleEndian(frame.Slice(6, 2));

        return left + width <= screen.Width && top + height <= screen.Height;
    }

    /// <summary>
    /// Gets the size of the GIF color table that a packed field of a logical screen or image descriptor declares.
    /// </summary>
    ///
    /// <param name="packedFields">The packed field.</param>
    ///
    /// <returns>The color table size in bytes, or 0 without a color table.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static int GifColorTableSize(byte packedFields) => (packedFields & 0x80) is 0 ? 0 : 3 << ((packedFields & 0x07) + 1);

    /// <summary>
    /// Attempts to skip a GIF extension whose layout every decoder reads the same way.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="labelOffset">The offset of the extension label.</param>
    /// <param name="end">The offset after the block terminator of the extension when successful.</param>
    ///
    /// <returns>
    /// <c>true</c> if the extension ends before the last byte of <paramref name="header"/>, its first sub-block is not empty, and
    /// it is a graphic control extension of one 4-byte sub-block, an application extension that starts with an 11-byte block and passes
    /// <see cref="IsGifApplicationDataReadAlike"/>, a plain text extension that starts with a 12-byte block, or a comment
    /// extension; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <remarks>
    /// ImageSharp reads a graphic control extension as a fixed 6 bytes and skips an extension with another label without its
    /// sub-blocks, and libnsgif and giflib read the sub-block after an empty first one.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TrySkipGifExtension(ReadOnlySpan<byte> header, int labelOffset, out int end)
    {
        int dataOffset = labelOffset + 1;

        end = SkipGifSubBlocks(header, dataOffset);

        if (end >= header.Length || header[dataOffset] is 0)
            return false;

        int firstBlockSize = header[dataOffset];

        return header[labelOffset] switch
        {
            0xF9 => firstBlockSize is 4 && end == dataOffset + 6,
            0xFF => firstBlockSize is 11 && IsGifApplicationDataReadAlike(header, dataOffset + 1, end),
            0x01 => firstBlockSize is 12,
            0xFE => true,
            _ => false
        };
    }

    /// <summary>
    /// Determines whether ImageSharp and SkiaSharp 2.x read the sub-blocks after the 11-byte block of a GIF application extension
    /// the same way as other decoders.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="identifierOffset">The offset of the application identifier and authentication code.</param>
    /// <param name="end">The offset after the block terminator of the extension.</param>
    ///
    /// <returns>
    /// <c>true</c> if the first sub-block is not empty, a first sub-block of 3 bytes is followed by the block terminator, every
    /// sub-block of a <c>NETSCAPE2.0</c> or <c>ANIMEXTS1.0</c> extension holds at least 3 bytes, and, for an <c>XMP DataXMP</c>
    /// extension, the block terminator directly follows the first 0 byte when more than 256 bytes come before that byte;
    /// otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <remarks>
    /// ImageSharp reads the first sub-block of 3 bytes as a loop count without its terminator, and reads XMP data up to its first
    /// 0 byte and skips the byte after it when more than 256 bytes come before it. SkiaSharp 2.x reads at least 3 bytes from
    /// every sub-block of a <c>NETSCAPE2.0</c> or <c>ANIMEXTS1.0</c> extension.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool IsGifApplicationDataReadAlike(ReadOnlySpan<byte> header, int identifierOffset, int end)
    {
        int dataOffset = identifierOffset + 11;
        int firstBlockSize = header[dataOffset];

        switch (firstBlockSize)
        {
            case 0:
            case 3 when end != dataOffset + 5:
                return false;
        }

        ReadOnlySpan<byte> identifier = header.Slice(identifierOffset, 11);

        bool isLoopExtension = identifier.SequenceEqual("NETSCAPE2.0"u8) || identifier.SequenceEqual("ANIMEXTS1.0"u8);

        if (isLoopExtension)
        {
            // SkiaSharp 2.x reads at least 3 bytes from each sub-block, so a shorter one would take the next size byte as data.
            for (int blockOffset = dataOffset; header[blockOffset] is not 0; blockOffset += header[blockOffset] + 1)
            {
                if (header[blockOffset] < 3)
                    return false;
            }
        }

        if (!identifier.SequenceEqual("XMP DataXMP"u8))
            return true;

        // The block terminator is the last byte of the chain, so the data holds a 0 byte.
        int firstZero = header[dataOffset..end].IndexOf((byte)0);

        return firstZero <= 256 || dataOffset + firstZero + 2 == end;
    }

    /// <summary>
    /// Skips a chain of GIF data sub-blocks up to and past its block terminator.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="offset">The offset of the first sub-block size byte.</param>
    ///
    /// <returns>
    /// The offset after the block terminator, or <c>header.Length</c> when the chain does not end within
    /// <paramref name="header"/>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static int SkipGifSubBlocks(ReadOnlySpan<byte> header, int offset)
    {
        while (offset < header.Length)
        {
            int blockSize = header[offset];

            if (blockSize is 0)
                return offset + 1;

            if (blockSize >= header.Length - offset)
                return header.Length;

            offset += blockSize + 1;
        }

        return header.Length;
    }

    /// <summary>
    /// Attempts to read JPEG dimensions by locating a start-of-frame segment.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="dimensions">The parsed dimensions when successful.</param>
    ///
    /// <returns><c>true</c> if valid dimensions were read; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Before the first frame, skips only table, application and comment segments, and restart markers, and requires the tables
    /// of each <c>DAC</c> and <c>DHT</c> segment to fill it exactly.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool TryReadJpeg(ReadOnlySpan<byte> header, out ImageDimensions dimensions)
    {
        dimensions = new ImageDimensions(0, 0);

        if (!HasJpegHeader(header))
            return false;

        var offset = 2;

        while (offset + 3 < header.Length)
        {
            if (header[offset] is not 0xFF)
                return false;

            while (offset < header.Length && header[offset] is 0xFF)
            {
                offset++;
            }

            if (offset >= header.Length)
                return false;

            byte marker = header[offset++];

            if (IsStandaloneJpegMarker(marker)) continue;

            // A decoder stops at, or reads image data after, any other marker, so the frame after it does not count.
            if (!IsStartOfFrameMarker(marker) && !IsSkippableJpegMarker(marker))
                return false;

            if (offset + 1 >= header.Length)
                return false;

            int segmentLength = BinaryPrimitives.ReadUInt16BigEndian(header.Slice(offset, 2));

            if (!HasValidSegmentLength(header, offset, segmentLength))
                return false;

            if (IsStartOfFrameMarker(marker))
            {
                if (segmentLength < 7)
                    return false;

                int height = BinaryPrimitives.ReadUInt16BigEndian(header.Slice(offset + 3, 2));
                int width = BinaryPrimitives.ReadUInt16BigEndian(header.Slice(offset + 5, 2));

                return TryCreateDimensions(width, height, out dimensions);
            }

            // A decoder reads past the end of a DAC or DHT segment whose tables do not fill it exactly.
            if (!HasWholeJpegTables(marker, header.Slice(offset + 2, segmentLength - 2)))
                return false;

            offset += segmentLength;
        }

        return false;
    }

    /// <summary>
    /// Determines whether the tables of a JPEG <c>DAC</c> or <c>DHT</c> segment fill its payload exactly.
    /// </summary>
    ///
    /// <param name="marker">The JPEG marker.</param>
    /// <param name="payload">The segment bytes after the length field.</param>
    ///
    /// <returns>
    /// <c>true</c> if the marker is another one, or the payload is whole 2-byte <c>DAC</c> tables or whole <c>DHT</c> Huffman
    /// tables with a class of at most 1, an identifier of at most 3 and at most 256 codes each; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool HasWholeJpegTables(byte marker, ReadOnlySpan<byte> payload)
    {
        if (marker is 0xCC)
            return payload.Length % 2 is 0;

        if (marker is not 0xC4)
            return true;

        var offset = 0;

        while (offset < payload.Length)
        {
            if (payload.Length - offset < 17)
                return false;

            int tableClass = payload[offset] >> 4;
            int tableId = payload[offset] & 0x0F;

            if (tableClass > 1 || tableId > 3)
                return false;

            var codeCount = 0;

            for (var i = 1; i <= 16; i++)
            {
                codeCount += payload[offset + i];
            }

            if (codeCount > 256)
                return false;

            offset += 17 + codeCount;
        }

        return offset == payload.Length;
    }

    /// <summary>
    /// Attempts to read WebP dimensions from the first chunk of the RIFF container.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="dimensions">The parsed dimensions when successful.</param>
    ///
    /// <returns><c>true</c> if valid dimensions were read; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// The first chunk must be <c>VP8 </c>, <c>VP8L</c> or <c>VP8X</c>, as a decoder reads any other as a raw bitstream. The
    /// canvas of a <c>VP8X</c> still image must match its <c>VP8 </c> or <c>VP8L</c> chunk, and every <c>ANMF</c> frame of an
    /// animation must lie inside the canvas, so a whole animation must fit in <paramref name="header"/>.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool TryReadWebP(ReadOnlySpan<byte> header, out ImageDimensions dimensions)
    {
        dimensions = new ImageDimensions(0, 0);

        if (!HasWebPHeader(header))
            return false;

        uint riffSize = BinaryPrimitives.ReadUInt32LittleEndian(header.Slice(4, 4));
        long riffEnd = 8L + riffSize;

        if (riffSize < 4)
            return false;

        if (!TryReadRiffChunk(header, riffEnd, 12, out ReadOnlySpan<byte> chunkType, out ReadOnlySpan<byte> chunk, out long nextOffset))
            return false;

        if (!chunkType.SequenceEqual("VP8X"u8))
            return TryReadWebPChunk(chunkType, chunk, out dimensions);

        if (!TryReadVp8X(chunk, out ImageDimensions canvas))
            return false;

        bool isAnimation = (chunk[0] & 0x02) is not 0;

        bool hasImage = isAnimation
            ? AreWebPFramesInsideCanvas(header, riffEnd, nextOffset, canvas)
            : HasWebPImageOfSize(header, riffEnd, nextOffset, canvas);

        if (!hasImage)
            return false;

        dimensions = canvas;

        return true;
    }

    /// <summary>
    /// Attempts to read the header of a RIFF chunk and the part of its payload within the bytes read.
    /// </summary>
    ///
    /// <param name="data">The bytes that hold the chunks.</param>
    /// <param name="end">The end of the enclosing chunk, which may lie past <paramref name="data"/>.</param>
    /// <param name="offset">The chunk offset.</param>
    /// <param name="chunkType">The four-byte chunk identifier.</param>
    /// <param name="chunk">The part of the chunk payload within <paramref name="data"/>.</param>
    /// <param name="nextOffset">The offset of the next chunk, after the pad byte of an odd-sized chunk.</param>
    ///
    /// <returns>
    /// <c>true</c> if the chunk header lies within <paramref name="data"/> and the padded chunk within <paramref name="end"/>;
    /// otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadRiffChunk(
        ReadOnlySpan<byte> data,
        long end,
        long offset,
        out ReadOnlySpan<byte> chunkType,
        out ReadOnlySpan<byte> chunk,
        out long nextOffset
    )
    {
        chunkType = default;
        chunk = default;
        nextOffset = end;

        if (offset < 0 || offset + 8 > data.Length || offset + 8 > end)
            return false;

        chunkType = data.Slice((int)offset, 4);

        int chunkSize = BinaryPrimitives.ReadInt32LittleEndian(data.Slice((int)offset + 4, 4));
        int dataOffset = (int)offset + 8;

        if (chunkSize < 0)
            return false;

        nextOffset = dataOffset + (long)chunkSize + (chunkSize & 1);

        if (nextOffset > end)
            return false;

        chunk = data.Slice(dataOffset, Math.Min(chunkSize, data.Length - dataOffset));

        return true;
    }

    /// <summary>
    /// Determines whether the first <c>VP8 </c> or <c>VP8L</c> chunk from an offset on has the specified size.
    /// </summary>
    ///
    /// <param name="data">The bytes that hold the chunks.</param>
    /// <param name="end">The end of the enclosing chunk.</param>
    /// <param name="offset">The offset of the first chunk to read.</param>
    /// <param name="size">The size the image chunk must have.</param>
    ///
    /// <returns>
    /// <c>true</c> if every chunk before the image chunk lies within <paramref name="data"/> and the image chunk has
    /// <paramref name="size"/>; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool HasWebPImageOfSize(ReadOnlySpan<byte> data, long end, long offset, ImageDimensions size)
    {
        while (TryReadRiffChunk(data, end, offset, out ReadOnlySpan<byte> chunkType, out ReadOnlySpan<byte> chunk, out offset))
        {
            bool isImageChunk = chunkType.SequenceEqual("VP8 "u8) || chunkType.SequenceEqual("VP8L"u8);

            if (isImageChunk)
                return TryReadWebPChunk(chunkType, chunk, out ImageDimensions image) && image == size;
        }

        return false;
    }

    /// <summary>
    /// Determines whether every <c>ANMF</c> frame of a WebP animation lies inside its canvas.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="riffEnd">The end of the RIFF container.</param>
    /// <param name="offset">The offset of the chunk after the <c>VP8X</c> chunk.</param>
    /// <param name="canvas">The canvas size of the <c>VP8X</c> chunk.</param>
    ///
    /// <returns>
    /// <c>true</c> if every chunk up to the end of the container lies within <paramref name="header"/>, there is at least one
    /// frame, and every frame lies inside <paramref name="canvas"/>; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool AreWebPFramesInsideCanvas(ReadOnlySpan<byte> header, long riffEnd, long offset, ImageDimensions canvas)
    {
        var hasFrame = false;

        while (offset < riffEnd)
        {
            if (!TryReadRiffChunk(header, riffEnd, offset, out ReadOnlySpan<byte> chunkType, out ReadOnlySpan<byte> chunk, out offset))
                return false;

            if (offset > header.Length)
                return false;

            if (!chunkType.SequenceEqual("ANMF"u8)) continue;

            if (!IsWebPFrameInsideCanvas(chunk, canvas))
                return false;

            hasFrame = true;
        }

        return hasFrame;
    }

    /// <summary>
    /// Determines whether an <c>ANMF</c> frame lies inside the canvas and its image chunk has the frame's size.
    /// </summary>
    ///
    /// <param name="frame">The <c>ANMF</c> chunk payload.</param>
    /// <param name="canvas">The canvas size of the <c>VP8X</c> chunk.</param>
    ///
    /// <returns>
    /// <c>true</c> if the frame offset, stored halved, plus the frame size stays inside <paramref name="canvas"/> on both axes,
    /// and the payload is the 16-byte frame header, an optional <c>ALPH</c> chunk and one <c>VP8 </c> or <c>VP8L</c> chunk of
    /// the frame size, with an even-sized <c>VP8 </c> chunk and nothing after the image chunk; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool IsWebPFrameInsideCanvas(ReadOnlySpan<byte> frame, ImageDimensions canvas)
    {
        if (frame.Length < 16)
            return false;

        long left = 2L * ReadUInt24LittleEndian(frame[..3]);
        long top = 2L * ReadUInt24LittleEndian(frame[3..6]);
        int width = 1 + ReadUInt24LittleEndian(frame[6..9]);
        int height = 1 + ReadUInt24LittleEndian(frame[9..12]);

        if (left + width > canvas.Width || top + height > canvas.Height)
            return false;

        if (!TryReadRiffChunk(frame, frame.Length, 16, out ReadOnlySpan<byte> chunkType, out ReadOnlySpan<byte> chunk, out long offset))
            return false;

        if (chunkType.SequenceEqual("ALPH"u8))
        {
            if (!TryReadRiffChunk(frame, frame.Length, offset, out chunkType, out chunk, out offset))
                return false;
        }

        // ImageSharp reads the bytes after the image chunk as the next top-level chunk, with no pad byte after a VP8 chunk.
        if (offset != frame.Length || (chunkType.SequenceEqual("VP8 "u8) && (chunk.Length & 1) is 1))
            return false;

        return TryReadWebPChunk(chunkType, chunk, out ImageDimensions image) && image == new ImageDimensions(width, height);
    }

    /// <summary>
    /// Attempts to read BMP dimensions from a DIB header of a known size, accepting top-down bitmaps.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="dimensions">The parsed dimensions when successful.</param>
    ///
    /// <returns><c>true</c> if valid dimensions were read; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Reads no dimensions for compression 4 (JPEG) or 5 (PNG), which embed another image, or for an OS/2 core header whose
    /// width or height is 32768 or more.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadBmp(ReadOnlySpan<byte> header, out ImageDimensions dimensions)
    {
        dimensions = new ImageDimensions(0, 0);

        if (header.Length < 26 || !header[..2].SequenceEqual("BM"u8))
            return false;

        uint dibHeaderSize = BinaryPrimitives.ReadUInt32LittleEndian(header.Slice(14, 4));

        if (!ImageSignature.IsBmpHeaderSize(dibHeaderSize))
            return false;

        switch (dibHeaderSize)
        {
            // A decoder decodes the embedded JPEG or PNG of compression 4 or 5 at its own size, whatever the header says.
            case >= 40 when (header.Length < 34 || BinaryPrimitives.ReadUInt32LittleEndian(header.Slice(30, 4)) is 4 or 5):
                return false;
            case 12:
            {
                // ImageMagick reads a signed core size and GDI+ an unsigned one, so a size with the high bit set is ambiguous.
                int coreWidth = BinaryPrimitives.ReadInt16LittleEndian(header.Slice(18, 2));
                int coreHeight = BinaryPrimitives.ReadInt16LittleEndian(header.Slice(20, 2));

                return TryCreateDimensions(coreWidth, coreHeight, out dimensions);
            }
        }

        int width = BinaryPrimitives.ReadInt32LittleEndian(header.Slice(18, 4));
        int height = BinaryPrimitives.ReadInt32LittleEndian(header.Slice(22, 4));

        return height is not int.MinValue && TryCreateDimensions(width, Math.Abs(height), out dimensions);
    }

    /// <summary>
    /// Attempts to read the smallest and the largest width and height of the pages in the TIFF image file directory chain.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="dimensions">The page dimensions when successful.</param>
    ///
    /// <returns><c>true</c> if valid dimensions were read; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Supports both byte orders, and counts in the largest size an unusually large tile and a strip that a decoder allocates at
    /// more rows than the page has. Gives no dimensions for more than 64 directories, a repeated directory, or a page that
    /// <see cref="TryReadTiffDirectory"/> cannot read. All pages share two budgets: one directory entry for each 12 header
    /// bytes, Exif and GPS directories included, and as many bytes of embedded JPEG and WebP data as the header holds.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadTiff(ReadOnlySpan<byte> header, out ImageDimensionRange dimensions)
    {
        dimensions = new ImageDimensionRange(0, 0, 0, 0);

        if (header.Length < 8)
            return false;

        bool isLittleEndian = header[..4].SequenceEqual(_tiffLittleEndianSignature);

        if (!isLittleEndian && !header[..4].SequenceEqual(_tiffBigEndianSignature))
            return false;

        uint directoryOffset = ReadUInt32(header.Slice(4, 4), isLittleEndian);

        HashSet<uint> readOffsets = [];

        int entryBudget = header.Length / 12;
        int byteBudget = header.Length;
        var minWidth = int.MaxValue;
        var minHeight = int.MaxValue;
        var maxWidth = 0;
        var maxHeight = 0;

        while (directoryOffset is not 0)
        {
            if (readOffsets.Count is _maximumTiffPages)
                return false;

            if (!readOffsets.Add(directoryOffset))
                return false;

            bool hasPage = TryReadTiffDirectory(
                header,
                directoryOffset,
                isLittleEndian,
                ref entryBudget,
                ref byteBudget,
                out ImageDimensions page,
                out ImageDimensions largest,
                out directoryOffset
            );

            if (!hasPage)
                return false;

            minWidth = Math.Min(minWidth, page.Width);
            minHeight = Math.Min(minHeight, page.Height);
            maxWidth = Math.Max(maxWidth, largest.Width);
            maxHeight = Math.Max(maxHeight, largest.Height);
        }

        if (maxWidth is 0)
            return false;

        dimensions = new ImageDimensionRange(minWidth, minHeight, maxWidth, maxHeight);

        return true;
    }

    /// <summary>
    /// Attempts to read the page dimensions from the ImageWidth and ImageLength tags of one TIFF image file directory, and the
    /// size of the largest buffer a decoder allocates for it from its tile, strip and compression tags.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="directoryOffset">The directory offset.</param>
    /// <param name="isLittleEndian">Whether the file is little-endian.</param>
    /// <param name="entryBudget">
    /// The number of directory entries left to read in the file, which this method lowers by the entries it reads.
    /// </param>
    /// <param name="byteBudget">
    /// The number of bytes left for reading embedded JPEG and WebP headers in the file, which this method lowers by the bytes of
    /// each part it reads.
    /// </param>
    /// <param name="dimensions">The parsed page dimensions when successful.</param>
    /// <param name="largest">
    /// The page size, widened by <see cref="LargestTiffAxis"/> for a tile, or with the RowsPerStrip value as the height when a
    /// decoder allocates a strip of that many rows.
    /// </param>
    /// <param name="nextDirectoryOffset">The offset of the next directory, or 0 for the last one.</param>
    ///
    /// <returns><c>true</c> if the directory fits in <paramref name="header"/> and has a valid size; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Supports <c>SHORT</c> or <c>LONG</c> tag values, and reads no size for a tag it reads that repeats or holds another count,
    /// a lone tile size tag, a <c>SubIFDs</c> or Photoshop layer tag, an unknown planar configuration, a stripped page with a
    /// RowsPerStrip of 0, a planar JPEG or WebP page, or more entries than <paramref name="entryBudget"/>. Allows only the
    /// compressions none (1), CCITT (2 to 4), LZW (5), JPEG (7), Deflate (8 and 32946), PackBits (32773), LERC (34887) and WebP
    /// (50001), as other codecs size their buffers from the data they decode. The strips or tiles of a JPEG or WebP page must
    /// pass <see cref="AreTiffEmbeddedImagesInsideParts"/>, and the Exif and GPS directories, which a decoder merges into the
    /// page, must be readable and hold no tag this method reads.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadTiffDirectory(
        ReadOnlySpan<byte> header,
        uint directoryOffset,
        bool isLittleEndian,
        ref int entryBudget,
        ref int byteBudget,
        out ImageDimensions dimensions,
        out ImageDimensions largest,
        out uint nextDirectoryOffset
    )
    {
        dimensions = new ImageDimensions(0, 0);
        largest = dimensions;
        nextDirectoryOffset = 0;

        if (directoryOffset > header.Length - 2)
            return false;

        var offset = (int)directoryOffset;
        int entryCount = ReadUInt16(header.Slice(offset, 2), isLittleEndian);
        int entriesEnd = offset + 2 + entryCount * 12;

        if (entriesEnd > header.Length - 4 || entryCount > entryBudget)
            return false;

        entryBudget -= entryCount;

        nextDirectoryOffset = ReadUInt32(header.Slice(entriesEnd, 4), isLittleEndian);
        offset += 2;

        // The entry offsets of ImageWidth, ImageLength, TileWidth, TileLength, Compression, RowsPerStrip, PlanarConfiguration,
        // StripOffsets, StripByteCounts, TileOffsets and TileByteCounts, in that order, or 0 for a missing tag.
        var entryOffsets = new int[11];
        List<uint> subDirectoryOffsets = [];

        for (var i = 0; i < entryCount; i++, offset += 12)
        {
            ReadOnlySpan<byte> entry = header.Slice(offset, 12);

            int tag = ReadUInt16(entry[..2], isLittleEndian);

            switch (tag)
            {
                // A decoder reads sub-image directories and Photoshop layers as frames at their own size.
                case 330 or 37724:
                    return false;
                case 34665 or 34853:
                {
                    if (!TryReadTiffSubDirectoryOffset(entry, isLittleEndian, out uint subDirectoryOffset))
                        return false;

                    subDirectoryOffsets.Add(subDirectoryOffset);

                    continue;
                }
            }

            int index = GetTiffTagIndex(tag);

            if (index < 0) continue;

            if (entryOffsets[index] is not 0)
                return false;

            entryOffsets[index] = offset;
        }

        if (!HasOnlyMetadataSubDirectories(header, directoryOffset, isLittleEndian, ref entryBudget, subDirectoryOffsets))
            return false;

        long width = ReadTiffNumber(header, entryOffsets[0], isLittleEndian);
        long height = ReadTiffNumber(header, entryOffsets[1], isLittleEndian);

        if (!TryCreateDimensions(width, height, out dimensions))
            return false;

        largest = dimensions;

        long compression = ReadTiffNumber(header, entryOffsets[4], isLittleEndian);
        long planarConfiguration = ReadTiffNumber(header, entryOffsets[6], isLittleEndian);

        // libtiff decodes these into a buffer of the strip or tile size, or checks the decoded size against it first; JPEG and
        // WebP are checked below.
        bool isAllowedCompression = compression is -1 or 1 or 2 or 3 or 4 or 5 or 7 or 8 or 32773 or 32946 or 34887 or 50001;

        if (!isAllowedCompression)
            return false;

        if (planarConfiguration is not -1 and not 1 and not 2)
            return false;

        bool isPlanar = planarConfiguration is 2;
        bool hasEmbeddedImages = compression is 7 or 50001;

        if (hasEmbeddedImages && isPlanar)
            return false;

        if (entryOffsets[2] is 0 && entryOffsets[3] is 0)
            return TryReadTiffStrips(header, entryOffsets, isLittleEndian, hasEmbeddedImages, isPlanar, ref byteBudget, ref largest);

        long tileWidth = ReadTiffNumber(header, entryOffsets[2], isLittleEndian);
        long tileLength = ReadTiffNumber(header, entryOffsets[3], isLittleEndian);

        // A decoder allocates a whole tile, which may be larger than the page.
        if (!TryCreateDimensions(tileWidth, tileLength, out ImageDimensions tile))
            return false;

        largest = new ImageDimensions(LargestTiffAxis(dimensions.Width, tile.Width), LargestTiffAxis(dimensions.Height, tile.Height));

        if (!hasEmbeddedImages)
            return true;

        long tilesAcross = (dimensions.Width + tileWidth - 1) / tileWidth;
        long tilesDown = (dimensions.Height + tileLength - 1) / tileLength;

        return AreTiffEmbeddedImagesInsideParts(
            header,
            entryOffsets[9],
            entryOffsets[10],
            isLittleEndian,
            compression is 50001,
            tilesAcross * tilesDown,
            tile,
            tile.Height,
            ref byteBudget
        );
    }

    /// <summary>
    /// Attempts to widen the largest size of a TIFF page by its strip rows, and to check the images that its JPEG or WebP strips
    /// embed.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="entryOffsets">The entry offsets that <see cref="TryReadTiffDirectory"/> recorded.</param>
    /// <param name="isLittleEndian">Whether the file is little-endian.</param>
    /// <param name="hasEmbeddedImages">Whether the page has JPEG or WebP compression.</param>
    /// <param name="isPlanar">Whether the page stores each sample in its own plane.</param>
    /// <param name="byteBudget">
    /// The number of bytes left for reading embedded JPEG and WebP headers in the file, which this method lowers by the bytes of
    /// each part it reads.
    /// </param>
    /// <param name="largest">The page size, which receives the RowsPerStrip value as the height when it is larger.</param>
    ///
    /// <returns><c>true</c> if the strips can be read; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// A decoder allocates each strip at RowsPerStrip rows, takes a missing tag or a value above <see cref="int.MaxValue"/> as
    /// <see cref="int.MaxValue"/>, and reads <see cref="int.MaxValue"/> as the page height only for a chunky page.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadTiffStrips(
        ReadOnlySpan<byte> header,
        int[] entryOffsets,
        bool isLittleEndian,
        bool hasEmbeddedImages,
        bool isPlanar,
        ref int byteBudget,
        ref ImageDimensions largest
    )
    {
        long rowsPerStrip = ReadTiffNumber(header, entryOffsets[5], isLittleEndian);

        if (rowsPerStrip is 0)
            return false;

        int pageHeight = largest.Height;
        int rows = rowsPerStrip is -1 ? int.MaxValue : (int)Math.Min(rowsPerStrip, int.MaxValue);
        bool isWholePage = rows is int.MaxValue && !isPlanar;

        largest = new ImageDimensions(largest.Width, isWholePage ? pageHeight : Math.Max(pageHeight, rows));

        if (!hasEmbeddedImages)
            return true;

        int stripRows = Math.Min(rows, pageHeight);

        var stripCount = (int)((pageHeight + (long)stripRows - 1) / stripRows);

        return AreTiffEmbeddedImagesInsideParts(
            header,
            entryOffsets[7],
            entryOffsets[8],
            isLittleEndian,
            ReadTiffNumber(header, entryOffsets[4], isLittleEndian) is 50001,
            stripCount,
            new ImageDimensions(largest.Width, stripRows),
            pageHeight - (stripCount - 1) * stripRows,
            ref byteBudget
        );
    }

    /// <summary>
    /// Determines whether the JPEG or WebP image that each strip or tile of a TIFF page embeds fits that strip or tile.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="offsetsEntryOffset">The entry offset of the StripOffsets or TileOffsets tag, or 0 when it is missing.</param>
    /// <param name="byteCountsEntryOffset">
    /// The entry offset of the StripByteCounts or TileByteCounts tag, or 0 when it is missing.
    /// </param>
    /// <param name="isLittleEndian">Whether the file is little-endian.</param>
    /// <param name="isWebP">Whether the parts embed WebP images instead of JPEG images.</param>
    /// <param name="partCount">The number of strips or tiles of the page.</param>
    /// <param name="part">The width and the number of rows of each strip, or the tile size.</param>
    /// <param name="lastPartHeight">The number of rows of the last strip, or the tile length.</param>
    /// <param name="byteBudget">
    /// The number of bytes left for reading embedded JPEG and WebP headers in the file, which this method lowers by the bytes of
    /// each part it reads.
    /// </param>
    ///
    /// <returns>
    /// <c>true</c> if both tags hold <paramref name="partCount"/> values, at most 1024, no two parts overlap, the parts fit in
    /// <paramref name="byteBudget"/>, and every part starts in <paramref name="header"/> with an image no larger than the part;
    /// otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <remarks>
    /// A decoder decodes each embedded image at its own size before it copies it into the part. Requires a <c>VP8 </c> or
    /// <c>VP8L</c> WebP image, as a decoder reads the chunks of a <c>VP8X</c> image up to the end of the file.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool AreTiffEmbeddedImagesInsideParts(
        ReadOnlySpan<byte> header,
        int offsetsEntryOffset,
        int byteCountsEntryOffset,
        bool isLittleEndian,
        bool isWebP,
        long partCount,
        ImageDimensions part,
        int lastPartHeight,
        ref int byteBudget
    )
    {
        if (partCount > _maximumTiffEmbeddedImages)
            return false;

        if (!TryReadTiffNumbers(header, offsetsEntryOffset, isLittleEndian, (int)partCount, out uint[] offsets))
            return false;

        if (!TryReadTiffNumbers(header, byteCountsEntryOffset, isLittleEndian, (int)partCount, out uint[] byteCounts))
            return false;

        // Writers such as libvips store tiles out of order, so the parts are walked by offset.
        int[] order = [.. Enumerable.Range(0, offsets.Length).OrderBy(index => offsets[index])];
        long previousEnd = 0;

        foreach (int partIndex in order)
        {
            bool isInvalidRange = offsets[partIndex] < previousEnd || offsets[partIndex] >= header.Length || byteCounts[partIndex] is 0;

            if (isInvalidRange)
                return false;

            previousEnd = (long)offsets[partIndex] + byteCounts[partIndex];

            var length = (int)Math.Min(byteCounts[partIndex], header.Length - offsets[partIndex]);

            ReadOnlySpan<byte> data = header.Slice((int)offsets[partIndex], length);

            // Pages may share a strip, so every page that reads it pays for its bytes again.
            if (length > byteBudget)
                return false;

            byteBudget -= length;

            bool isExtendedWebP = isWebP && data.Length >= 16 && data.Slice(12, 4).SequenceEqual("VP8X"u8);

            if (isExtendedWebP)
                return false;

            bool hasImage = isWebP ? TryReadWebP(data, out ImageDimensions image) : TryReadJpeg(data, out image);

            if (!hasImage)
                return false;

            int partHeight = partIndex == offsets.Length - 1 ? lastPartHeight : part.Height;

            if (image.Width > part.Width || image.Height > partHeight)
                return false;
        }

        return true;
    }

    /// <summary>
    /// Gets the place of a TIFF tag that <see cref="TryReadTiffDirectory"/> reads in its list of entry offsets.
    /// </summary>
    ///
    /// <param name="tag">The TIFF tag.</param>
    ///
    /// <returns>
    /// The index of ImageWidth, ImageLength, TileWidth, TileLength, Compression, RowsPerStrip, PlanarConfiguration,
    /// StripOffsets, StripByteCounts, TileOffsets and TileByteCounts, in that order, or -1 for another tag.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static int GetTiffTagIndex(int tag) => tag switch
    {
        256 => 0,
        257 => 1,
        322 => 2,
        323 => 3,
        259 => 4,
        278 => 5,
        284 => 6,
        273 => 7,
        279 => 8,
        324 => 9,
        325 => 10,
        _ => -1
    };

    /// <summary>
    /// Attempts to read the offset of the Exif or GPS directory that a TIFF directory entry points at.
    /// </summary>
    ///
    /// <param name="entry">The 12 bytes of the directory entry.</param>
    /// <param name="isLittleEndian">Whether the file is little-endian.</param>
    /// <param name="subDirectoryOffset">The directory offset when successful.</param>
    ///
    /// <returns><c>true</c> if the entry holds a single <c>SHORT</c>, <c>LONG</c> or <c>IFD</c> value; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadTiffSubDirectoryOffset(ReadOnlySpan<byte> entry, bool isLittleEndian, out uint subDirectoryOffset)
    {
        int type = ReadUInt16(entry.Slice(2, 2), isLittleEndian);
        uint count = ReadUInt32(entry.Slice(4, 4), isLittleEndian);

        subDirectoryOffset = type is 3
            ? ReadUInt16(entry.Slice(8, 2), isLittleEndian)
            : ReadUInt32(entry.Slice(8, 4), isLittleEndian);

        return count is 1 && type is 3 or 4 or 13;
    }

    /// <summary>
    /// Determines whether the Exif and GPS directories of a TIFF page, and those they point at, hold no tag that
    /// <see cref="TryReadTiffDirectory"/> reads.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="directoryOffset">The offset of the page directory.</param>
    /// <param name="isLittleEndian">Whether the file is little-endian.</param>
    /// <param name="entryBudget">
    /// The number of directory entries left to read in the file, which this method lowers by the entries it reads.
    /// </param>
    /// <param name="subDirectoryOffsets">The offsets of the Exif and GPS directories of the page.</param>
    ///
    /// <returns>
    /// <c>true</c> if every directory fits in <paramref name="header"/> and in <paramref name="entryBudget"/>, none is read
    /// twice, and none holds such a tag or a malformed pointer; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <remarks>
    /// A decoder merges the tags of these directories into the page, and follows at most 8 pointers in each of at most 8 rounds,
    /// so reads no dimensions when the pointers go past that.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool HasOnlyMetadataSubDirectories(
        ReadOnlySpan<byte> header,
        uint directoryOffset,
        bool isLittleEndian,
        ref int entryBudget,
        List<uint> subDirectoryOffsets
    )
    {
        HashSet<uint> readOffsets = [directoryOffset];

        for (var round = 0; subDirectoryOffsets.Count > 0; round++)
        {
            bool isPastTheDecoderLimits = round is _maximumTiffSubDirectoryRounds
                                          || subDirectoryOffsets.Count > _maximumTiffSubDirectories;

            if (isPastTheDecoderLimits)
                return false;

            List<uint> nextOffsets = [];

            foreach (uint subDirectoryOffset in subDirectoryOffsets)
            {
                if (!readOffsets.Add(subDirectoryOffset))
                    return false;

                if (!IsTiffMetadataDirectory(header, subDirectoryOffset, isLittleEndian, ref entryBudget, nextOffsets))
                    return false;
            }

            subDirectoryOffsets = nextOffsets;
        }

        return true;
    }

    /// <summary>
    /// Determines whether a TIFF Exif or GPS directory fits in the header bytes and holds no tag that
    /// <see cref="TryReadTiffDirectory"/> reads.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="directoryOffset">The directory offset.</param>
    /// <param name="isLittleEndian">Whether the file is little-endian.</param>
    /// <param name="entryBudget">
    /// The number of directory entries left to read in the file, which this method lowers by the entries it reads.
    /// </param>
    /// <param name="subDirectoryOffsets">The list that receives the offsets of the Exif and GPS directories it points at.</param>
    ///
    /// <returns>
    /// <c>true</c> if the directory entries fit in <paramref name="header"/> and in <paramref name="entryBudget"/>, none of them
    /// is such a tag, and every pointer is well-formed; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool IsTiffMetadataDirectory(
        ReadOnlySpan<byte> header,
        uint directoryOffset,
        bool isLittleEndian,
        ref int entryBudget,
        List<uint> subDirectoryOffsets
    )
    {
        if (directoryOffset > header.Length - 2)
            return false;

        var offset = (int)directoryOffset;
        int entryCount = ReadUInt16(header.Slice(offset, 2), isLittleEndian);

        if (offset + 2 + entryCount * 12 > header.Length || entryCount > entryBudget)
            return false;

        entryBudget -= entryCount;
        offset += 2;

        for (var i = 0; i < entryCount; i++, offset += 12)
        {
            ReadOnlySpan<byte> entry = header.Slice(offset, 12);

            int tag = ReadUInt16(entry[..2], isLittleEndian);

            if (GetTiffTagIndex(tag) >= 0)
                return false;

            if (tag is not 34665 and not 34853) continue;

            if (!TryReadTiffSubDirectoryOffset(entry, isLittleEndian, out uint subDirectoryOffset))
                return false;

            subDirectoryOffsets.Add(subDirectoryOffset);
        }

        return true;
    }

    /// <summary>
    /// Reads the single <c>SHORT</c> or <c>LONG</c> value of a TIFF directory entry.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="entryOffset">The entry offset, or 0 when the directory has no such entry.</param>
    /// <param name="isLittleEndian">Whether the file is little-endian.</param>
    ///
    /// <returns>
    /// The value, 0 for an entry of another type or count, or -1 when <paramref name="entryOffset"/> is 0.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static long ReadTiffNumber(ReadOnlySpan<byte> header, int entryOffset, bool isLittleEndian)
    {
        if (entryOffset is 0)
            return -1;

        ReadOnlySpan<byte> entry = header.Slice(entryOffset, 12);

        int type = ReadUInt16(entry.Slice(2, 2), isLittleEndian);
        uint count = ReadUInt32(entry.Slice(4, 4), isLittleEndian);

        if (count is not 1)
            return 0;

        return type switch
        {
            3 => ReadUInt16(entry.Slice(8, 2), isLittleEndian),
            4 => ReadUInt32(entry.Slice(8, 4), isLittleEndian),
            _ => 0
        };
    }

    /// <summary>
    /// Attempts to read the <c>SHORT</c> or <c>LONG</c> values of a TIFF directory entry, in the entry or at its value offset.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="entryOffset">The entry offset, or 0 when the directory has no such entry.</param>
    /// <param name="isLittleEndian">Whether the file is little-endian.</param>
    /// <param name="count">The number of values the entry must hold.</param>
    /// <param name="values">The values when successful.</param>
    ///
    /// <returns>
    /// <c>true</c> if the entry holds <paramref name="count"/> <c>SHORT</c> or <c>LONG</c> values that lie in
    /// <paramref name="header"/>; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadTiffNumbers(ReadOnlySpan<byte> header, int entryOffset, bool isLittleEndian, int count, out uint[] values)
    {
        values = [];

        if (entryOffset is 0)
            return false;

        ReadOnlySpan<byte> entry = header.Slice(entryOffset, 12);

        int type = ReadUInt16(entry.Slice(2, 2), isLittleEndian);
        uint entryCount = ReadUInt32(entry.Slice(4, 4), isLittleEndian);

        int valueSize = type switch
        {
            3 => 2,
            4 => 4,
            _ => 0
        };

        if (valueSize is 0 || entryCount != count)
            return false;

        int dataLength = count * valueSize;
        ReadOnlySpan<byte> data = entry.Slice(8, Math.Min(dataLength, 4));

        if (dataLength > 4)
        {
            uint dataOffset = ReadUInt32(entry.Slice(8, 4), isLittleEndian);

            if (dataOffset > header.Length - (long)dataLength)
                return false;

            data = header.Slice((int)dataOffset, dataLength);
        }

        values = new uint[count];

        for (var i = 0; i < count; i++)
        {
            values[i] = valueSize is 2
                ? ReadUInt16(data.Slice(i * 2, 2), isLittleEndian)
                : ReadUInt32(data.Slice(i * 4, 4), isLittleEndian);
        }

        return true;
    }

    /// <summary>
    /// Gets the largest size of a tiled TIFF page on one axis.
    /// </summary>
    ///
    /// <param name="pageSize">The page size on the axis.</param>
    /// <param name="tileSize">The tile size on the axis.</param>
    ///
    /// <returns>
    /// <paramref name="tileSize"/> when it exceeds the larger of <paramref name="pageSize"/> rounded up to a multiple of 16 and
    /// 512, or <paramref name="pageSize"/>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static int LargestTiffAxis(int pageSize, int tileSize)
    {
        long usualTileSize = Math.Max((pageSize + 15L) / 16 * 16, 512);

        return tileSize > usualTileSize ? tileSize : pageSize;
    }

    /// <summary>
    /// Attempts to read the smallest and the largest width and height of the embedded PNG or BMP images of an ICO file.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="dimensions">The image dimensions when successful.</param>
    ///
    /// <returns><c>true</c> if valid dimensions were read; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Requires a zero reserved field, image type 1 and at least one entry, and rejects a leading 256-byte ISO base-media
    /// <c>ftyp</c> box, whose size field matches the icon signature. Reads no dimensions when any entry's image header
    /// cannot be read or disagrees with the entry. An entry that a decoder takes for a PNG without its full signature also
    /// counts the size of its <c>IHDR</c>, and a bitmap entry whose width or height byte is 0 also counts 256 on that axis, the
    /// size at which some ImageMagick versions decode it.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadIcon(ReadOnlySpan<byte> header, out ImageDimensionRange dimensions)
    {
        dimensions = new ImageDimensionRange(0, 0, 0, 0);

        bool isFtypBox = header.Length >= 8 && header.Slice(4, 4).SequenceEqual("ftyp"u8);

        if (header.Length < 6 || !header[..4].SequenceEqual(_iconSignature) || isFtypBox)
            return false;

        int entryCount = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(4, 2));
        int directoryEnd = 6 + entryCount * 16;

        if (entryCount is 0 || directoryEnd > header.Length)
            return false;

        var minWidth = int.MaxValue;
        var minHeight = int.MaxValue;
        var maxWidth = 0;
        var maxHeight = 0;

        for (var i = 0; i < entryCount; i++)
        {
            ReadOnlySpan<byte> entry = header.Slice(6 + i * 16, 16);

            if (!TryReadIconImage(header, entry, directoryEnd, out ImageDimensions image, out ImageDimensions? decodedSize))
                return false;

            ImageDimensions[] sizes = decodedSize is null ? [image] : [image, decodedSize];

            foreach (ImageDimensions size in sizes)
            {
                minWidth = Math.Min(minWidth, size.Width);
                minHeight = Math.Min(minHeight, size.Height);
                maxWidth = Math.Max(maxWidth, size.Width);
                maxHeight = Math.Max(maxHeight, size.Height);
            }
        }

        dimensions = new ImageDimensionRange(minWidth, minHeight, maxWidth, maxHeight);

        return true;
    }

    /// <summary>
    /// Attempts to read the dimensions of the image an ICO directory entry points to, from its PNG or BMP header.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="entry">The 16-byte directory entry.</param>
    /// <param name="directoryEnd">The offset of the first byte after the directory.</param>
    /// <param name="dimensions">The parsed dimensions when successful.</param>
    /// <param name="decodedSize">
    /// The <c>IHDR</c> size of an image without the full PNG signature that a decoder still takes for a PNG, because its bytes 12
    /// to 16 are <c>IHDR</c> or it starts with the first four signature bytes; for another bitmap whose entry width or height
    /// byte is 0, its size with 256 on that axis; otherwise, <c>null</c>.
    /// </param>
    ///
    /// <returns>
    /// <c>true</c> if the image header lies after the directory, within the entry's size and <paramref name="header"/>, matches
    /// the entry, and any such <c>IHDR</c> size is valid; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadIconImage(
        ReadOnlySpan<byte> header,
        ReadOnlySpan<byte> entry,
        int directoryEnd,
        out ImageDimensions dimensions,
        out ImageDimensions? decodedSize
    )
    {
        dimensions = new ImageDimensions(0, 0);
        decodedSize = null;

        uint imageSize = BinaryPrimitives.ReadUInt32LittleEndian(entry.Slice(8, 4));
        uint imageOffset = BinaryPrimitives.ReadUInt32LittleEndian(entry.Slice(12, 4));

        if (imageOffset < directoryEnd || imageOffset >= header.Length)
            return false;

        var readableSize = (int)Math.Min(imageSize, (uint)(header.Length - imageOffset));
        ReadOnlySpan<byte> image = header.Slice((int)imageOffset, readableSize);

        bool isPng = image.Length >= 8 && image[..8].SequenceEqual(_pngSignature);
        bool hasSize = isPng ? TryReadPng(image, out dimensions) : TryReadIconBitmap(image, out dimensions);

        if (!hasSize)
            return false;

        // A decoder rewrites the first 12 bytes of such an image to the PNG signature and length, and decodes its IHDR size.
        bool hasHeaderChunkType = image.Length >= 16 && image.Slice(12, 4).SequenceEqual("IHDR"u8);
        bool hasSignatureStart = image.Length >= 4 && image[..4].SequenceEqual(_pngSignature.AsSpan(0, 4));

        switch (isPng)
        {
            case false when hasHeaderChunkType || hasSignatureStart:
            {
                if (image.Length < 24)
                    return false;

                uint width = BinaryPrimitives.ReadUInt32BigEndian(image.Slice(16, 4));
                uint height = BinaryPrimitives.ReadUInt32BigEndian(image.Slice(20, 4));

                if (!TryCreateDimensions(width, height, out ImageDimensions headerSize))
                    return false;

                decodedSize = headerSize;
                break;
            }
            case false when (entry[0] is 0 || entry[1] is 0):
                // Some ImageMagick versions decode a bitmap at 256 on each axis whose entry byte is 0.
                decodedSize = new ImageDimensions(entry[0] is 0 ? 256 : dimensions.Width, entry[1] is 0 ? 256 : dimensions.Height);
                break;
        }

        return MatchesIconEntrySize(entry[0], dimensions.Width) && MatchesIconEntrySize(entry[1], dimensions.Height);
    }

    /// <summary>
    /// Attempts to read the dimensions of an ICO image from its <c>BITMAPINFOHEADER</c>, whose height includes the AND mask.
    /// </summary>
    ///
    /// <param name="image">The image bytes, starting with the DIB header.</param>
    /// <param name="dimensions">The parsed dimensions when successful.</param>
    ///
    /// <returns><c>true</c> if valid dimensions were read; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Uses half the absolute stored height, rounded down.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadIconBitmap(ReadOnlySpan<byte> image, out ImageDimensions dimensions)
    {
        dimensions = new ImageDimensions(0, 0);

        if (image.Length < 40)
            return false;

        if (BinaryPrimitives.ReadUInt32LittleEndian(image[..4]) < 40)
            return false;

        int width = BinaryPrimitives.ReadInt32LittleEndian(image.Slice(4, 4));
        int height = BinaryPrimitives.ReadInt32LittleEndian(image.Slice(8, 4));

        return height is not int.MinValue && TryCreateDimensions(width, Math.Abs(height) / 2, out dimensions);
    }

    /// <summary>
    /// Determines whether an ICO image size matches its directory entry, where a stored 0 means 256 pixels or more.
    /// </summary>
    ///
    /// <param name="entrySize">The width or height byte of the directory entry.</param>
    /// <param name="imageSize">The width or height read from the image header.</param>
    ///
    /// <returns><c>true</c> if the sizes match; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool MatchesIconEntrySize(byte entrySize, int imageSize)
        => entrySize is 0 ? imageSize >= 256 : imageSize == entrySize;

    /// <summary>
    /// Attempts to read the smallest and largest image size of an AVIF or HEIC/HEIF file from its ISO base-media metadata.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="isWholeFile">Whether <paramref name="header"/> holds the whole file, so a top-level size 0 may run to the end.</param>
    /// <param name="dimensions">The smallest and largest size of the counted images when successful.</param>
    ///
    /// <returns><c>true</c> if valid dimensions were read; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Counts each image at its <c>ispe</c> size after its <c>clap</c> and <c>irot</c>, with a <c>clap</c> the cropped output in
    /// the smallest and the rotated uncropped extent in the largest size. The primary item and every other
    /// <see cref="IsTopLevelImage"/> item count in both sizes, and the items they reference through <see cref="TryReadLargestSize"/>
    /// in the largest size only. Reads no dimensions for an <c>ftyp</c> box with a 32-bit size of 256 or more, a sequence brand, a
    /// <c>moov</c> box, a repeated box it reads, more top-level images and references than the input limit, or a counted item
    /// without a size or whose largest size <see cref="TryReadLargestSize"/> cannot read.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadIsoBmff(ReadOnlySpan<byte> header, bool isWholeFile, out ImageDimensionRange dimensions)
    {
        dimensions = new ImageDimensionRange(0, 0, 0, 0);

        if (header.Length < 16 || !header.Slice(4, 4).SequenceEqual("ftyp"u8))
            return false;

        // A decoder such as SkiaSharp checks for ICO and WBMP first, which the bytes of a 32-bit size of 256 or more can form.
        if (BinaryPrimitives.ReadUInt32BigEndian(header[..4]) >= 256)
            return false;

        if (!TryReadBox(header, 0, isWholeFile, out _, out ReadOnlySpan<byte> fileType, out _) || fileType.Length < 8)
            return false;

        if (HasSequenceBrand(fileType))
            return false;

        if (!TryFindTopLevelMeta(header, isWholeFile, out ReadOnlySpan<byte> meta) || meta.Length < 4)
            return false;

        meta = meta[4..];

        if (!TryReadPrimaryItemId(meta, out uint primaryItemId))
            return false;

        if (!TryFindSingleBox(meta, "iprp"u8, out ReadOnlySpan<byte> properties))
            return false;

        if (!TryFindSingleBox(properties, "ipco"u8, out ReadOnlySpan<byte> propertyContainer))
            return false;

        if (!TryFindSingleBox(properties, "ipma"u8, out ReadOnlySpan<byte> associations))
            return false;

        if (!TryIndexProperties(propertyContainer, out List<int> propertyOffsets))
            return false;

        if (!TryIndexItemTypes(meta, out Dictionary<uint, HeifItem> items))
            return false;

        if (!TryIndexItemProperties(propertyContainer, propertyOffsets, associations, items))
            return false;

        if (!items.TryGetValue(primaryItemId, out HeifItem? primaryItem) || primaryItem.Size is not { } output)
            return false;

        if (!TryIndexItemReferences(meta, items))
            return false;

        bool hasDerivedItem = items.Values.Any(item => item.IsDerived);

        if (hasDerivedItem && !TryIndexItemLocations(header, meta, items))
            return false;

        var inputCount = 0;

        // A decoder decodes every input of a derived item at its full size, so the inputs count in the largest size only.
        if (!TryReadLargestSize(items, primaryItem, 0, [], ref inputCount, out int largestWidth, out int largestHeight))
            return false;

        int smallestWidth = output.MinWidth;
        int smallestHeight = output.MinHeight;

        // A decoder such as ImageMagick also decodes every other top-level image, so each counts in both sizes.
        foreach (HeifItem item in items.Values.Where(item => item != primaryItem && IsTopLevelImage(item)))
        {
            inputCount++;

            if (inputCount > _maximumDerivedInputs)
                return false;

            if (item.Size is not { } itemSize)
                return false;

            if (!TryReadLargestSize(items, item, 0, [], ref inputCount, out int itemWidth, out int itemHeight))
                return false;

            smallestWidth = Math.Min(smallestWidth, itemSize.MinWidth);
            smallestHeight = Math.Min(smallestHeight, itemSize.MinHeight);
            largestWidth = Math.Max(largestWidth, itemWidth);
            largestHeight = Math.Max(largestHeight, itemHeight);
        }

        dimensions = new ImageDimensionRange(smallestWidth, smallestHeight, largestWidth, largestHeight);

        return true;
    }

    /// <summary>
    /// Determines whether libheif lists an item as a top-level image.
    /// </summary>
    ///
    /// <param name="item">The item.</param>
    ///
    /// <returns>
    /// <c>true</c> if the item is not hidden, is not an <c>auxl</c> or <c>thmb</c> item of an existing master, and is not an
    /// <c>Exif</c>, <c>mime</c> or <c>uri </c> metadata item or an <c>infe</c> entry of version 0 or 1; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <remarks>
    /// A <c>dimg</c> input that is not hidden is a top-level image too.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool IsTopLevelImage(HeifItem item)
        => !item.IsHidden && !item.HasMaster && item.Type is not ("" or "Exif" or "mime" or "uri ");

    /// <summary>
    /// Attempts to read the largest size of an item: its own largest size, the largest size of every input of a <c>grid</c> or
    /// <c>iovl</c> item, and that of every auxiliary item and thumbnail that an <c>auxl</c> or <c>thmb</c> reference links to it.
    /// </summary>
    ///
    /// <param name="items">The items of the <c>meta</c> box by identifier.</param>
    /// <param name="item">The item.</param>
    /// <param name="depth">The number of items above <paramref name="item"/> whose references were followed.</param>
    /// <param name="ancestors">The items above <paramref name="item"/>, to detect a reference loop.</param>
    /// <param name="inputCount">The number of inputs, auxiliary items and thumbnails read so far, increased by those read.</param>
    /// <param name="width">The largest width when successful.</param>
    /// <param name="height">The largest height when successful.</param>
    ///
    /// <returns>
    /// <c>true</c> if the item is an <c>av01</c> or <c>hvc1</c> item with a size, or a <c>grid</c> or <c>iovl</c> item with a size,
    /// <c>dimg</c> inputs and an output size equal to its extent, a <c>grid</c> having one input per cell, and every input,
    /// auxiliary item and thumbnail can be read within the depth and input limits and without a loop; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadLargestSize(
        Dictionary<uint, HeifItem> items,
        HeifItem item,
        int depth,
        HashSet<HeifItem> ancestors,
        ref int inputCount,
        out int width,
        out int height
    )
    {
        width = 0;
        height = 0;

        if (item.Size is null)
            return false;

        width = item.Size.MaxWidth;
        height = item.Size.MaxHeight;

        if (item.Type is not ("av01" or "hvc1") && !item.IsDerived)
            return false;

        uint[] inputs = [];

        if (item.IsDerived)
        {
            if (item.OutputSize is null || item.OutputSize != item.Extent)
                return false;

            if (item.Inputs is not { Length: > 0 })
                return false;

            if (item.Type is "grid" && item.Inputs.Length != item.TileCount)
                return false;

            inputs = item.Inputs;
        }

        if (inputs.Length is 0 && item.AuxiliaryItemIds.Count is 0 && item.ThumbnailItemIds.Count is 0)
            return true;

        if (depth >= _maximumDerivedDepth || !ancestors.Add(item))
            return false;

        // A decoder decodes every input and every auxiliary image, such as the alpha plane, at its own size, and libvips decodes
        // a thumbnail at its own size too.
        bool hasReferences = TryAddLargestSizes(items, inputs, depth, ancestors, ref inputCount, ref width, ref height)
                             && TryAddLargestSizes(items, item.AuxiliaryItemIds, depth, ancestors, ref inputCount, ref width, ref height)
                             && TryAddLargestSizes(items, item.ThumbnailItemIds, depth, ancestors, ref inputCount, ref width, ref height);

        ancestors.Remove(item);

        return hasReferences;
    }

    /// <summary>
    /// Attempts to widen a largest size by the largest size of each referenced item.
    /// </summary>
    ///
    /// <param name="items">The items of the <c>meta</c> box by identifier.</param>
    /// <param name="itemIds">The identifiers of the referenced items.</param>
    /// <param name="depth">The depth of the item that references them.</param>
    /// <param name="ancestors">The items above the referenced items, to detect a reference loop.</param>
    /// <param name="inputCount">The number of inputs, auxiliary items and thumbnails read so far, increased by those read.</param>
    /// <param name="width">The largest width, widened when successful.</param>
    /// <param name="height">The largest height, widened when successful.</param>
    ///
    /// <returns>
    /// <c>true</c> if every referenced item exists and its largest size can be read within the input limit; otherwise,
    /// <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryAddLargestSizes(
        Dictionary<uint, HeifItem> items,
        IReadOnlyList<uint> itemIds,
        int depth,
        HashSet<HeifItem> ancestors,
        ref int inputCount,
        ref int width,
        ref int height
    )
    {
        foreach (uint t in itemIds)
        {
            inputCount++;

            if (inputCount > _maximumDerivedInputs || !items.TryGetValue(t, out HeifItem? referencedItem))
                return false;

            bool hasSize = TryReadLargestSize(
                items,
                referencedItem,
                depth + 1,
                ancestors,
                ref inputCount,
                out int referencedWidth,
                out int referencedHeight
            );

            if (!hasSize)
                return false;

            width = Math.Max(width, referencedWidth);
            height = Math.Max(height, referencedHeight);
        }

        return true;
    }

    /// <summary>
    /// Determines whether the major or a compatible brand of an <c>ftyp</c> box marks an image sequence.
    /// </summary>
    ///
    /// <param name="fileType">The <c>ftyp</c> box payload, at least 8 bytes long.</param>
    ///
    /// <returns><c>true</c> if a sequence brand is present; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool HasSequenceBrand(ReadOnlySpan<byte> fileType)
    {
        if (IsSequenceBrand(fileType[..4]))
            return true;

        for (var offset = 8; offset + 4 <= fileType.Length; offset += 4)
        {
            if (IsSequenceBrand(fileType.Slice(offset, 4)))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Determines whether a brand marks an AVIF or HEIF image sequence.
    /// </summary>
    ///
    /// <param name="brand">The four-character brand.</param>
    ///
    /// <returns><c>true</c> if the brand is a sequence brand; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool IsSequenceBrand(ReadOnlySpan<byte> brand)
        => brand.SequenceEqual("avis"u8)
           || brand.SequenceEqual("msf1"u8)
           || brand.SequenceEqual("hevc"u8)
           || brand.SequenceEqual("hevx"u8)
           || brand.SequenceEqual("hevm"u8)
           || brand.SequenceEqual("hevs"u8);

    /// <summary>
    /// Attempts to find the only top-level <c>meta</c> box among the top-level boxes that fit in the header bytes.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="isWholeFile">Whether <paramref name="header"/> holds the whole file, so a size of 0 may run to its end.</param>
    /// <param name="meta">The <c>meta</c> box payload when found.</param>
    ///
    /// <returns><c>true</c> if exactly one <c>meta</c> box and no <c>moov</c> box were found; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryFindTopLevelMeta(ReadOnlySpan<byte> header, bool isWholeFile, out ReadOnlySpan<byte> meta)
    {
        meta = default;

        var metaCount = 0;
        var offset = 0;

        while (TryReadBox(header, offset, isWholeFile, out ReadOnlySpan<byte> type, out ReadOnlySpan<byte> content, out offset))
        {
            if (type.SequenceEqual("moov"u8))
                return false;

            if (!type.SequenceEqual("meta"u8)) continue;

            meta = content;
            metaCount++;
        }

        return metaCount is 1;
    }

    /// <summary>
    /// Attempts to read the primary item identifier from the <c>pitm</c> box of a <c>meta</c> box.
    /// </summary>
    ///
    /// <param name="meta">The <c>meta</c> box payload after its version and flags.</param>
    /// <param name="itemId">The primary item identifier when successful.</param>
    ///
    /// <returns><c>true</c> if the identifier was read; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadPrimaryItemId(ReadOnlySpan<byte> meta, out uint itemId)
    {
        itemId = 0;

        if (!TryFindSingleBox(meta, "pitm"u8, out ReadOnlySpan<byte> primaryItem) || primaryItem.Length < 6)
            return false;

        if (primaryItem[0] is 0)
        {
            itemId = BinaryPrimitives.ReadUInt16BigEndian(primaryItem.Slice(4, 2));

            return true;
        }

        if (primaryItem.Length < 8)
            return false;

        itemId = BinaryPrimitives.ReadUInt32BigEndian(primaryItem.Slice(4, 4));

        return true;
    }

    /// <summary>
    /// Attempts to record the offset of every property in an <c>ipco</c> box, whose boxes must fill it exactly.
    /// </summary>
    ///
    /// <param name="propertyContainer">The <c>ipco</c> box payload.</param>
    /// <param name="propertyOffsets">The property offsets in index order, so index <c>n</c> is at position <c>n - 1</c>.</param>
    ///
    /// <returns>
    /// <c>true</c> if every property can be read and its <c>ispe</c> and <c>irot</c> properties are valid; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryIndexProperties(ReadOnlySpan<byte> propertyContainer, out List<int> propertyOffsets)
    {
        propertyOffsets = [];

        var offset = 0;

        while (offset < propertyContainer.Length)
        {
            propertyOffsets.Add(offset);

            if (!TryReadBox(propertyContainer, offset, false, out ReadOnlySpan<byte> type, out ReadOnlySpan<byte> property, out offset))
                return false;

            if (type.SequenceEqual("irot"u8) && property.IsEmpty)
                return false;

            if (type.SequenceEqual("ispe"u8) && !TryReadSpatialExtent(property, out _))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Attempts to read the properties that the <c>ipma</c> box associates with each item of the <c>iinf</c> box.
    /// </summary>
    ///
    /// <param name="propertyContainer">The <c>ipco</c> box payload.</param>
    /// <param name="propertyOffsets">The offsets of the <c>ipco</c> properties in index order.</param>
    /// <param name="associations">The <c>ipma</c> box payload.</param>
    /// <param name="items">The items by identifier, given the extent and size of each item whose properties are valid.</param>
    ///
    /// <returns><c>true</c> if every entry fits and no item has two entries; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryIndexItemProperties(
        ReadOnlySpan<byte> propertyContainer,
        List<int> propertyOffsets,
        ReadOnlySpan<byte> associations,
        Dictionary<uint, HeifItem> items
    )
    {
        if (associations.Length < 8)
            return false;

        int itemIdSize = associations[0] is 0 ? 2 : 4;
        int indexSize = (associations[3] & 0x01) is 0 ? 1 : 2;
        uint entryCount = BinaryPrimitives.ReadUInt32BigEndian(associations.Slice(4, 4));

        var offset = 8;

        for (uint i = 0; i < entryCount; i++)
        {
            if (offset + itemIdSize + 1 > associations.Length)
                return false;

            uint itemId = ReadItemId(associations.Slice(offset, itemIdSize));
            int indicesLength = associations[offset + itemIdSize] * indexSize;

            offset += itemIdSize + 1;

            if (offset + indicesLength > associations.Length)
                return false;

            ReadOnlySpan<byte> indices = associations.Slice(offset, indicesLength);

            offset += indicesLength;

            if (!items.TryGetValue(itemId, out HeifItem? item)) continue;

            if (item.HasAssociations)
                return false;

            item.HasAssociations = true;

            bool hasProperties = TryReadItemProperties(
                propertyContainer,
                propertyOffsets,
                indices,
                indexSize,
                out ImageDimensions extent,
                out ImageDimensionRange size
            );

            if (!hasProperties) continue;

            item.Extent = extent;
            item.Size = size;
        }

        return true;
    }

    /// <summary>
    /// Attempts to read the spatial extent of an item and its size after the transforms of its associated properties.
    /// </summary>
    ///
    /// <param name="propertyContainer">The <c>ipco</c> box payload.</param>
    /// <param name="propertyOffsets">The offsets of the <c>ipco</c> properties in index order.</param>
    /// <param name="indices">The property indices of the item's <c>ipma</c> entry.</param>
    /// <param name="indexSize">The size of one property index, 1 or 2.</param>
    /// <param name="extent">The item's spatial extent when successful.</param>
    /// <param name="output">
    /// The per-axis smaller and larger of the item's size after its <c>clap</c> and <c>irot</c> transforms and its extent after
    /// the same <c>irot</c> only, when successful.
    /// </param>
    ///
    /// <returns>
    /// <c>true</c> if the indices point at existing properties, exactly one <c>ispe</c>, no <c>iscl</c>, and at most one valid
    /// <c>clap</c> and one <c>irot</c>; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <remarks>
    /// Applies <c>clap</c> and <c>irot</c> in the order the associations list them; <c>imir</c> keeps the size.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadItemProperties(
        ReadOnlySpan<byte> propertyContainer,
        List<int> propertyOffsets,
        ReadOnlySpan<byte> indices,
        int indexSize,
        out ImageDimensions extent,
        out ImageDimensionRange output
    )
    {
        extent = new ImageDimensions(0, 0);
        output = new ImageDimensionRange(extent);

        List<int> itemPropertyOffsets = [];

        for (var offset = 0; offset < indices.Length; offset += indexSize)
        {
            int propertyIndex = ReadPropertyIndex(indices, offset, indexSize);

            if (propertyIndex is 0) continue;

            if (propertyIndex > propertyOffsets.Count)
                return false;

            itemPropertyOffsets.Add(propertyOffsets[propertyIndex - 1]);
        }

        var hasExtent = false;

        foreach (int propertyOffset in itemPropertyOffsets)
        {
            TryReadBox(propertyContainer, propertyOffset, false, out ReadOnlySpan<byte> type, out ReadOnlySpan<byte> property, out _);

            if (!type.SequenceEqual("ispe"u8)) continue;

            if (hasExtent || !TryReadSpatialExtent(property, out extent))
                return false;

            hasExtent = true;
        }

        if (!hasExtent)
            return false;

        int width = extent.Width;
        int height = extent.Height;
        int uncroppedWidth = extent.Width;
        int uncroppedHeight = extent.Height;

        var hasRotation = false;
        var hasCrop = false;

        foreach (int propertyOffset in itemPropertyOffsets)
        {
            TryReadBox(propertyContainer, propertyOffset, false, out ReadOnlySpan<byte> type, out ReadOnlySpan<byte> property, out _);

            if (type.SequenceEqual("iscl"u8))
                return false;

            if (type.SequenceEqual("irot"u8))
            {
                if (hasRotation)
                    return false;

                if ((property[0] & 0x01) is 1)
                {
                    (width, height) = (height, width);
                    (uncroppedWidth, uncroppedHeight) = (uncroppedHeight, uncroppedWidth);
                }

                hasRotation = true;
            }
            else if (type.SequenceEqual("clap"u8))
            {
                if (hasCrop || !TryCropToCleanAperture(property, ref width, ref height))
                    return false;

                hasCrop = true;
            }
        }

        // A decoder decodes the whole coded image before it crops, so the uncropped extent bounds the largest size.
        output = new ImageDimensionRange(
            Math.Min(width, uncroppedWidth),
            Math.Min(height, uncroppedHeight),
            Math.Max(width, uncroppedWidth),
            Math.Max(height, uncroppedHeight)
        );

        return true;
    }

    /// <summary>
    /// Reads one property index of an <c>ipma</c> entry, without its essential bit.
    /// </summary>
    ///
    /// <param name="indices">The entry's property indices.</param>
    /// <param name="offset">The index offset.</param>
    /// <param name="indexSize">The size of one index, 1 or 2.</param>
    ///
    /// <returns>The one-based property index, or 0 for no property.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static int ReadPropertyIndex(ReadOnlySpan<byte> indices, int offset, int indexSize) => indexSize is 1
        ? indices[offset] & 0x7F
        : BinaryPrimitives.ReadUInt16BigEndian(indices.Slice(offset, 2)) & 0x7FFF;

    /// <summary>
    /// Attempts to crop a size to the clean aperture of a <c>clap</c> property.
    /// </summary>
    ///
    /// <param name="property">The <c>clap</c> payload.</param>
    /// <param name="width">The width to crop, replaced by the clean aperture width when successful.</param>
    /// <param name="height">The height to crop, replaced by the clean aperture height when successful.</param>
    ///
    /// <returns>
    /// <c>true</c> if both clean aperture sizes are positive whole numbers no larger than the size and the window lies within
    /// the image; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryCropToCleanAperture(ReadOnlySpan<byte> property, ref int width, ref int height)
    {
        if (property.Length < 32)
            return false;

        if (!TryDivideExactly(property[..4], property.Slice(4, 4), out long croppedWidth))
            return false;

        if (!TryDivideExactly(property.Slice(8, 4), property.Slice(12, 4), out long croppedHeight))
            return false;

        if (croppedWidth is 0 || croppedHeight is 0 || croppedWidth > width || croppedHeight > height)
            return false;

        if (!IsApertureWithinImage(width, croppedWidth, property.Slice(16, 4), property.Slice(20, 4)))
            return false;

        if (!IsApertureWithinImage(height, croppedHeight, property.Slice(24, 4), property.Slice(28, 4)))
            return false;

        width = (int)croppedWidth;
        height = (int)croppedHeight;

        return true;
    }

    /// <summary>
    /// Determines whether a clean aperture window, centred at <c>(size - 1) / 2</c> plus its offset, lies within the image on one
    /// axis.
    /// </summary>
    ///
    /// <param name="size">The image size on the axis.</param>
    /// <param name="cropSize">The clean aperture size on the axis, no larger than <paramref name="size"/>.</param>
    /// <param name="offsetNumerator">The four big-endian bytes of the signed offset numerator.</param>
    /// <param name="offsetDenominator">The four big-endian bytes of the unsigned offset denominator.</param>
    ///
    /// <returns>
    /// <c>true</c> if the denominator is not 0 and the window <c>centre ± (cropSize - 1) / 2</c> lies within
    /// <c>[0, size - 1]</c>; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool IsApertureWithinImage(
        long size,
        long cropSize,
        ReadOnlySpan<byte> offsetNumerator,
        ReadOnlySpan<byte> offsetDenominator
    )
    {
        int numerator = BinaryPrimitives.ReadInt32BigEndian(offsetNumerator);
        uint denominator = BinaryPrimitives.ReadUInt32BigEndian(offsetDenominator);

        if (denominator is 0)
            return false;

        // Both window edges stay inside when |2 * offset| <= size - cropSize, scaled here by the denominator.
        long margin = (size - cropSize) * denominator;
        long doubledOffset = 2L * numerator;

        return doubledOffset >= -margin && doubledOffset <= margin;
    }

    /// <summary>
    /// Attempts to divide two big-endian unsigned 32-bit values to a whole number.
    /// </summary>
    ///
    /// <param name="numerator">The four numerator bytes.</param>
    /// <param name="denominator">The four denominator bytes.</param>
    /// <param name="quotient">The quotient when successful.</param>
    ///
    /// <returns><c>true</c> if the denominator is not 0 and divides the numerator; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryDivideExactly(ReadOnlySpan<byte> numerator, ReadOnlySpan<byte> denominator, out long quotient)
    {
        quotient = 0;

        uint dividend = BinaryPrimitives.ReadUInt32BigEndian(numerator);
        uint divisor = BinaryPrimitives.ReadUInt32BigEndian(denominator);

        if (divisor is 0 || dividend % divisor is not 0)
            return false;

        quotient = dividend / divisor;

        return true;
    }

    /// <summary>
    /// Attempts to read the item identifier and item type of every <c>infe</c> entry of the <c>iinf</c> box of a <c>meta</c> box.
    /// </summary>
    ///
    /// <param name="meta">The <c>meta</c> box payload after its version and flags.</param>
    /// <param name="items">The items by identifier when successful.</param>
    ///
    /// <returns><c>true</c> if every entry can be read and no item has two entries; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryIndexItemTypes(ReadOnlySpan<byte> meta, out Dictionary<uint, HeifItem> items)
    {
        items = [];

        if (!TryFindSingleBox(meta, "iinf"u8, out ReadOnlySpan<byte> itemInfo) || itemInfo.Length < 6)
            return false;

        int entriesOffset = itemInfo[0] is 0 ? 6 : 8;

        if (entriesOffset > itemInfo.Length)
            return false;

        ReadOnlySpan<byte> entries = itemInfo[entriesOffset..];

        var offset = 0;

        while (offset < entries.Length)
        {
            if (!TryReadBox(entries, offset, false, out ReadOnlySpan<byte> type, out ReadOnlySpan<byte> entry, out offset))
                return false;

            if (!type.SequenceEqual("infe"u8)) continue;

            if (!TryReadItemInfoEntry(entry, out uint itemId, out ReadOnlySpan<byte> itemType, out bool isHidden))
                return false;

            if (!items.TryAdd(itemId, new HeifItem(Encoding.Latin1.GetString(itemType), isHidden)))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Attempts to read the item identifier and item type of an <c>infe</c> box.
    /// </summary>
    ///
    /// <param name="entry">The <c>infe</c> box payload, starting with its version and flags.</param>
    /// <param name="itemId">The item identifier when successful.</param>
    /// <param name="itemType">The four-character item type, or empty for version 0 or 1.</param>
    /// <param name="isHidden">Whether the lowest flag bit of an entry of version 2 or 3 hides the item.</param>
    ///
    /// <returns><c>true</c> if the entry has version 0 to 3 and holds its fields; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadItemInfoEntry(
        ReadOnlySpan<byte> entry,
        out uint itemId,
        out ReadOnlySpan<byte> itemType,
        out bool isHidden
    )
    {
        itemId = 0;
        itemType = default;
        isHidden = false;

        if (entry.Length < 6)
            return false;

        isHidden = entry[0] >= 2 && (entry[3] & 0x01) is not 0;

        switch (entry[0])
        {
            case 0 or 1:
                itemId = BinaryPrimitives.ReadUInt16BigEndian(entry.Slice(4, 2));

                return true;
            case 2 when entry.Length >= 12:
                itemId = BinaryPrimitives.ReadUInt16BigEndian(entry.Slice(4, 2));
                itemType = entry.Slice(8, 4);

                return true;
            case 3 when entry.Length >= 14:
                itemId = BinaryPrimitives.ReadUInt32BigEndian(entry.Slice(4, 4));
                itemType = entry.Slice(10, 4);

                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Attempts to read the output size of every <c>grid</c> and <c>iovl</c> item from its data, which the <c>iloc</c> box of a
    /// <c>meta</c> box locates.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="meta">The <c>meta</c> box payload after its version and flags.</param>
    /// <param name="items">
    /// The items by identifier, given the output size and grid cell count of each derived item whose location has one extent
    /// in this file that starts within <paramref name="header"/> or the <c>idat</c> box and holds valid data.
    /// </param>
    ///
    /// <returns><c>true</c> if every location fits and no derived item has two locations; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Supports <c>iloc</c> versions 0 to 2 and construction methods 0 (file offset) and 1 (<c>idat</c> offset).
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryIndexItemLocations(ReadOnlySpan<byte> header, ReadOnlySpan<byte> meta, Dictionary<uint, HeifItem> items)
    {
        if (!TryFindSingleBox(meta, "iloc"u8, out ReadOnlySpan<byte> locations) || locations.Length < 6)
            return false;

        int version = locations[0];
        int offsetSize = locations[4] >> 4;
        int lengthSize = locations[4] & 0x0F;
        int baseOffsetSize = locations[5] >> 4;
        int indexSize = version is 0 ? 0 : locations[5] & 0x0F;

        if (version > 2)
            return false;

        if (!IsLocationFieldSize(offsetSize) || !IsLocationFieldSize(lengthSize))
            return false;

        if (!IsLocationFieldSize(baseOffsetSize) || !IsLocationFieldSize(indexSize))
            return false;

        bool hasItemDataBox = TryFindSingleBox(meta, "idat"u8, out ReadOnlySpan<byte> itemDataBox);

        var offset = 6;
        int itemIdSize = version is 2 ? 4 : 2;

        if (!TryReadLocationField(locations, ref offset, itemIdSize, out ulong itemCount))
            return false;

        for (ulong i = 0; i < itemCount; i++)
        {
            if (!TryReadLocationField(locations, ref offset, itemIdSize, out ulong itemId))
                return false;

            ulong constructionMethod = 0;

            if (version is not 0 && !TryReadLocationField(locations, ref offset, 2, out constructionMethod))
                return false;

            if (!TryReadLocationField(locations, ref offset, 2, out ulong dataReferenceIndex))
                return false;

            if (!TryReadLocationField(locations, ref offset, baseOffsetSize, out ulong baseOffset))
                return false;

            if (!TryReadLocationField(locations, ref offset, 2, out ulong extentCount))
                return false;

            int extentSize = indexSize + offsetSize + lengthSize;
            ulong extentsLength = extentCount * (ulong)extentSize;

            if (extentSize is 0 && extentCount > 1)
                return false;

            if (extentsLength > (ulong)(locations.Length - offset))
                return false;

            int extentOffset = offset + indexSize;

            offset += (int)extentsLength;

            if (!items.TryGetValue((uint)itemId, out HeifItem? item) || !item.IsDerived) continue;

            if (item.HasLocation)
                return false;

            item.HasLocation = true;

            ulong method = constructionMethod & 0x0F;

            if (extentCount is not 1 || dataReferenceIndex is not 0 || method > 1) continue;

            if (method is 1 && !hasItemDataBox) continue;

            TryReadLocationField(locations, ref extentOffset, offsetSize, out ulong dataOffset);
            TryReadLocationField(locations, ref extentOffset, lengthSize, out ulong dataLength);

            if (dataLength is 0 || baseOffset > int.MaxValue || dataOffset > int.MaxValue) continue;

            ReadOnlySpan<byte> source = method is 0 ? header : itemDataBox;

            long start = (long)baseOffset + (long)dataOffset;

            if (start >= source.Length) continue;

            var readableLength = (int)Math.Min(dataLength, (ulong)(source.Length - start));

            ReadOnlySpan<byte> itemData = source.Slice((int)start, readableLength);

            if (!TryReadDerivedImageSize(itemData, item.Type is "grid", out ImageDimensions outputSize, out int tileCount)) continue;

            item.OutputSize = outputSize;
            item.TileCount = tileCount;
        }

        return true;
    }

    /// <summary>
    /// Attempts to read the <c>dimg</c>, <c>auxl</c> and <c>thmb</c> references of the <c>iref</c> box of a <c>meta</c> box.
    /// </summary>
    ///
    /// <param name="meta">The <c>meta</c> box payload after its version and flags.</param>
    /// <param name="items">
    /// The items by identifier, given the input identifiers of each item that a <c>dimg</c> box starts at, the identifiers of
    /// the auxiliary items and thumbnails that an <c>auxl</c> or <c>thmb</c> box links to each item, and whether such a box
    /// gives an item an existing master.
    /// </param>
    ///
    /// <returns>
    /// <c>true</c> if at most one <c>iref</c> box, of version 0 or 1, is present, every reference fits it exactly, and no item has
    /// two <c>dimg</c> boxes; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <remarks>
    /// Version 0 uses 16-bit item identifiers, version 1 32-bit ones.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryIndexItemReferences(ReadOnlySpan<byte> meta, Dictionary<uint, HeifItem> items)
    {
        if (!TryFindOptionalBox(meta, "iref"u8, out ReadOnlySpan<byte> references, out bool hasReferences))
            return false;

        if (!hasReferences)
            return true;

        if (references.Length < 4 || references[0] > 1)
            return false;

        int itemIdSize = references[0] is 0 ? 2 : 4;
        var offset = 4;

        while (offset < references.Length)
        {
            if (!TryReadBox(references, offset, false, out ReadOnlySpan<byte> type, out ReadOnlySpan<byte> reference, out offset))
                return false;

            bool isDerivation = type.SequenceEqual("dimg"u8);
            bool isAuxiliary = type.SequenceEqual("auxl"u8);
            bool isThumbnail = type.SequenceEqual("thmb"u8);

            if (!isDerivation && !isAuxiliary && !isThumbnail) continue;

            if (reference.Length < itemIdSize + 2)
                return false;

            uint fromItemId = ReadItemId(reference[..itemIdSize]);
            int referenceCount = BinaryPrimitives.ReadUInt16BigEndian(reference.Slice(itemIdSize, 2));

            if (reference.Length != itemIdSize + 2 + referenceCount * itemIdSize)
                return false;

            var toItemIds = new uint[referenceCount];

            for (var i = 0; i < referenceCount; i++)
            {
                toItemIds[i] = ReadItemId(reference.Slice(itemIdSize + 2 + i * itemIdSize, itemIdSize));
            }

            if (isAuxiliary || isThumbnail)
            {
                LinkToMasters(items, fromItemId, toItemIds, isAuxiliary);

                continue;
            }

            if (!items.TryGetValue(fromItemId, out HeifItem? item)) continue;

            if (item.Inputs is not null)
                return false;

            item.Inputs = toItemIds;
        }

        return true;
    }

    /// <summary>
    /// Records an <c>auxl</c> or <c>thmb</c> reference: the item gets a master when one of its targets exists, and each existing
    /// target gets the item as an auxiliary item or a thumbnail.
    /// </summary>
    ///
    /// <param name="items">The items of the <c>meta</c> box by identifier.</param>
    /// <param name="fromItemId">The identifier of the auxiliary item or thumbnail.</param>
    /// <param name="toItemIds">The identifiers of its masters.</param>
    /// <param name="isAuxiliary">Whether the reference is an <c>auxl</c>; otherwise, it is a <c>thmb</c>.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static void LinkToMasters(Dictionary<uint, HeifItem> items, uint fromItemId, uint[] toItemIds, bool isAuxiliary)
    {
        foreach (uint toItemId in toItemIds)
        {
            if (!items.TryGetValue(toItemId, out HeifItem? master)) continue;

            if (items.TryGetValue(fromItemId, out HeifItem? item))
            {
                item.HasMaster = true;
            }

            List<uint> linkedItemIds = isAuxiliary ? master.AuxiliaryItemIds : master.ThumbnailItemIds;

            linkedItemIds.Add(fromItemId);
        }
    }

    /// <summary>
    /// Reads a big-endian item identifier of 2 or 4 bytes.
    /// </summary>
    ///
    /// <param name="value">The identifier bytes, 2 or 4 long.</param>
    ///
    /// <returns>The item identifier.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static uint ReadItemId(ReadOnlySpan<byte> value) => value.Length is 2
        ? BinaryPrimitives.ReadUInt16BigEndian(value)
        : BinaryPrimitives.ReadUInt32BigEndian(value);

    /// <summary>
    /// Determines whether an <c>iloc</c> offset, length or index field size is one of 0, 4 or 8 bytes.
    /// </summary>
    ///
    /// <param name="size">The field size in bytes.</param>
    ///
    /// <returns><c>true</c> if the size is valid; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool IsLocationFieldSize(int size) => size is 0 or 4 or 8;

    /// <summary>
    /// Attempts to read a big-endian <c>iloc</c> field of 0, 2, 4 or 8 bytes and move the offset past it.
    /// </summary>
    ///
    /// <param name="locations">The <c>iloc</c> box payload.</param>
    /// <param name="offset">The field offset, moved past the field when successful.</param>
    /// <param name="size">The field size in bytes; 0 reads the value 0.</param>
    /// <param name="value">The field value when successful.</param>
    ///
    /// <returns><c>true</c> if the field fits in <paramref name="locations"/>; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadLocationField(ReadOnlySpan<byte> locations, ref int offset, int size, out ulong value)
    {
        value = 0;

        if (size > locations.Length - offset)
            return false;

        ReadOnlySpan<byte> field = locations.Slice(offset, size);

        value = size switch
        {
            2 => BinaryPrimitives.ReadUInt16BigEndian(field),
            4 => BinaryPrimitives.ReadUInt32BigEndian(field),
            8 => BinaryPrimitives.ReadUInt64BigEndian(field),
            _ => 0
        };

        offset += size;

        return true;
    }

    /// <summary>
    /// Attempts to read the output size of a <c>grid</c> or <c>iovl</c> derived image from its item data.
    /// </summary>
    ///
    /// <param name="itemData">The item data.</param>
    /// <param name="isGrid">Whether the item is a <c>grid</c>; otherwise, it is an <c>iovl</c>.</param>
    /// <param name="dimensions">The output size when successful.</param>
    /// <param name="tileCount">The number of grid cells, rows times columns, or 0 for an <c>iovl</c>, when successful.</param>
    ///
    /// <returns><c>true</c> if version 0 data with a valid output size was read; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// A set lowest flag bit selects 32-bit size fields.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadDerivedImageSize(
        ReadOnlySpan<byte> itemData,
        bool isGrid,
        out ImageDimensions dimensions,
        out int tileCount
    )
    {
        dimensions = new ImageDimensions(0, 0);
        tileCount = 0;

        if (itemData.Length < 2 || itemData[0] is not 0)
            return false;

        int fieldSize = (itemData[1] & 0x01) is 0 ? 2 : 4;
        int sizeOffset = isGrid ? 4 : 10;

        if (itemData.Length < sizeOffset + 2 * fieldSize)
            return false;

        ReadOnlySpan<byte> sizes = itemData.Slice(sizeOffset, 2 * fieldSize);

        if (isGrid)
        {
            tileCount = (itemData[2] + 1) * (itemData[3] + 1);
        }

        long width = fieldSize is 2 ? BinaryPrimitives.ReadUInt16BigEndian(sizes) : BinaryPrimitives.ReadUInt32BigEndian(sizes);
        long height = fieldSize is 2
            ? BinaryPrimitives.ReadUInt16BigEndian(sizes[2..])
            : BinaryPrimitives.ReadUInt32BigEndian(sizes[4..]);

        return width <= int.MaxValue && height <= int.MaxValue && TryCreateDimensions((int)width, (int)height, out dimensions);
    }

    /// <summary>
    /// Attempts to read dimensions from an <c>ispe</c> property payload.
    /// </summary>
    ///
    /// <param name="property">The <c>ispe</c> payload, starting with its version and flags.</param>
    /// <param name="dimensions">The parsed dimensions when successful.</param>
    ///
    /// <returns><c>true</c> if valid dimensions were read; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadSpatialExtent(ReadOnlySpan<byte> property, out ImageDimensions dimensions)
    {
        dimensions = new ImageDimensions(0, 0);

        if (property.Length < 12)
            return false;

        uint width = BinaryPrimitives.ReadUInt32BigEndian(property.Slice(4, 4));
        uint height = BinaryPrimitives.ReadUInt32BigEndian(property.Slice(8, 4));

        return width <= int.MaxValue && height <= int.MaxValue && TryCreateDimensions((int)width, (int)height, out dimensions);
    }

    /// <summary>
    /// Attempts to find the only box of the specified type among nested sibling boxes that fill their parent exactly.
    /// </summary>
    ///
    /// <param name="data">The sibling boxes.</param>
    /// <param name="boxType">The four-character box type.</param>
    /// <param name="content">The box payload when found.</param>
    ///
    /// <returns><c>true</c> if every sibling can be read and exactly one has the type; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryFindSingleBox(ReadOnlySpan<byte> data, ReadOnlySpan<byte> boxType, out ReadOnlySpan<byte> content)
        => TryFindOptionalBox(data, boxType, out content, out bool isFound) && isFound;

    /// <summary>
    /// Attempts to find the box of the specified type, if any, among nested sibling boxes that fill their parent exactly.
    /// </summary>
    ///
    /// <param name="data">The sibling boxes.</param>
    /// <param name="boxType">The four-character box type.</param>
    /// <param name="content">The box payload when found.</param>
    /// <param name="isFound">Whether a box of the type was found.</param>
    ///
    /// <returns><c>true</c> if every sibling can be read and at most one has the type; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryFindOptionalBox(
        ReadOnlySpan<byte> data,
        ReadOnlySpan<byte> boxType,
        out ReadOnlySpan<byte> content,
        out bool isFound
    )
    {
        content = default;
        isFound = false;

        var offset = 0;

        while (offset < data.Length)
        {
            if (!TryReadBox(data, offset, false, out ReadOnlySpan<byte> type, out ReadOnlySpan<byte> box, out offset))
                return false;

            if (!type.SequenceEqual(boxType)) continue;

            if (isFound)
                return false;

            content = box;
            isFound = true;
        }

        return true;
    }

    /// <summary>
    /// Attempts to read an ISO base-media box header at the specified offset.
    /// </summary>
    ///
    /// <param name="data">The sibling boxes.</param>
    /// <param name="offset">The box offset.</param>
    /// <param name="allowsSizeToEnd">Whether a size of 0 runs to the end, which holds only at the top level of a whole file.</param>
    /// <param name="type">The four-character box type.</param>
    /// <param name="content">The box payload.</param>
    /// <param name="nextOffset">The offset of the next sibling box.</param>
    ///
    /// <returns><c>true</c> if a well-formed box that fits in <paramref name="data"/> was read; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadBox(
        ReadOnlySpan<byte> data,
        int offset,
        bool allowsSizeToEnd,
        out ReadOnlySpan<byte> type,
        out ReadOnlySpan<byte> content,
        out int nextOffset
    )
    {
        type = default;
        content = default;
        nextOffset = data.Length;

        if (offset < 0 || offset > data.Length - 8)
            return false;

        long size = BinaryPrimitives.ReadUInt32BigEndian(data.Slice(offset, 4));

        var headerSize = 8;

        switch (size)
        {
            case 1 when offset > data.Length - 16:
                return false;
            case 1:
            {
                ulong largeSize = BinaryPrimitives.ReadUInt64BigEndian(data.Slice(offset + 8, 8));

                if (largeSize > long.MaxValue)
                    return false;

                size = (long)largeSize;
                headerSize = 16;

                break;
            }
            case 0 when !allowsSizeToEnd:
                return false;
            case 0:
                size = data.Length - offset;
                break;
        }

        if (size < headerSize || size > data.Length - offset)
            return false;

        var end = (int)(offset + size);

        type = data.Slice(offset + 4, 4);
        content = data[(offset + headerSize)..end];
        nextOffset = end;

        return true;
    }

    /// <summary>
    /// Reads an unsigned 16-bit integer in the specified byte order.
    /// </summary>
    ///
    /// <param name="value">The span containing at least two bytes.</param>
    /// <param name="isLittleEndian">Whether the value is little-endian.</param>
    ///
    /// <returns>The decoded integer.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static ushort ReadUInt16(ReadOnlySpan<byte> value, bool isLittleEndian) => isLittleEndian
        ? BinaryPrimitives.ReadUInt16LittleEndian(value)
        : BinaryPrimitives.ReadUInt16BigEndian(value);

    /// <summary>
    /// Reads an unsigned 32-bit integer in the specified byte order.
    /// </summary>
    ///
    /// <param name="value">The span containing at least four bytes.</param>
    /// <param name="isLittleEndian">Whether the value is little-endian.</param>
    ///
    /// <returns>The decoded integer.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static uint ReadUInt32(ReadOnlySpan<byte> value, bool isLittleEndian) => isLittleEndian
        ? BinaryPrimitives.ReadUInt32LittleEndian(value)
        : BinaryPrimitives.ReadUInt32BigEndian(value);

    /// <summary>
    /// Attempts to read extended WebP dimensions from a VP8X chunk.
    /// </summary>
    ///
    /// <param name="chunk">The chunk payload bytes.</param>
    /// <param name="dimensions">The parsed dimensions when successful.</param>
    ///
    /// <returns><c>true</c> if the payload is exactly 10 bytes and valid dimensions were read; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool TryReadVp8X(ReadOnlySpan<byte> chunk, out ImageDimensions dimensions)
    {
        dimensions = new ImageDimensions(0, 0);

        // ImageSharp reads 10 bytes whatever the chunk size, and the next chunk header right after them.
        if (chunk.Length is not 10)
            return false;

        int width = 1 + ReadUInt24LittleEndian(chunk[4..7]);
        int height = 1 + ReadUInt24LittleEndian(chunk[7..10]);

        return TryCreateDimensions(width, height, out dimensions);
    }

    /// <summary>
    /// Attempts to read lossless WebP dimensions from a VP8L chunk.
    /// </summary>
    ///
    /// <param name="chunk">The chunk payload bytes.</param>
    /// <param name="dimensions">The parsed dimensions when successful.</param>
    ///
    /// <returns><c>true</c> if valid dimensions were read; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool TryReadVp8L(ReadOnlySpan<byte> chunk, out ImageDimensions dimensions)
    {
        dimensions = new ImageDimensions(0, 0);

        if (!HasVp8LHeader(chunk))
            return false;

        int width = 1 + (((chunk[2] & 0x3F) << 8) | chunk[1]);
        int height = 1 + (((chunk[4] & 0x0F) << 10) | (chunk[3] << 2) | ((chunk[2] & 0xC0) >> 6));

        return TryCreateDimensions(width, height, out dimensions);
    }

    /// <summary>
    /// Attempts to read lossy WebP dimensions from a VP8 chunk.
    /// </summary>
    ///
    /// <param name="chunk">The chunk payload bytes.</param>
    /// <param name="dimensions">The parsed dimensions when successful.</param>
    ///
    /// <returns><c>true</c> if valid dimensions were read; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool TryReadVp8(ReadOnlySpan<byte> chunk, out ImageDimensions dimensions)
    {
        dimensions = new ImageDimensions(0, 0);

        if (!HasVp8Header(chunk))
            return false;

        int width = BinaryPrimitives.ReadUInt16LittleEndian(chunk.Slice(6, 2)) & 0x3FFF;
        int height = BinaryPrimitives.ReadUInt16LittleEndian(chunk.Slice(8, 2)) & 0x3FFF;

        return TryCreateDimensions(width, height, out dimensions);
    }

    /// <summary>
    /// Attempts to create image dimensions from a 64-bit width and height.
    /// </summary>
    ///
    /// <param name="width">The image width in pixels.</param>
    /// <param name="height">The image height in pixels.</param>
    /// <param name="dimensions">The resulting image dimensions.</param>
    ///
    /// <returns><c>true</c> if both dimensions are positive and at most <see cref="int.MaxValue"/>; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryCreateDimensions(long width, long height, out ImageDimensions dimensions)
    {
        dimensions = new ImageDimensions(0, 0);

        if (width > int.MaxValue || height > int.MaxValue)
            return false;

        return TryCreateDimensions((int)width, (int)height, out dimensions);
    }

    /// <summary>
    /// Attempts to create image dimensions whose width and height are both positive.
    /// </summary>
    ///
    /// <param name="width">The image width in pixels.</param>
    /// <param name="height">The image height in pixels.</param>
    /// <param name="dimensions">The resulting image dimensions.</param>
    ///
    /// <returns><c>true</c> if both dimensions are positive; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool TryCreateDimensions(int width, int height, out ImageDimensions dimensions)
    {
        dimensions = new ImageDimensions(width, height);

        if (width <= 0)
            return false;

        return height > 0;
    }

    /// <summary>
    /// Checks for a PNG signature and an IHDR chunk of 13 bytes with sufficient dimension data.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    ///
    /// <returns><c>true</c> if the header matches; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool HasPngHeader(ReadOnlySpan<byte> header)
    {
        if (header.Length < 24)
            return false;

        bool hasHeaderChunk = header.Slice(12, 4).SequenceEqual("IHDR"u8) && BinaryPrimitives.ReadUInt32BigEndian(header.Slice(8, 4)) is 13;

        return header[..8].SequenceEqual(_pngSignature) && hasHeaderChunk;
    }

    /// <summary>
    /// Checks for a GIF87a or GIF89a signature and sufficient dimension data.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    ///
    /// <returns><c>true</c> if the header matches; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool HasGifHeader(ReadOnlySpan<byte> header)
    {
        if (header.Length < 10)
            return false;

        return header[..6].SequenceEqual("GIF87a"u8) || header[..6].SequenceEqual("GIF89a"u8);
    }

    /// <summary>
    /// Checks for a JPEG start-of-image marker and minimum header length.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    ///
    /// <returns><c>true</c> if the header matches; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool HasJpegHeader(ReadOnlySpan<byte> header)
    {
        if (header.Length < 4)
            return false;

        if (header[0] is not 0xFF)
            return false;

        return header[1] is 0xD8;
    }

    /// <summary>
    /// Checks whether a JPEG marker is a restart marker, which has no segment length field.
    /// </summary>
    ///
    /// <param name="marker">The JPEG marker.</param>
    ///
    /// <returns><c>true</c> if the marker is one of <c>0xD0</c> to <c>0xD7</c>; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// <c>TEM</c> (<c>0x01</c>) stands alone too, but ImageSharp reads a segment length after it, so it is not skipped.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsStandaloneJpegMarker(byte marker) => marker is >= 0xD0 and <= 0xD7;

    /// <summary>
    /// Determines whether a JPEG marker starts a segment that may come before the first frame and is skipped by its length.
    /// </summary>
    ///
    /// <param name="marker">The JPEG marker.</param>
    ///
    /// <returns>
    /// <c>true</c> if the marker is <c>DHT</c>, <c>DAC</c>, <c>DQT</c>, <c>DRI</c>, an <c>APPn</c> or <c>COM</c>; otherwise,
    /// <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool IsSkippableJpegMarker(byte marker) => marker is 0xC4 or 0xCC or 0xDB or 0xDD or >= 0xE0 and <= 0xEF or 0xFE;

    /// <summary>
    /// Checks whether a JPEG segment length fits within the available header bytes.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="offset">The segment offset.</param>
    /// <param name="segmentLength">The declared segment length.</param>
    ///
    /// <returns><c>true</c> if the segment length is valid; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool HasValidSegmentLength(ReadOnlySpan<byte> header, int offset, int segmentLength)
    {
        if (segmentLength < 2)
            return false;

        return offset + segmentLength <= header.Length;
    }

    /// <summary>
    /// Checks for RIFF and WebP signatures and the minimum header length.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    ///
    /// <returns><c>true</c> if the header matches; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool HasWebPHeader(ReadOnlySpan<byte> header)
    {
        if (header.Length < 25)
            return false;

        return header[..4].SequenceEqual("RIFF"u8) && header.Slice(8, 4).SequenceEqual("WEBP"u8);
    }

    /// <summary>
    /// Attempts to read WebP dimensions from a <c>VP8 </c> or <c>VP8L</c> chunk.
    /// </summary>
    ///
    /// <param name="chunkType">The four-byte chunk identifier.</param>
    /// <param name="chunk">The available chunk payload bytes.</param>
    /// <param name="dimensions">The parsed dimensions when successful.</param>
    ///
    /// <returns><c>true</c> if valid dimensions were read; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool TryReadWebPChunk(ReadOnlySpan<byte> chunkType, ReadOnlySpan<byte> chunk, out ImageDimensions dimensions)
    {
        dimensions = new ImageDimensions(0, 0);

        if (chunkType.SequenceEqual("VP8L"u8))
            return TryReadVp8L(chunk, out dimensions);

        return chunkType.SequenceEqual("VP8 "u8) && TryReadVp8(chunk, out dimensions);
    }

    /// <summary>
    /// Checks the VP8L signature and minimum payload length.
    /// </summary>
    ///
    /// <param name="chunk">The chunk payload bytes.</param>
    ///
    /// <returns><c>true</c> if the header matches; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool HasVp8LHeader(ReadOnlySpan<byte> chunk)
    {
        if (chunk.Length < 5)
            return false;

        return chunk[0] is 0x2F;
    }

    /// <summary>
    /// Checks the VP8 start code and minimum payload length.
    /// </summary>
    ///
    /// <param name="chunk">The chunk payload bytes.</param>
    ///
    /// <returns><c>true</c> if the header matches; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool HasVp8Header(ReadOnlySpan<byte> chunk)
    {
        if (chunk.Length < 10)
            return false;

        if (chunk[3] is not 0x9D)
            return false;

        if (chunk[4] is not 0x01)
            return false;

        return chunk[5] is 0x2A;
    }

    /// <summary>
    /// Reads an unsigned 24-bit little-endian integer.
    /// </summary>
    ///
    /// <param name="value">The span containing at least three bytes.</param>
    ///
    /// <returns>The decoded integer.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static int ReadUInt24LittleEndian(ReadOnlySpan<byte> value) => value[0] | (value[1] << 8) | (value[2] << 16);

    /// <summary>
    /// Checks whether a JPEG marker identifies a start-of-frame segment.
    /// </summary>
    ///
    /// <param name="marker">The JPEG marker.</param>
    ///
    /// <returns><c>true</c> if the marker identifies a start-of-frame segment; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsStartOfFrameMarker(byte marker) => _startOfFrameJpegMarkers.Contains(marker);
}
