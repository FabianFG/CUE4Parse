using System.Buffers.Binary;
using CUE4Parse.UE4.Exceptions;
using K4os.Compression.LZ4;

namespace CUE4Parse.GameTypes.Aion2.Objects;

public static class FAion2AtbkContainer
{
    public const uint Magic = 0x4B425441;
    private const int HeaderSize = 48;

    public static bool IsAtbk(byte[] data, long position) =>
        position + HeaderSize <= data.Length &&
        BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan((int) position)) == Magic;

    public static byte[] Decode(byte[] data, int position, string tableName)
    {
        var hdr = data.AsSpan(position, HeaderSize);
        var version = BinaryPrimitives.ReadUInt32LittleEndian(hdr[4..]);
        var rowCount = BinaryPrimitives.ReadInt32LittleEndian(hdr[8..]);
        var blockCount = BinaryPrimitives.ReadInt32LittleEndian(hdr[12..]);
        var indexOffset = checked((int) BinaryPrimitives.ReadInt64LittleEndian(hdr[20..]));
        var indexRawSize = checked((int) BinaryPrimitives.ReadInt64LittleEndian(hdr[28..]));
        var indexPackedSize = checked((int) BinaryPrimitives.ReadInt64LittleEndian(hdr[36..]));

        if (version != 1)
            throw new ParserException($"AION2 ATBK {tableName}: unknown version {version}");
        if (rowCount < 0 || blockCount < 0 || indexOffset < position + HeaderSize || indexOffset + indexPackedSize > data.Length)
            throw new ParserException($"AION2 ATBK {tableName}: bad header (rows {rowCount}, blocks {blockCount}, index {indexOffset}+{indexPackedSize}, len {data.Length})");

        var index = new byte[indexRawSize];
        var written = LZ4Codec.Decode(data.AsSpan(indexOffset, indexPackedSize), index);
        if (written != indexRawSize)
            throw new ParserException($"AION2 ATBK {tableName}: index LZ4 decode failed ({written}/{indexRawSize})");

        var ip = 0;
        var blockRows = new int[blockCount];
        var blockPacked = new int[blockCount];
        for (var i = 0; i < blockCount; i++)
        {
            blockRows[i] = ReadVarInt(index, ref ip);
            ip += 4;
            blockPacked[i] = ReadVarInt(index, ref ip);
        }

        var rowSizes = new int[rowCount];
        long total = 0;
        for (var i = 0; i < rowCount; i++)
        {
            rowSizes[i] = ReadVarInt(index, ref ip);
            total += rowSizes[i];
        }

        var output = new byte[checked(4 + total)];
        BinaryPrimitives.WriteInt32LittleEndian(output, rowCount);
        var src = position + HeaderSize;
        var dst = 4;
        var row = 0;
        for (var i = 0; i < blockCount; i++)
        {
            var rawSize = 0;
            for (var r = 0; r < blockRows[i]; r++) rawSize += rowSizes[row + r];
            row += blockRows[i];

            if (src + blockPacked[i] > indexOffset)
                throw new ParserException($"AION2 ATBK {tableName}: block {i} runs into the index");
            var n = LZ4Codec.Decode(data.AsSpan(src, blockPacked[i]), output.AsSpan(dst, rawSize));
            if (n != rawSize)
                throw new ParserException($"AION2 ATBK {tableName}: block {i} LZ4 decode failed ({n}/{rawSize})");
            src += blockPacked[i];
            dst += rawSize;
        }

        if (row != rowCount || dst != output.Length)
            throw new ParserException($"AION2 ATBK {tableName}: rows {row}/{rowCount}, bytes {dst}/{output.Length}");
        return output;
    }

    private static int ReadVarInt(byte[] buf, ref int i)
    {
        int value = 0, shift = 0;
        while (true)
        {
            if (i >= buf.Length || shift > 28)
                throw new ParserException("AION2 ATBK: index varint out of range");
            var c = buf[i++];
            value |= (c & 0x7F) << shift;
            if (c < 0x80) return value;
            shift += 7;
        }
    }
}
