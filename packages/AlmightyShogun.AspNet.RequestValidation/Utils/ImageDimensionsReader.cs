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
    /// <returns>The image dimensions, or <c>null</c> if they cannot be determined.</returns>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static async Task<ImageDimensions?> TryReadAsync(IFormFile file, CancellationToken cancellationToken)
    {
        if (file.Length <= 0)
            return null;

        byte[] header = await ReadHeaderAsync(file, cancellationToken);

        return TryRead(header);
    }

    /// <summary>
    /// Reads the file header, up to the first 1 MiB.
    /// </summary>
    ///
    /// <param name="file">The uploaded file.</param>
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
    private static async Task<byte[]> ReadHeaderAsync(IFormFile file, CancellationToken cancellationToken)
    {
        var length = (int)Math.Min(file.Length, _maximumHeaderBytes);
        var buffer = new byte[length];

        await using Stream stream = file.OpenReadStream();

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
    ///
    /// <returns>The image dimensions, or <c>null</c> if no reader succeeds.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static ImageDimensions? TryRead(ReadOnlySpan<byte> header)
        => TryReadPng(header, out ImageDimensions dimensions)
           || TryReadGif(header, out dimensions)
           || TryReadJpeg(header, out dimensions)
           || TryReadWebP(header, out dimensions)
           || TryReadBmp(header, out dimensions)
           || TryReadTiff(header, out dimensions)
           || TryReadIsoBmff(header, out dimensions)
           || TryReadIcon(header, out dimensions)
            ? dimensions
            : null;

    /// <summary>
    /// Reads PNG dimensions from the IHDR chunk.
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
    /// Reads GIF dimensions from the logical screen descriptor.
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
    /// Reads JPEG dimensions by locating a start-of-frame segment.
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
    /// Reads WebP dimensions from a supported chunk within the RIFF container.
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
    /// Reads BMP dimensions from the DIB header, accepting top-down bitmaps.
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
    /// Reads TIFF dimensions from the ImageWidth and ImageLength tags of the first image file directory.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="dimensions">The parsed dimensions when successful.</param>
    ///
    /// <returns><c>true</c> if valid dimensions were read; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Supports both byte orders and <c>SHORT</c> or <c>LONG</c> tag values.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadTiff(ReadOnlySpan<byte> header, out ImageDimensions dimensions)
    {
        dimensions = new ImageDimensions(0, 0);

        if (header.Length < 8)
            return false;

        bool isLittleEndian = header[..4].SequenceEqual(_tiffLittleEndianSignature);

        if (!isLittleEndian && !header[..4].SequenceEqual(_tiffBigEndianSignature))
            return false;

        uint directoryOffset = ReadUInt32(header.Slice(4, 4), isLittleEndian);

        if (directoryOffset > header.Length - 2)
            return false;

        var offset = (int)directoryOffset;
        int entryCount = ReadUInt16(header.Slice(offset, 2), isLittleEndian);

        offset += 2;

        long width = 0;
        long height = 0;

        for (var i = 0; i < entryCount && offset + 12 <= header.Length; i++, offset += 12)
        {
            ReadOnlySpan<byte> entry = header.Slice(offset, 12);

            int tag = ReadUInt16(entry[..2], isLittleEndian);

            if (tag is not (256 or 257)) continue;

            int type = ReadUInt16(entry.Slice(2, 2), isLittleEndian);
            uint count = ReadUInt32(entry.Slice(4, 4), isLittleEndian);

            if (count is 0)
                return false;

            long value = type switch
            {
                3 => ReadUInt16(entry.Slice(8, 2), isLittleEndian),
                4 => ReadUInt32(entry.Slice(8, 4), isLittleEndian),
                _ => 0
            };

            if (tag is 256)
            {
                width = value;
            }
            else
            {
                height = value;
            }

            if (width > 0 && height > 0) break;
        }

        return width <= int.MaxValue && height <= int.MaxValue && TryCreateDimensions((int)width, (int)height, out dimensions);
    }

    /// <summary>
    /// Reads ICO dimensions from the largest directory entry, where a stored size of zero means 256 pixels.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="dimensions">The parsed dimensions when successful.</param>
    ///
    /// <returns><c>true</c> if valid dimensions were read; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Requires a zero reserved field, image type 1 and at least one entry, and rejects a leading 256-byte ISO base-media
    /// <c>ftyp</c> box, whose size field matches the icon signature.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadIcon(ReadOnlySpan<byte> header, out ImageDimensions dimensions)
    {
        dimensions = new ImageDimensions(0, 0);

        bool isFtypBox = header.Length >= 8 && header.Slice(4, 4).SequenceEqual("ftyp"u8);

        if (header.Length < 6 || !header[..4].SequenceEqual(_iconSignature) || isFtypBox)
            return false;

        int entryCount = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(4, 2));

        if (entryCount is 0 || 6 + entryCount * 16 > header.Length)
            return false;

        var width = 0;
        var height = 0;

        for (var i = 0; i < entryCount; i++)
        {
            int offset = 6 + i * 16;
            int entryWidth = header[offset] is 0 ? 256 : header[offset];
            int entryHeight = header[offset + 1] is 0 ? 256 : header[offset + 1];

            if (entryWidth * entryHeight <= width * height) continue;

            width = entryWidth;
            height = entryHeight;
        }

        return TryCreateDimensions(width, height, out dimensions);
    }

    /// <summary>
    /// Reads AVIF and HEIC/HEIF dimensions from the image spatial extent property of an ISO base-media container.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="dimensions">The parsed dimensions when successful.</param>
    ///
    /// <returns><c>true</c> if valid dimensions were read; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Uses the primary item's <c>ispe</c> property when it can be resolved, otherwise the largest <c>ispe</c> property.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadIsoBmff(ReadOnlySpan<byte> header, out ImageDimensions dimensions)
    {
        dimensions = new ImageDimensions(0, 0);

        if (header.Length < 16 || !header.Slice(4, 4).SequenceEqual("ftyp"u8))
            return false;

        if (!TryFindBox(header, "meta"u8, out ReadOnlySpan<byte> meta) || meta.Length < 4)
            return false;

        meta = meta[4..];

        if (!TryFindBox(meta, "iprp"u8, out ReadOnlySpan<byte> properties))
            return false;

        if (!TryFindBox(properties, "ipco"u8, out ReadOnlySpan<byte> propertyContainer))
            return false;

        bool hasPrimaryExtent = TryReadPrimaryItemId(meta, out uint primaryItemId)
                                && TryFindBox(properties, "ipma"u8, out ReadOnlySpan<byte> associations)
                                && TryReadItemSpatialExtent(propertyContainer, associations, primaryItemId, out dimensions);

        return hasPrimaryExtent || TryReadLargestSpatialExtent(propertyContainer, out dimensions);
    }

    /// <summary>
    /// Reads the primary item identifier from the <c>pitm</c> box of a <c>meta</c> box.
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

        if (!TryFindBox(meta, "pitm"u8, out ReadOnlySpan<byte> primaryItem) || primaryItem.Length < 6)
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
    /// Reads the dimensions of the first <c>ispe</c> property associated with an item through an <c>ipma</c> box.
    /// </summary>
    ///
    /// <param name="propertyContainer">The <c>ipco</c> box payload.</param>
    /// <param name="associations">The <c>ipma</c> box payload.</param>
    /// <param name="itemId">The item identifier.</param>
    /// <param name="dimensions">The parsed dimensions when successful.</param>
    ///
    /// <returns><c>true</c> if valid dimensions were read; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadItemSpatialExtent(
        ReadOnlySpan<byte> propertyContainer,
        ReadOnlySpan<byte> associations,
        uint itemId,
        out ImageDimensions dimensions
    )
    {
        dimensions = new ImageDimensions(0, 0);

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

            uint entryItemId = itemIdSize is 2
                ? BinaryPrimitives.ReadUInt16BigEndian(associations.Slice(offset, 2))
                : BinaryPrimitives.ReadUInt32BigEndian(associations.Slice(offset, 4));

            int associationCount = associations[offset + itemIdSize];

            offset += itemIdSize + 1;

            if (offset + associationCount * indexSize > associations.Length)
                return false;

            if (entryItemId != itemId)
            {
                offset += associationCount * indexSize;

                continue;
            }

            for (var j = 0; j < associationCount; j++, offset += indexSize)
            {
                int propertyIndex = indexSize is 1
                    ? associations[offset] & 0x7F
                    : BinaryPrimitives.ReadUInt16BigEndian(associations.Slice(offset, 2)) & 0x7FFF;

                bool hasProperty = TryGetProperty(
                    propertyContainer,
                    propertyIndex,
                    out ReadOnlySpan<byte> type,
                    out ReadOnlySpan<byte> property
                );

                if (!hasProperty) continue;

                bool hasSpatialExtent = type.SequenceEqual("ispe"u8) && TryReadSpatialExtent(property, out dimensions);

                if (hasSpatialExtent)
                    return true;
            }

            return false;
        }

        return false;
    }

    /// <summary>
    /// Reads the dimensions of the largest <c>ispe</c> property in an <c>ipco</c> box.
    /// </summary>
    ///
    /// <param name="propertyContainer">The <c>ipco</c> box payload.</param>
    /// <param name="dimensions">The parsed dimensions when successful.</param>
    ///
    /// <returns><c>true</c> if valid dimensions were read; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadLargestSpatialExtent(ReadOnlySpan<byte> propertyContainer, out ImageDimensions dimensions)
    {
        dimensions = new ImageDimensions(0, 0);

        var found = false;
        var offset = 0;

        while (TryReadBox(propertyContainer, offset, out ReadOnlySpan<byte> type, out ReadOnlySpan<byte> property, out offset))
        {
            if (!type.SequenceEqual("ispe"u8) || !TryReadSpatialExtent(property, out ImageDimensions candidate)) continue;

            if (found && (long)candidate.Width * candidate.Height <= (long)dimensions.Width * dimensions.Height) continue;

            dimensions = candidate;
            found = true;
        }

        return found;
    }

    /// <summary>
    /// Reads dimensions from an <c>ispe</c> property payload.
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
    /// Finds a property in an <c>ipco</c> box by its one-based index.
    /// </summary>
    ///
    /// <param name="propertyContainer">The <c>ipco</c> box payload.</param>
    /// <param name="index">The one-based property index; zero means no property.</param>
    /// <param name="type">The property box type when found.</param>
    /// <param name="property">The property payload when found.</param>
    ///
    /// <returns><c>true</c> if the property was found; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryGetProperty(
        ReadOnlySpan<byte> propertyContainer,
        int index,
        out ReadOnlySpan<byte> type,
        out ReadOnlySpan<byte> property
    )
    {
        var offset = 0;

        for (var current = 1; TryReadBox(propertyContainer, offset, out type, out property, out offset); current++)
        {
            if (current == index)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Finds the first box of the specified type among sibling boxes.
    /// </summary>
    ///
    /// <param name="data">The sibling boxes.</param>
    /// <param name="boxType">The four-character box type.</param>
    /// <param name="content">The box payload when found.</param>
    ///
    /// <returns><c>true</c> if the box was found; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryFindBox(ReadOnlySpan<byte> data, ReadOnlySpan<byte> boxType, out ReadOnlySpan<byte> content)
    {
        var offset = 0;

        while (TryReadBox(data, offset, out ReadOnlySpan<byte> type, out content, out offset))
        {
            if (type.SequenceEqual(boxType))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Reads an ISO base-media box header at the specified offset.
    /// </summary>
    ///
    /// <param name="data">The sibling boxes.</param>
    /// <param name="offset">The box offset.</param>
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
    /// Reads extended WebP dimensions from a VP8X chunk.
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
    /// Reads lossless WebP dimensions from a VP8L chunk.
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
    /// Reads lossy WebP dimensions from a VP8 chunk.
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
    /// Creates image dimensions and checks that both values are positive.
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
    /// Checks for a PNG signature and sufficient IHDR dimension data.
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

        return header[..8].SequenceEqual(_pngSignature) && header.Slice(12, 4).SequenceEqual("IHDR"u8);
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
    /// Reads WebP dimensions using the reader corresponding to the chunk type.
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
