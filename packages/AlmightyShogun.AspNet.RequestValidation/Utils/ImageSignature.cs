using System.Buffers.Binary;
using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Identifies image formats by their file signatures.
/// </summary>
/// <remarks>
/// Recognizes more formats than <see cref="ImageDimensionsReader"/>.
/// Signature recognition does not verify the entire image contents.
/// </remarks>
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal static class ImageSignature
{
    /// <summary>
    /// The maximum number of bytes read for signature recognition.
    /// </summary>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private const int _signatureBytes = 32;

    /// <summary>
    /// The PNG file signature.
    /// </summary>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static readonly byte[] _pngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>
    /// The little-endian TIFF file signature.
    /// </summary>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static readonly byte[] _tiffLittleEndianSignature = [0x49, 0x49, 0x2A, 0x00];

    /// <summary>
    /// The big-endian TIFF file signature.
    /// </summary>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static readonly byte[] _tiffBigEndianSignature = [0x4D, 0x4D, 0x00, 0x2A];

    /// <summary>
    /// The Windows icon file signature.
    /// </summary>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static readonly byte[] _iconSignature = [0x00, 0x00, 0x01, 0x00];

    /// <summary>
    /// The recognized ISO base-media image container brands.
    /// </summary>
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
    /// Checks whether an uploaded file has a recognized image signature.
    /// </summary>
    /// <param name="file">The uploaded file to inspect.</param>
    /// <param name="cancellationToken">The cancellation token for the read operation.</param>
    /// <returns><c>true</c> if a recognized signature is found; otherwise, <c>false</c>.</returns>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static async Task<bool> IsImageAsync(IFormFile file, CancellationToken cancellationToken)
    {
        if (file.Length <= 0)
            return false;

        var buffer = new byte[(int)Math.Min(file.Length, _signatureBytes)];

        await using Stream stream = file.OpenReadStream();

        var offset = 0;

        while (offset < buffer.Length)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(offset, buffer.Length - offset), cancellationToken);

            if (read == 0) break;

            offset += read;
        }

        return IsImage(buffer.AsSpan(0, offset));
    }

    /// <summary>
    /// Checks the header against all supported image signatures.
    /// </summary>
    /// <param name="header">The file header bytes.</param>
    /// <returns><c>true</c> if any signature matches; otherwise, <c>false</c>.</returns>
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
    /// <param name="header">The file header bytes.</param>
    /// <returns><c>true</c> if the signature matches; otherwise, <c>false</c>.</returns>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsPng(ReadOnlySpan<byte> header)
        => header.Length >= 8 && header[..8].SequenceEqual(_pngSignature);

    /// <summary>
    /// Checks for a GIF87a or GIF89a signature.
    /// </summary>
    /// <param name="header">The file header bytes.</param>
    /// <returns><c>true</c> if either signature matches; otherwise, <c>false</c>.</returns>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsGif(ReadOnlySpan<byte> header)
        => header.Length >= 6 && (header[..6].SequenceEqual("GIF87a"u8) || header[..6].SequenceEqual("GIF89a"u8));

    /// <summary>
    /// Checks for a JPEG start-of-image marker followed by another marker prefix.
    /// </summary>
    /// <param name="header">The file header bytes.</param>
    /// <returns><c>true</c> if the signature matches; otherwise, <c>false</c>.</returns>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsJpeg(ReadOnlySpan<byte> header)
        => header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;

    /// <summary>
    /// Checks for RIFF and WebP signatures.
    /// </summary>
    /// <param name="header">The file header bytes.</param>
    /// <returns><c>true</c> if both signatures match; otherwise, <c>false</c>.</returns>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsWebP(ReadOnlySpan<byte> header)
        => header.Length >= 12 && header[..4].SequenceEqual("RIFF"u8) && header.Slice(8, 4).SequenceEqual("WEBP"u8);

    /// <summary>
    /// Checks for a BMP signature.
    /// </summary>
    /// <param name="header">The file header bytes.</param>
    /// <returns><c>true</c> if the signature matches; otherwise, <c>false</c>.</returns>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsBmp(ReadOnlySpan<byte> header) => header.Length >= 2 && header[..2].SequenceEqual("BM"u8);

    /// <summary>
    /// Checks for a little-endian or big-endian TIFF signature.
    /// </summary>
    /// <param name="header">The file header bytes.</param>
    /// <returns><c>true</c> if either signature matches; otherwise, <c>false</c>.</returns>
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
    /// <param name="header">The file header bytes.</param>
    /// <returns><c>true</c> if the signature matches; otherwise, <c>false</c>.</returns>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsIcon(ReadOnlySpan<byte> header)
        => header.Length >= 4 && header[..4].SequenceEqual(_iconSignature);

    /// <summary>
    /// Checks for a recognized image brand in an ISO base-media container.
    /// </summary>
    /// <param name="header">The file header bytes.</param>
    /// <returns><c>true</c> if a recognized image brand is found; otherwise, <c>false</c>.</returns>
    /// <remarks>
    /// Checks both the major brand and available compatible brands within the declared file type box.
    /// </remarks>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsStillImageContainer(ReadOnlySpan<byte> header)
    {
        if (header.Length < 16 || !header.Slice(4, 4).SequenceEqual("ftyp"u8))
            return false;

        uint boxSize = BinaryPrimitives.ReadUInt32BigEndian(header[..4]);

        if (boxSize < 16)
            return false;

        var availableLength = (int)Math.Min(boxSize, (uint)header.Length);

        ReadOnlySpan<byte> majorBrand = header.Slice(8, 4);

        foreach (byte[] brand in _stillImageBrands)
            if (majorBrand.SequenceEqual(brand))
                return true;

        for (var offset = 16; offset + 4 <= availableLength; offset += 4)
        {
            ReadOnlySpan<byte> compatibleBrand = header.Slice(offset, 4);

            foreach (byte[] brand in _stillImageBrands)
                if (compatibleBrand.SequenceEqual(brand))
                    return true;
        }

        return false;
    }
}
