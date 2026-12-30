using System.Buffers.Binary;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Walks the top-level chunk headers of a WebP upload up to its end, seeking past the bytes already read.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
internal static class WebPTopLevelChunkReader
{
    /// <summary>
    /// The largest number of top-level chunks read before the walk gives up.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private const int _maximumChunks = 1024;

    /// <summary>
    /// Determines whether a WebP upload has only the top-level chunks that ImageSharp reads the same way as other decoders: one
    /// image chunk for a still image, and for an animation one <c>ANIM</c> chunk and its frames.
    /// </summary>
    ///
    /// <param name="stream">The upload stream.</param>
    /// <param name="length">The upload length.</param>
    /// <param name="header">The bytes already read from the start of the file, holding a valid WebP header and first chunk.</param>
    /// <param name="cancellationToken">The cancellation token for the read operation.</param>
    ///
    /// <returns>
    /// <c>true</c> if every chunk lies within the file, there are at most 1024 chunks, no odd-sized <c>VP8 </c> chunk is
    /// followed by more bytes, a still image has one <c>VP8 </c> or <c>VP8L</c> chunk and no <c>ANIM</c> or <c>ANMF</c> chunk,
    /// and an animation has only <c>ICCP</c>, <c>EXIF</c> and <c>XMP </c> chunks before one 6-byte <c>ANIM</c> chunk and only
    /// <c>ANMF</c>, <c>EXIF</c> and <c>XMP </c> chunks after it; otherwise, <c>false</c>.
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
    /// Walks to the end of the file, not of the RIFF container, as ImageSharp reads chunks up to the end of the stream and
    /// decodes the last image chunk. A seekable stream that is not <paramref name="length"/> bytes long gives <c>false</c>.
    /// Seeks to each chunk header past <paramref name="header"/>; a stream that cannot seek then gives <c>false</c>. The
    /// last chunk may omit the pad byte of an odd size.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public static async Task<bool> HasSingleImageAsync(Stream stream, long length, byte[] header, CancellationToken cancellationToken)
    {
        if (stream.CanSeek && stream.Length != length)
            return false;

        bool isAnimation = header.AsSpan(12, 4).SequenceEqual("VP8X"u8) && (header[20] & 0x02) is not 0;

        var chunkHeader = new byte[8];
        var animationCount = 0;
        var imageCount = 0;
        long position = 12;

        for (var count = 0; position < length; count++)
        {
            if (count is _maximumChunks || length - position < 8)
                return false;

            if (!await TryReadChunkHeaderAsync(stream, header, position, chunkHeader, cancellationToken))
                return false;

            uint chunkSize = BinaryPrimitives.ReadUInt32LittleEndian(chunkHeader.AsSpan(4, 4));

            if (chunkSize > length - position - 8)
                return false;

            ReadOnlySpan<byte> chunkType = chunkHeader.AsSpan(0, 4);

            long chunkEnd = position + 8 + chunkSize;
            bool isLossy = chunkType.SequenceEqual("VP8 "u8);

            if (isLossy && (chunkSize & 1) is 1 && chunkEnd < length)
                return false;

            if (position > 12 && !IsReadAlike(chunkType, chunkSize, isAnimation, animationCount > 0))
                return false;

            if (isLossy || chunkType.SequenceEqual("VP8L"u8))
            {
                imageCount++;
            }

            if (chunkType.SequenceEqual("ANIM"u8))
            {
                animationCount++;
            }

            position = Math.Min(chunkEnd + (chunkSize & 1), length);
        }

        return isAnimation ? imageCount is 0 && animationCount is 1 : imageCount is 1;
    }

    /// <summary>
    /// Determines whether ImageSharp reads a top-level chunk after the first one the same way as other decoders.
    /// </summary>
    ///
    /// <param name="chunkType">The four-byte chunk identifier.</param>
    /// <param name="chunkSize">The chunk size, without its pad byte.</param>
    /// <param name="isAnimation">Whether the <c>VP8X</c> chunk marks an animation.</param>
    /// <param name="hasAnimationChunk">Whether an <c>ANIM</c> chunk came before this chunk.</param>
    ///
    /// <returns>
    /// <c>true</c> if the chunk is no <c>ANIM</c> or <c>ANMF</c> chunk in a still image, or, in an animation, an <c>ICCP</c> or
    /// 6-byte <c>ANIM</c> chunk before the <c>ANIM</c> chunk, an <c>ANMF</c> chunk after it, or an <c>EXIF</c> or <c>XMP </c>
    /// chunk; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool IsReadAlike(ReadOnlySpan<byte> chunkType, uint chunkSize, bool isAnimation, bool hasAnimationChunk)
    {
        bool isAnimationChunk = chunkType.SequenceEqual("ANIM"u8);
        bool isFrame = chunkType.SequenceEqual("ANMF"u8);

        if (!isAnimation)
            return !isAnimationChunk && !isFrame;

        if (chunkType.SequenceEqual("EXIF"u8) || chunkType.SequenceEqual("XMP "u8))
            return true;

        // Before ANIM, ImageSharp reads ICCP and ANIM; after it, its frame loop skips no chunk but ANMF, EXIF and XMP.
        if (hasAnimationChunk)
            return isFrame;

        return chunkType.SequenceEqual("ICCP"u8) || (isAnimationChunk && chunkSize is 6);
    }

    /// <summary>
    /// Attempts to read the 8-byte header of a chunk, from the bytes already read or by seeking.
    /// </summary>
    ///
    /// <param name="stream">The upload stream.</param>
    /// <param name="header">The bytes already read from the start of the file.</param>
    /// <param name="position">The chunk offset, at least 8 bytes before the end of the file.</param>
    /// <param name="chunkHeader">The buffer of 8 bytes that receives the chunk header.</param>
    /// <param name="cancellationToken">The cancellation token for the read operation.</param>
    ///
    /// <returns><c>true</c> if all 8 bytes were read; otherwise, <c>false</c>.</returns>
    ///
    /// <exception cref="IOException">
    /// The file could not be read.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static async Task<bool> TryReadChunkHeaderAsync(
        Stream stream,
        byte[] header,
        long position,
        byte[] chunkHeader,
        CancellationToken cancellationToken
    )
    {
        if (position + chunkHeader.Length <= header.Length)
        {
            Array.Copy(header, position, chunkHeader, 0, chunkHeader.Length);

            return true;
        }

        if (!stream.CanSeek)
            return false;

        stream.Seek(position, SeekOrigin.Begin);

        return await stream.ReadAtLeastAsync(chunkHeader, chunkHeader.Length, false, cancellationToken) == chunkHeader.Length;
    }
}
