using System.Buffers.Binary;
using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Identifies image formats by their file signatures.
/// </summary>
///
/// <remarks>
/// Signature recognition does not verify the entire image contents.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal static class ImageSignature
{
    /// <summary>
    /// The number of bytes read first for signature recognition.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private const int _signatureBytes = 32;

    /// <summary>
    /// The recognized ISO base-media image container brands.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static readonly byte[][] _stillImageBrands =
    [
        [.. "avif"u8], [.. "avis"u8],
        [.. "heic"u8], [.. "heix"u8], [.. "heim"u8], [.. "heis"u8],
        [.. "hevc"u8],
        [.. "mif1"u8], [.. "msf1"u8]
    ];

    /// <summary>
    /// The maximum number of bytes read for a leading ISO base-media <c>ftyp</c> box.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private const int _maximumFileTypeBoxBytes = 1024 * 1024;

    /// <summary>
    /// The Windows icon file signature.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static readonly byte[] _iconSignature = [0x00, 0x00, 0x01, 0x00];

    /// <summary>
    /// The big-endian TIFF file signature.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static readonly byte[] _tiffBigEndianSignature = [0x4D, 0x4D, 0x00, 0x2A];

    /// <summary>
    /// The little-endian TIFF file signature.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static readonly byte[] _tiffLittleEndianSignature = [0x49, 0x49, 0x2A, 0x00];

    /// <summary>
    /// The PNG file signature.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static readonly byte[] _pngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>
    /// Checks whether an uploaded file has a recognized image signature.
    /// </summary>
    ///
    /// <param name="file">The uploaded file to inspect.</param>
    /// <param name="cancellationToken">The cancellation token for the read operation.</param>
    ///
    /// <returns><c>true</c> if a recognized signature is found; otherwise, <c>false</c>.</returns>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static async Task<bool> IsImageAsync(IFormFile file, CancellationToken cancellationToken)
    {
        if (file.Length <= 0)
            return false;

        var buffer = new byte[(int)Math.Min(file.Length, _signatureBytes)];

        await using Stream stream = file.OpenReadStream();

        int length = await FillAsync(stream, buffer, 0, cancellationToken);

        if (length != buffer.Length || !TryGetFileTypeBoxSize(buffer, out ulong boxSize, out _) || boxSize <= (ulong)length)
            return IsImage(buffer.AsSpan(0, length));

        Array.Resize(ref buffer, (int)Math.Min(Math.Min((ulong)file.Length, boxSize), _maximumFileTypeBoxBytes));

        length = await FillAsync(stream, buffer, length, cancellationToken);

        return IsImage(buffer.AsSpan(0, length));
    }

    /// <summary>
    /// Reads from a stream into a buffer until the buffer is full or the stream ends.
    /// </summary>
    ///
    /// <param name="stream">The stream to read.</param>
    /// <param name="buffer">The buffer to fill.</param>
    /// <param name="offset">The number of bytes already in <paramref name="buffer"/>.</param>
    /// <param name="cancellationToken">The cancellation token for the read operation.</param>
    ///
    /// <returns>The number of bytes in <paramref name="buffer"/>.</returns>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static async Task<int> FillAsync(Stream stream, byte[] buffer, int offset, CancellationToken cancellationToken)
    {
        while (offset < buffer.Length)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(offset, buffer.Length - offset), cancellationToken);

            if (read is 0) break;

            offset += read;
        }

        return offset;
    }

    /// <summary>
    /// Attempts to read the size of a leading ISO base-media <c>ftyp</c> box.
    /// </summary>
    ///
    /// <param name="header">The file header bytes.</param>
    /// <param name="boxSize">The declared box size when successful, read from the 64-bit size field when the 32-bit one is 1.</param>
    /// <param name="headerSize">The length of the box header when successful: 16 with a 64-bit size, otherwise 8.</param>
    ///
    /// <returns><c>true</c> if the header starts with a readable <c>ftyp</c> box header; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryGetFileTypeBoxSize(ReadOnlySpan<byte> header, out ulong boxSize, out int headerSize)
    {
        boxSize = 0;
        headerSize = 8;

        if (header.Length < 8 || !header.Slice(4, 4).SequenceEqual("ftyp"u8))
            return false;

        boxSize = BinaryPrimitives.ReadUInt32BigEndian(header[..4]);

        if (boxSize is not 1)
            return true;

        if (header.Length < 16)
            return false;

        boxSize = BinaryPrimitives.ReadUInt64BigEndian(header.Slice(8, 8));
        headerSize = 16;

        return true;
    }

    /// <summary>
    /// Checks the header against all supported image signatures.
    /// </summary>
    ///
    /// <param name="header">The file header bytes.</param>
    ///
    /// <returns><c>true</c> if any signature matches; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsImage(ReadOnlySpan<byte> header)
        => IsPng(header)
           || IsGif(header)
           || IsJpeg(header)
           || IsWebP(header)
           || IsBmp(header)
           || IsTiff(header)
           || IsIcon(header)
           || IsStillImageContainer(header);

    /// <summary>
    /// Checks for a PNG signature.
    /// </summary>
    ///
    /// <param name="header">The file header bytes.</param>
    ///
    /// <returns><c>true</c> if the signature matches; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsPng(ReadOnlySpan<byte> header)
        => header.Length >= 8 && header[..8].SequenceEqual(_pngSignature);

    /// <summary>
    /// Checks for a GIF87a or GIF89a signature.
    /// </summary>
    ///
    /// <param name="header">The file header bytes.</param>
    ///
    /// <returns><c>true</c> if either signature matches; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsGif(ReadOnlySpan<byte> header)
        => header.Length >= 6 && (header[..6].SequenceEqual("GIF87a"u8) || header[..6].SequenceEqual("GIF89a"u8));

    /// <summary>
    /// Checks for a JPEG start-of-image marker followed by another marker prefix.
    /// </summary>
    ///
    /// <param name="header">The file header bytes.</param>
    ///
    /// <returns><c>true</c> if the signature matches; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsJpeg(ReadOnlySpan<byte> header)
        => header.Length >= 3 && header[0] is 0xFF && header[1] is 0xD8 && header[2] is 0xFF;

    /// <summary>
    /// Checks for RIFF and WebP signatures.
    /// </summary>
    ///
    /// <param name="header">The file header bytes.</param>
    ///
    /// <returns><c>true</c> if both signatures match; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsWebP(ReadOnlySpan<byte> header)
        => header.Length >= 12 && header[..4].SequenceEqual("RIFF"u8) && header.Slice(8, 4).SequenceEqual("WEBP"u8);

    /// <summary>
    /// Determines whether the header starts with a BMP signature followed by a DIB header of a known size.
    /// </summary>
    ///
    /// <param name="header">The file header bytes.</param>
    ///
    /// <returns><c>true</c> if the signature and the DIB header size match; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsBmp(ReadOnlySpan<byte> header)
    {
        if (header.Length < 18 || !header[..2].SequenceEqual("BM"u8))
            return false;

        return IsBmpHeaderSize(BinaryPrimitives.ReadUInt32LittleEndian(header.Slice(14, 4)));
    }

    /// <summary>
    /// Checks for a little-endian or big-endian TIFF signature.
    /// </summary>
    ///
    /// <param name="header">The file header bytes.</param>
    ///
    /// <returns><c>true</c> if either signature matches; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsTiff(ReadOnlySpan<byte> header)
    {
        if (header.Length < 4)
            return false;

        return header[..4].SequenceEqual(_tiffLittleEndianSignature) || header[..4].SequenceEqual(_tiffBigEndianSignature);
    }

    /// <summary>
    /// Checks for a Windows icon signature, excluding cursor files.
    /// </summary>
    ///
    /// <param name="header">The file header bytes.</param>
    ///
    /// <returns><c>true</c> if the signature matches; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Rejects a leading 256-byte ISO base-media <c>ftyp</c> box, whose size field matches the icon signature.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsIcon(ReadOnlySpan<byte> header)
        => header.Length >= 4 && header[..4].SequenceEqual(_iconSignature)
           && !(header.Length >= 8 && header.Slice(4, 4).SequenceEqual("ftyp"u8));

    /// <summary>
    /// Checks for a recognized image brand in an ISO base-media container.
    /// </summary>
    ///
    /// <param name="header">The file header bytes.</param>
    ///
    /// <returns><c>true</c> if a recognized image brand is found; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Checks both the major brand and available compatible brands within the declared file type box, with a 32-bit or
    /// 64-bit box size. Rejects a 32-bit box size of 256 or more, whose bytes can form an ICO or WBMP header.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsStillImageContainer(ReadOnlySpan<byte> header)
    {
        if (!TryGetFileTypeBoxSize(header, out ulong boxSize, out int headerSize) || header.Length < headerSize + 8)
            return false;

        // A decoder such as SkiaSharp checks for ICO and WBMP first, which the bytes of a 32-bit size of 256 or more can form.
        if (BinaryPrimitives.ReadUInt32BigEndian(header[..4]) >= 256)
            return false;

        if (boxSize < (ulong)(headerSize + 8))
            return false;

        var availableLength = (int)Math.Min(boxSize, (ulong)header.Length);

        ReadOnlySpan<byte> majorBrand = header.Slice(headerSize, 4);

        foreach (byte[] brand in _stillImageBrands)
        {
            if (majorBrand.SequenceEqual(brand))
                return true;
        }

        for (int offset = headerSize + 8; offset + 4 <= availableLength; offset += 4)
        {
            ReadOnlySpan<byte> compatibleBrand = header.Slice(offset, 4);

            foreach (byte[] brand in _stillImageBrands)
            {
                if (compatibleBrand.SequenceEqual(brand))
                    return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Determines whether a size is that of a known BMP DIB header, from the core header to the version 5 header.
    /// </summary>
    ///
    /// <param name="dibHeaderSize">The DIB header size.</param>
    ///
    /// <returns><c>true</c> if the size is 12, 16, 40, 52, 56, 64, 108 or 124; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    internal static bool IsBmpHeaderSize(uint dibHeaderSize) => dibHeaderSize is 12 or 16 or 40 or 52 or 56 or 64 or 108 or 124;
}
