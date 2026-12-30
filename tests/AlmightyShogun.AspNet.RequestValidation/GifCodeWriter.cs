namespace AlmightyShogun.AspNet.RequestValidation.Tests;

// Writes GIF LZW codes least significant bit first, each at the width the decoder reads it with: the decoder adds a table
// entry for every code but the first after a clear code, and widens its codes when the table reaches the next power of two.
public sealed class GifCodeWriter(byte minimumCodeSize)
{
    private uint _buffer;

    private int _bufferedBits;

    private bool _isFirstCode = true;

    private int _bits = minimumCodeSize + 1;

    private readonly List<byte> _bytes = [];

    private int _slot = (1 << minimumCodeSize) + 2;

    public void WriteClear()
    {
        WriteBits(1 << minimumCodeSize);

        _bits = minimumCodeSize + 1;
        _slot = (1 << minimumCodeSize) + 2;
        _isFirstCode = true;
    }

    public void Write(int code)
    {
        WriteBits(code);

        if (!_isFirstCode && _slot < 4096)
        {
            _slot++;

            if (_slot >= 1 << _bits && _bits < 12)
            {
                _bits++;
            }
        }

        _isFirstCode = false;
    }

    public byte[] ToArray() => [.. _bytes, .. _bufferedBits > 0 ? new[] { (byte)_buffer } : []];

    private void WriteBits(int code)
    {
        _buffer |= (uint)code << _bufferedBits;
        _bufferedBits += _bits;

        while (_bufferedBits >= 8)
        {
            _bytes.Add((byte)_buffer);
            _buffer >>= 8;
            _bufferedBits -= 8;
        }
    }
}
