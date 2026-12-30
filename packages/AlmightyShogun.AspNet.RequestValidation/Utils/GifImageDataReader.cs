namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Skips the image data of a GIF frame the way ImageMagick decodes it, so that no other frame hides inside that data.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
internal static class GifImageDataReader
{
    /// <summary>
    /// The number of entries of an LZW code table, and the size that the length table of <see cref="TrySkip"/> needs.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public const int TableSize = 1 << _maximumBits;

    /// <summary>
    /// The largest width of an LZW code in bits.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private const int _maximumBits = 12;

    /// <summary>
    /// The block introducer of an image descriptor.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private const byte _imageIntroducer = 0x2C;

    /// <summary>
    /// The block introducer of an extension.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private const byte _extensionIntroducer = 0x21;

    /// <summary>
    /// Attempts to skip the image data of a frame: its LZW minimum code size and its chain of data sub-blocks.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="offset">The offset of the LZW minimum code size.</param>
    /// <param name="pixelCount">The number of pixels of the frame.</param>
    /// <param name="lengths">
    /// A table of at least <see cref="TableSize"/> entries for the pixel length of each LZW code; its contents are overwritten.
    /// </param>
    /// <param name="end">The offset after the block terminator of the chain when successful.</param>
    ///
    /// <returns>
    /// <c>true</c> if the LZW codes give every pixel and the chain ends within <paramref name="header"/>, and no image
    /// descriptor or extension introducer follows the sub-block in which the decoder stops; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <remarks>
    /// Walks the codes without producing pixels, and stops at the code that gives the last pixel. Gives <c>false</c> for a
    /// minimum code size below 2 or above 11, a first code, or first after a clear code, that is no pixel value, a code past
    /// the next table entry, an end code before the last pixel, or data that ends before it.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public static bool TrySkip(ReadOnlySpan<byte> header, int offset, long pixelCount, Span<ushort> lengths, out int end)
    {
        end = 0;

        if (offset >= header.Length || pixelCount <= 0)
            return false;

        int dataSize = header[offset];

        // ImageMagick rejects a size above 12, at 12 its first codes are wider than its table, and decoders differ below 2.
        if (dataSize is < 2 or >= _maximumBits)
            return false;

        int clearCode = 1 << dataSize;
        int endCode = clearCode + 1;
        int bits = dataSize + 1;
        int slot = clearCode + 2;
        var isFirstCode = true;
        var lastCode = 0;

        int nextBlock = offset + 1;
        int dataOffset = nextBlock;
        int dataEnd = nextBlock;
        uint buffer = 0;
        var bufferedBits = 0;

        while (true)
        {
            while (bufferedBits < bits)
            {
                if (dataOffset == dataEnd && !TryReadSubBlock(header, ref nextBlock, out dataOffset, out dataEnd))
                    return false;

                buffer |= (uint)header[dataOffset++] << bufferedBits;
                bufferedBits += 8;
            }

            var code = (int)(buffer & ((1u << bits) - 1));

            buffer >>= bits;
            bufferedBits -= bits;

            if (code == clearCode)
            {
                bits = dataSize + 1;
                slot = clearCode + 2;
                isFirstCode = true;

                continue;
            }

            if (code == endCode)
                return false;

            long codeLength;

            if (isFirstCode)
            {
                if (code >= clearCode)
                    return false;

                codeLength = 1;
                isFirstCode = false;
            }
            else
            {
                if (code > slot)
                    return false;

                int lastLength = lastCode < clearCode ? 1 : lengths[lastCode];

                codeLength = code < clearCode ? 1 : code < slot ? lengths[code] : lastLength + 1;

                if (slot < TableSize)
                {
                    lengths[slot] = (ushort)(lastLength + 1);
                    slot++;

                    if (slot >= 1 << bits && bits < _maximumBits)
                    {
                        bits++;
                    }
                }
            }

            lastCode = code;

            if (codeLength >= pixelCount)
                return TrySkipRemainingSubBlocks(header, nextBlock, out end);

            pixelCount -= codeLength;
        }
    }

    /// <summary>
    /// Attempts to read the next data sub-block of the chain, as the decoder does when it needs more bits.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="offset">The offset of the sub-block size byte, moved past the sub-block when successful.</param>
    /// <param name="dataOffset">The offset of the first data byte of the sub-block when successful.</param>
    /// <param name="dataEnd">The offset after the last data byte of the sub-block when successful.</param>
    ///
    /// <returns>
    /// <c>true</c> if the sub-block holds data and ends within <paramref name="header"/>; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadSubBlock(ReadOnlySpan<byte> header, ref int offset, out int dataOffset, out int dataEnd)
    {
        dataOffset = 0;
        dataEnd = 0;

        if (offset >= header.Length)
            return false;

        int blockSize = header[offset];

        if (blockSize is 0 || blockSize >= header.Length - offset)
            return false;

        dataOffset = offset + 1;
        dataEnd = dataOffset + blockSize;
        offset = dataEnd;

        return true;
    }

    /// <summary>
    /// Attempts to skip the sub-blocks after the one in which the decoder stops, which it reads one byte at a time as blocks.
    /// </summary>
    ///
    /// <param name="header">The image header bytes.</param>
    /// <param name="offset">The offset of the next sub-block size byte.</param>
    /// <param name="end">The offset after the block terminator when successful.</param>
    ///
    /// <returns>
    /// <c>true</c> if the chain ends within <paramref name="header"/> and none of its bytes, size bytes included, is an image
    /// descriptor or extension introducer; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TrySkipRemainingSubBlocks(ReadOnlySpan<byte> header, int offset, out int end)
    {
        end = 0;

        while (offset < header.Length)
        {
            int blockSize = header[offset];

            if (blockSize is 0)
            {
                end = offset + 1;

                return true;
            }

            if (blockSize >= header.Length - offset)
                return false;

            // A decoder reads an image descriptor here, or an extension that runs past the chain and loses the block structure.
            if (header.Slice(offset, blockSize + 1).IndexOfAny(_imageIntroducer, _extensionIntroducer) >= 0)
                return false;

            offset += blockSize + 1;
        }

        return false;
    }
}
