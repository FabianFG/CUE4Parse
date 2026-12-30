using System.Buffers.Binary;

namespace CUE4Parse.UE4.Writers;

public class FArchiveWriter : BinaryWriter
{
    private readonly MemoryStream _memoryData;
    private readonly bool bUseBigEndian;

    public FArchiveWriter(bool useBigEndian = false)
    {
        _memoryData = new MemoryStream {Position = 0};
        OutStream = _memoryData;

        bUseBigEndian = useBigEndian;
    }

    public byte[] GetBuffer() => _memoryData.ToArray();
    public ReadOnlySpan<byte> GetBufferAsSpan() => _memoryData.GetBuffer().AsSpan(0, (int) _memoryData.Length);

    public long Length => _memoryData.Length;
    public long Position => _memoryData.Position;

    public void WriteAt(int position, ReadOnlySpan<byte> value)
    {
        if (position < 0 || position > _memoryData.Length - value.Length)
            throw new ArgumentOutOfRangeException(nameof(position));

        value.CopyTo(_memoryData.GetBuffer().AsSpan(position, value.Length));
    }

    public void WriteAt(int position, int value)
    {
        Span<byte> bytes = stackalloc byte[4];
        if (bUseBigEndian) BinaryPrimitives.WriteInt32BigEndian(bytes, value);
        else BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
        WriteAt(position, bytes);
    }

    public override void Write(short value)
    {
        if (bUseBigEndian) value = BinaryPrimitives.ReverseEndianness(value);
        base.Write(value);
    }

    public override void Write(ushort value)
    {
        if (bUseBigEndian) value = BinaryPrimitives.ReverseEndianness(value);
        base.Write(value);
    }

    public override void Write(int value)
    {
        if (bUseBigEndian) value = BinaryPrimitives.ReverseEndianness(value);
        base.Write(value);
    }

    public override void Write(uint value)
    {
        if (bUseBigEndian) value = BinaryPrimitives.ReverseEndianness(value);
        base.Write(value);
    }

    public override void Write(long value)
    {
        if (bUseBigEndian) value = BinaryPrimitives.ReverseEndianness(value);
        base.Write(value);
    }

    public override void Write(ulong value)
    {
        if (bUseBigEndian) value = BinaryPrimitives.ReverseEndianness(value);
        base.Write(value);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        _memoryData.Dispose();
    }
}
