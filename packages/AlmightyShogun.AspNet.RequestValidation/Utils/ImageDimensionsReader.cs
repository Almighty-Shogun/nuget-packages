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
    /// The maximum number of chunk bytes required to read WebP dimensions.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private const int _webPDimensionBytes = 10;

    /// <summary>
    /// The maximum number of bytes read from an image header.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private const int _maximumHeaderBytes = 1024 * 1024;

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
    /// Standalone JPEG markers excluding restart markers.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static readonly byte[] _standaloneJpegMarkers = [0xD8, 0xD9, 0x01];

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
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Reads at most the first 1 MiB, and for an ISO base-media file also the header of each top-level box.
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

        if (dimensions is null || !HasFileTypeBox(header))
            return dimensions;

        return await IsoBmffTopLevelBoxReader.HasSingleMetaAsync(stream, file.Length, header, cancellationToken) ? dimensions : null;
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
        bool hasDimensions = TryReadPng(header, out ImageDimensions dimensions)
                             || TryReadGif(header, out dimensions)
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
    /// Attempts to read GIF dimensions from the logical screen descriptor.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="dimensions">The parsed dimensions when successful.</param>
    ///
    /// <returns><c>true</c> if valid dimensions were read; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool TryReadGif(ReadOnlySpan<byte> header, out ImageDimensions dimensions)
    {
        dimensions = new ImageDimensions(0, 0);

        if (!HasGifHeader(header))
            return false;

        int width = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(6, 2));
        int height = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(8, 2));

        return TryCreateDimensions(width, height, out dimensions);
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

            if (marker is 0xD9 or 0xDA)
                return false;

            if (IsStandaloneJpegMarker(marker)) continue;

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

            offset += segmentLength;
        }

        return false;
    }

    /// <summary>
    /// Attempts to read WebP dimensions from a supported chunk within the RIFF container.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="dimensions">The parsed dimensions when successful.</param>
    ///
    /// <returns><c>true</c> if valid dimensions were read; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Supports partial chunk payloads when sufficient dimension data is available.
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

        var offset = 12;

        while (offset + 8L <= header.Length && offset + 8L <= riffEnd)
        {
            ReadOnlySpan<byte> chunkType = header.Slice(offset, 4);
            int chunkSize = BinaryPrimitives.ReadInt32LittleEndian(header.Slice(offset + 4, 4));

            int dataOffset = offset + 8;

            if (chunkSize < 0)
                return false;

            long paddedChunkSize = (long)chunkSize + (chunkSize & 1);

            if (dataOffset + paddedChunkSize > riffEnd)
                return false;

            if (!HasValidChunkSize(header, dataOffset, chunkSize))
                return false;

            int readableSize = Math.Min(chunkSize, header.Length - dataOffset);

            ReadOnlySpan<byte> chunk = header.Slice(dataOffset, readableSize);

            if (TryReadWebPChunk(chunkType, chunk, out dimensions))
                return true;

            if (readableSize < chunkSize)
                return false;

            offset = (int)(dataOffset + paddedChunkSize);
        }

        return false;
    }

    /// <summary>
    /// Attempts to read BMP dimensions from the DIB header, accepting top-down bitmaps.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="dimensions">The parsed dimensions when successful.</param>
    ///
    /// <returns><c>true</c> if valid dimensions were read; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadBmp(ReadOnlySpan<byte> header, out ImageDimensions dimensions)
    {
        dimensions = new ImageDimensions(0, 0);

        if (header.Length < 26 || !header[..2].SequenceEqual("BM"u8))
            return false;

        uint dibHeaderSize = BinaryPrimitives.ReadUInt32LittleEndian(header.Slice(14, 4));

        switch (dibHeaderSize)
        {
            case 12:
            {
                int coreWidth = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(18, 2));
                int coreHeight = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(20, 2));

                return TryCreateDimensions(coreWidth, coreHeight, out dimensions);
            }
            case < 16:
                return false;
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
    /// Supports both byte orders. Gives no dimensions when the chain holds more than 64 directories, repeats a directory,
    /// or has a page whose directory or size cannot be read, including a page that repeats its width or height tag.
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

            if (!TryReadTiffDirectory(header, directoryOffset, isLittleEndian, out ImageDimensions page, out directoryOffset))
                return false;

            minWidth = Math.Min(minWidth, page.Width);
            minHeight = Math.Min(minHeight, page.Height);
            maxWidth = Math.Max(maxWidth, page.Width);
            maxHeight = Math.Max(maxHeight, page.Height);
        }

        if (maxWidth is 0)
            return false;

        dimensions = new ImageDimensionRange(minWidth, minHeight, maxWidth, maxHeight);

        return true;
    }

    /// <summary>
    /// Attempts to read the page dimensions from the ImageWidth and ImageLength tags of one TIFF image file directory.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="directoryOffset">The directory offset.</param>
    /// <param name="isLittleEndian">Whether the file is little-endian.</param>
    /// <param name="dimensions">The parsed page dimensions when successful.</param>
    /// <param name="nextDirectoryOffset">The offset of the next directory, or 0 for the last one.</param>
    ///
    /// <returns><c>true</c> if the directory fits in <paramref name="header"/> and has a valid size; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Supports single <c>SHORT</c> or <c>LONG</c> tag values, and reads no size when either tag appears more than once or
    /// holds another count, or when the directory has a <c>SubIFDs</c> tag.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadTiffDirectory(
        ReadOnlySpan<byte> header,
        uint directoryOffset,
        bool isLittleEndian,
        out ImageDimensions dimensions,
        out uint nextDirectoryOffset
    )
    {
        dimensions = new ImageDimensions(0, 0);
        nextDirectoryOffset = 0;

        if (directoryOffset > header.Length - 2)
            return false;

        var offset = (int)directoryOffset;
        int entryCount = ReadUInt16(header.Slice(offset, 2), isLittleEndian);
        int entriesEnd = offset + 2 + entryCount * 12;

        if (entriesEnd > header.Length - 4)
            return false;

        nextDirectoryOffset = ReadUInt32(header.Slice(entriesEnd, 4), isLittleEndian);
        offset += 2;

        long width = 0;
        long height = 0;
        var hasWidth = false;
        var hasHeight = false;

        for (var i = 0; i < entryCount; i++, offset += 12)
        {
            ReadOnlySpan<byte> entry = header.Slice(offset, 12);

            int tag = ReadUInt16(entry[..2], isLittleEndian);

            if (tag is 330)
                return false;

            if (tag is not (256 or 257)) continue;

            int type = ReadUInt16(entry.Slice(2, 2), isLittleEndian);
            uint count = ReadUInt32(entry.Slice(4, 4), isLittleEndian);

            if (count is not 1)
                return false;

            long value = type switch
            {
                3 => ReadUInt16(entry.Slice(8, 2), isLittleEndian),
                4 => ReadUInt32(entry.Slice(8, 4), isLittleEndian),
                _ => 0
            };

            if (tag is 256)
            {
                if (hasWidth)
                    return false;

                width = value;
                hasWidth = true;
            }
            else
            {
                if (hasHeight)
                    return false;

                height = value;
                hasHeight = true;
            }
        }

        return width <= int.MaxValue && height <= int.MaxValue && TryCreateDimensions((int)width, (int)height, out dimensions);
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
    /// cannot be read or disagrees with the entry.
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

            if (!TryReadIconImage(header, entry, directoryEnd, out ImageDimensions image))
                return false;

            minWidth = Math.Min(minWidth, image.Width);
            minHeight = Math.Min(minHeight, image.Height);
            maxWidth = Math.Max(maxWidth, image.Width);
            maxHeight = Math.Max(maxHeight, image.Height);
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
    ///
    /// <returns>
    /// <c>true</c> if the image header lies after the directory, within the entry's size and <paramref name="header"/>, and
    /// matches the entry; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadIconImage(
        ReadOnlySpan<byte> header,
        ReadOnlySpan<byte> entry,
        int directoryEnd,
        out ImageDimensions dimensions
    )
    {
        dimensions = new ImageDimensions(0, 0);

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
    /// Attempts to read AVIF and HEIC/HEIF dimensions of the primary item from the metadata of an ISO base-media container.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="isWholeFile">Whether <paramref name="header"/> holds the whole file, so a top-level size 0 may run to the end.</param>
    /// <param name="dimensions">The smallest and largest size of the primary item when successful.</param>
    ///
    /// <returns><c>true</c> if valid dimensions were read; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Uses the <c>ispe</c> property of an <c>av01</c>, <c>hvc1</c>, <c>grid</c> or <c>iovl</c> primary item, which a derived
    /// item's output size must match, after its associated <c>clap</c> and <c>irot</c>; with a <c>clap</c>, the largest size is
    /// the rotated uncropped extent and the smallest the cropped output. Reads no dimensions for a sequence brand, another item
    /// type, a <c>moov</c> box, or a repeated <c>meta</c>, <c>iprp</c> or <c>ipco</c> box.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadIsoBmff(ReadOnlySpan<byte> header, bool isWholeFile, out ImageDimensionRange dimensions)
    {
        dimensions = new ImageDimensionRange(0, 0, 0, 0);

        if (header.Length < 16 || !header.Slice(4, 4).SequenceEqual("ftyp"u8))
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

        bool hasItemProperties = TryReadItemProperties(
            propertyContainer,
            propertyOffsets,
            associations,
            primaryItemId,
            out ImageDimensions extent,
            out ImageDimensionRange output
        );

        if (!hasItemProperties)
            return false;

        if (!TryReadItemType(meta, primaryItemId, out ReadOnlySpan<byte> itemType))
            return false;

        bool isGrid = itemType.SequenceEqual("grid"u8);
        bool isOverlay = itemType.SequenceEqual("iovl"u8);
        bool isCodedImage = itemType.SequenceEqual("av01"u8) || itemType.SequenceEqual("hvc1"u8);

        if (!isGrid && !isOverlay && !isCodedImage)
            return false;

        if (isGrid || isOverlay)
        {
            if (!TryReadItemData(header, meta, primaryItemId, out ReadOnlySpan<byte> itemData))
                return false;

            if (!TryReadDerivedImageSize(itemData, isGrid, out ImageDimensions outputSize) || outputSize != extent)
                return false;
        }

        dimensions = output;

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
    /// Attempts to read the spatial extent of an item and its size after the transforms an <c>ipma</c> box associates with it.
    /// </summary>
    ///
    /// <param name="propertyContainer">The <c>ipco</c> box payload.</param>
    /// <param name="propertyOffsets">The offsets of the <c>ipco</c> properties in index order.</param>
    /// <param name="associations">The <c>ipma</c> box payload.</param>
    /// <param name="itemId">The item identifier.</param>
    /// <param name="extent">The item's spatial extent when successful.</param>
    /// <param name="output">
    /// The per-axis smaller and larger of the item's size after its <c>clap</c> and <c>irot</c> transforms and its extent after
    /// the same <c>irot</c> only, when successful.
    /// </param>
    ///
    /// <returns>
    /// <c>true</c> if the item's associations point at existing properties, exactly one <c>ispe</c>, no <c>iscl</c>, and at
    /// most one valid <c>clap</c> and one <c>irot</c>; otherwise, <c>false</c>.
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
        ReadOnlySpan<byte> associations,
        uint itemId,
        out ImageDimensions extent,
        out ImageDimensionRange output
    )
    {
        extent = new ImageDimensions(0, 0);
        output = new ImageDimensionRange(extent);

        if (!TryFindItemAssociations(associations, itemId, out ReadOnlySpan<byte> indices, out int indexSize))
            return false;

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
    /// Attempts to find the property indices an <c>ipma</c> box associates with an item.
    /// </summary>
    ///
    /// <param name="associations">The <c>ipma</c> box payload.</param>
    /// <param name="itemId">The item identifier.</param>
    /// <param name="indices">The item's property indices when successful.</param>
    /// <param name="indexSize">The size of one property index: 1, or 2 when the lowest flag bit is set.</param>
    ///
    /// <returns><c>true</c> if exactly one entry describes the item and every entry fits; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryFindItemAssociations(
        ReadOnlySpan<byte> associations,
        uint itemId,
        out ReadOnlySpan<byte> indices,
        out int indexSize
    )
    {
        indices = default;
        indexSize = 1;

        if (associations.Length < 8)
            return false;

        int itemIdSize = associations[0] is 0 ? 2 : 4;
        uint entryCount = BinaryPrimitives.ReadUInt32BigEndian(associations.Slice(4, 4));

        indexSize = (associations[3] & 0x01) is 0 ? 1 : 2;

        var offset = 8;
        var hasEntry = false;

        for (uint i = 0; i < entryCount; i++)
        {
            if (offset + itemIdSize + 1 > associations.Length)
                return false;

            uint entryItemId = itemIdSize is 2
                ? BinaryPrimitives.ReadUInt16BigEndian(associations.Slice(offset, 2))
                : BinaryPrimitives.ReadUInt32BigEndian(associations.Slice(offset, 4));

            int indicesLength = associations[offset + itemIdSize] * indexSize;

            offset += itemIdSize + 1;

            if (offset + indicesLength > associations.Length)
                return false;

            if (entryItemId == itemId)
            {
                if (hasEntry)
                    return false;

                indices = associations.Slice(offset, indicesLength);
                hasEntry = true;
            }

            offset += indicesLength;
        }

        return hasEntry;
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
    /// Attempts to read the item type of an item from the <c>infe</c> entries of the <c>iinf</c> box of a <c>meta</c> box.
    /// </summary>
    ///
    /// <param name="meta">The <c>meta</c> box payload after its version and flags.</param>
    /// <param name="itemId">The item identifier.</param>
    /// <param name="itemType">The four-character item type, or empty for an entry of version 0 or 1.</param>
    ///
    /// <returns><c>true</c> if exactly one entry describes the item; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadItemType(ReadOnlySpan<byte> meta, uint itemId, out ReadOnlySpan<byte> itemType)
    {
        itemType = default;

        if (!TryFindSingleBox(meta, "iinf"u8, out ReadOnlySpan<byte> itemInfo) || itemInfo.Length < 6)
            return false;

        int entriesOffset = itemInfo[0] is 0 ? 6 : 8;

        if (entriesOffset > itemInfo.Length)
            return false;

        ReadOnlySpan<byte> entries = itemInfo[entriesOffset..];

        var hasEntry = false;
        var offset = 0;

        while (offset < entries.Length)
        {
            if (!TryReadBox(entries, offset, false, out ReadOnlySpan<byte> type, out ReadOnlySpan<byte> entry, out offset))
                return false;

            if (!type.SequenceEqual("infe"u8)) continue;

            if (!TryReadItemInfoEntry(entry, out uint entryItemId, out ReadOnlySpan<byte> entryItemType))
                return false;

            if (entryItemId != itemId) continue;

            if (hasEntry)
                return false;

            itemType = entryItemType;
            hasEntry = true;
        }

        return hasEntry;
    }

    /// <summary>
    /// Attempts to read the item identifier and item type of an <c>infe</c> box.
    /// </summary>
    ///
    /// <param name="entry">The <c>infe</c> box payload, starting with its version and flags.</param>
    /// <param name="itemId">The item identifier when successful.</param>
    /// <param name="itemType">The four-character item type, or empty for version 0 or 1.</param>
    ///
    /// <returns><c>true</c> if the entry has version 0 to 3 and holds its fields; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadItemInfoEntry(ReadOnlySpan<byte> entry, out uint itemId, out ReadOnlySpan<byte> itemType)
    {
        itemId = 0;
        itemType = default;

        if (entry.Length < 6)
            return false;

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
    /// Attempts to find the data of an item through the <c>iloc</c> box of a <c>meta</c> box.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="meta">The <c>meta</c> box payload after its version and flags.</param>
    /// <param name="itemId">The item identifier.</param>
    /// <param name="itemData">The readable part of the item data when successful.</param>
    ///
    /// <returns>
    /// <c>true</c> if exactly one location describes the item, with one extent in this file that starts within
    /// <paramref name="header"/> or the <c>idat</c> box; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <remarks>
    /// Supports <c>iloc</c> versions 0 to 2 and construction methods 0 (file offset) and 1 (<c>idat</c> offset).
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadItemData(ReadOnlySpan<byte> header, ReadOnlySpan<byte> meta, uint itemId, out ReadOnlySpan<byte> itemData)
    {
        itemData = default;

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

        var offset = 6;
        int itemIdSize = version is 2 ? 4 : 2;

        if (!TryReadLocationField(locations, ref offset, itemIdSize, out ulong itemCount))
            return false;

        var hasLocation = false;

        for (ulong i = 0; i < itemCount; i++)
        {
            if (!TryReadLocationField(locations, ref offset, itemIdSize, out ulong entryItemId))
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

            if (entryItemId != itemId)
            {
                offset += (int)extentsLength;

                continue;
            }

            if (hasLocation || extentCount is not 1 || dataReferenceIndex is not 0)
                return false;

            offset += indexSize;

            if (!TryReadLocationField(locations, ref offset, offsetSize, out ulong extentOffset))
                return false;

            if (!TryReadLocationField(locations, ref offset, lengthSize, out ulong extentLength))
                return false;

            if (extentLength is 0 || baseOffset > int.MaxValue || extentOffset > int.MaxValue)
                return false;

            ReadOnlySpan<byte> source = header;

            switch (constructionMethod & 0x0F)
            {
                case 0:
                    break;
                case 1 when TryFindSingleBox(meta, "idat"u8, out ReadOnlySpan<byte> itemDataBox):
                    source = itemDataBox;
                    break;
                default:
                    return false;
            }

            long start = (long)baseOffset + (long)extentOffset;

            if (start >= source.Length)
                return false;

            var readableLength = (int)Math.Min(extentLength, (ulong)(source.Length - start));

            itemData = source.Slice((int)start, readableLength);
            hasLocation = true;
        }

        return hasLocation;
    }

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
    ///
    /// <returns><c>true</c> if version 0 data with a valid output size was read; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// A set lowest flag bit selects 32-bit size fields.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadDerivedImageSize(ReadOnlySpan<byte> itemData, bool isGrid, out ImageDimensions dimensions)
    {
        dimensions = new ImageDimensions(0, 0);

        if (itemData.Length < 2 || itemData[0] is not 0)
            return false;

        int fieldSize = (itemData[1] & 0x01) is 0 ? 2 : 4;
        int sizeOffset = isGrid ? 4 : 10;

        if (itemData.Length < sizeOffset + 2 * fieldSize)
            return false;

        ReadOnlySpan<byte> sizes = itemData.Slice(sizeOffset, 2 * fieldSize);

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
    {
        content = default;

        var found = false;
        var offset = 0;

        while (offset < data.Length)
        {
            if (!TryReadBox(data, offset, false, out ReadOnlySpan<byte> type, out ReadOnlySpan<byte> box, out offset))
                return false;

            if (!type.SequenceEqual(boxType)) continue;

            if (found)
                return false;

            content = box;
            found = true;
        }

        return found;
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
    /// <returns><c>true</c> if valid dimensions were read; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool TryReadVp8X(ReadOnlySpan<byte> chunk, out ImageDimensions dimensions)
    {
        dimensions = new ImageDimensions(0, 0);

        if (chunk.Length < 10)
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
    /// Checks whether a JPEG marker has no segment length field.
    /// </summary>
    ///
    /// <param name="marker">The JPEG marker.</param>
    ///
    /// <returns><c>true</c> if the marker is standalone; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsStandaloneJpegMarker(byte marker)
    {
        if (_standaloneJpegMarkers.Contains(marker))
            return true;

        return marker is >= 0xD0 and <= 0xD7;
    }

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
    /// Checks whether the required WebP chunk bytes are available.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="dataOffset">The chunk payload offset.</param>
    /// <param name="chunkSize">The declared chunk size.</param>
    ///
    /// <returns><c>true</c> if sufficient bytes are available; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Uses the remaining buffer length to avoid integer overflow from untrusted chunk sizes.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool HasValidChunkSize(ReadOnlySpan<byte> header, int dataOffset, int chunkSize)
    {
        if (chunkSize < 0)
            return false;

        return Math.Min(chunkSize, _webPDimensionBytes) <= header.Length - dataOffset;
    }

    /// <summary>
    /// Attempts to read WebP dimensions using the reader corresponding to the chunk type.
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

        if (chunkType.SequenceEqual("VP8X"u8))
            return TryReadVp8X(chunk, out dimensions);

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
