using System.Buffers.Binary;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Checks the top-level boxes of an ISO base-media upload by reading only the header of each box.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
internal static class IsoBmffTopLevelBoxReader
{
    /// <summary>
    /// The maximum number of top-level boxes read from one file.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private const int _maximumBoxes = 1024;

    /// <summary>
    /// The <c>meta</c> box type as a big-endian integer.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private const uint _metaType = 0x6D657461;

    /// <summary>
    /// The <c>moov</c> box type as a big-endian integer.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private const uint _movieType = 0x6D6F6F76;

    /// <summary>
    /// Determines whether the top-level boxes of the whole file hold exactly one <c>meta</c> box and no <c>moov</c> box.
    /// </summary>
    ///
    /// <param name="stream">The upload stream.</param>
    /// <param name="length">The upload length.</param>
    /// <param name="header">The bytes already read from the start of the file.</param>
    /// <param name="cancellationToken">The cancellation token for the read operation.</param>
    ///
    /// <returns>
    /// <c>true</c> if a seekable stream is <paramref name="length"/> bytes long, every box fits in the file, there are at most
    /// 1024 boxes, and exactly one is a <c>meta</c>, which ends within <paramref name="header"/>, and none a <c>moov</c>;
    /// otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Seeks to each box header past <paramref name="header"/>; on a stream that cannot seek, every box must end within
    /// <paramref name="header"/>. A box of size 0 runs to the end of the file.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public static async Task<bool> HasSingleMetaAsync(Stream stream, long length, byte[] header, CancellationToken cancellationToken)
    {
        if (stream.CanSeek && stream.Length != length)
            return false;

        long position = 0;

        var boxHeader = new byte[16];
        var metaCount = 0;

        for (var count = 0; position < length; count++)
        {
            if (count is _maximumBoxes)
                return false;

            int read = await ReadBoxHeaderAsync(stream, header, position, length, boxHeader, cancellationToken);

            if (!TryReadBoxHeader(boxHeader, read, length - position, out long size, out uint type))
                return false;

            if (!stream.CanSeek && position + size > header.Length)
                return false;

            switch (type)
            {
                case _movieType:
                case _metaType when position + size > header.Length:
                    return false;
                case _metaType:
                    metaCount++;
                    break;
            }

            position += size;
        }

        return metaCount is 1;
    }

    /// <summary>
    /// Reads up to 16 bytes of the box header at a file position, from the header bytes or by seeking the stream.
    /// </summary>
    ///
    /// <param name="stream">The file stream.</param>
    /// <param name="header">The bytes already read from the start of the file.</param>
    /// <param name="position">The box position.</param>
    /// <param name="length">The file length.</param>
    /// <param name="boxHeader">The 16-byte buffer that receives the box header.</param>
    /// <param name="cancellationToken">The cancellation token for the read operation.</param>
    ///
    /// <returns>The number of bytes read, or 0 when the stream cannot seek to the position.</returns>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static async Task<int> ReadBoxHeaderAsync(
        Stream stream,
        byte[] header,
        long position,
        long length,
        byte[] boxHeader,
        CancellationToken cancellationToken
    )
    {
        var wanted = (int)Math.Min(boxHeader.Length, length - position);

        if (position + wanted <= header.Length)
        {
            Array.Copy(header, position, boxHeader, 0, wanted);

            return wanted;
        }

        if (!stream.CanSeek)
            return 0;

        stream.Seek(position, SeekOrigin.Begin);

        return await stream.ReadAtLeastAsync(boxHeader.AsMemory(0, wanted), wanted, false, cancellationToken);
    }

    /// <summary>
    /// Attempts to read the size and type of a top-level box header.
    /// </summary>
    ///
    /// <param name="boxHeader">The box header buffer.</param>
    /// <param name="read">The number of bytes read into <paramref name="boxHeader"/>.</param>
    /// <param name="bytesLeft">The number of file bytes from the box position to the end of the file.</param>
    /// <param name="size">The box size when successful; a stored 0 becomes <paramref name="bytesLeft"/>.</param>
    /// <param name="type">The box type as a big-endian integer when successful.</param>
    ///
    /// <returns><c>true</c> if the header is complete and the box fits in the file; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadBoxHeader(byte[] boxHeader, int read, long bytesLeft, out long size, out uint type)
    {
        size = 0;
        type = 0;

        if (read < 8)
            return false;

        size = BinaryPrimitives.ReadUInt32BigEndian(boxHeader);
        type = BinaryPrimitives.ReadUInt32BigEndian(boxHeader.AsSpan(4, 4));

        var headerSize = 8;

        switch (size)
        {
            case 1 when read < 16:
                return false;
            case 1:
            {
                ulong largeSize = BinaryPrimitives.ReadUInt64BigEndian(boxHeader.AsSpan(8, 8));

                if (largeSize > long.MaxValue)
                    return false;

                size = (long)largeSize;
                headerSize = 16;

                break;
            }
            case 0:
                size = bytesLeft;
                break;
        }

        return size >= headerSize && size <= bytesLeft;
    }
}
