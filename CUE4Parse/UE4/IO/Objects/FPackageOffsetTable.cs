using System.Text;
using CUE4Parse.UE4.Readers;

namespace CUE4Parse.UE4.IO.Objects;

/// <summary>
/// UE6 package offset table ("SPOT"). With WITH_OFFSET_TABLE (on by default since late 2026 in //UE6/Main) the
/// primary block follows the 16 byte <see cref="FZenPackageSummary"/> and every section of the Zen package header
/// is one of its rows. Span offsets are relative to the start of the package chunk.
/// </summary>
public class FPackageOffsetTable
{
    public const uint Magic = 0x544F5053; // "SPOT"
    public const byte Version = 1;
    public const int EntrySize = 16;

    public readonly struct FSpan(long offset, long size)
    {
        public readonly long Offset = offset;
        public readonly long Size = size;
        public bool IsValid => Offset >= 0;
    }

    public readonly Dictionary<string, FSpan> Rows = new();
    public readonly long OverflowOffset;

    private FPackageOffsetTable(FArchive Ar)
    {
        var start = Ar.Position;
        var header = ReadEntry(Ar, out _);
        OverflowOffset = header.Offset;
        var numRows = (int) (header.Size / EntrySize) - 1;
        for (var i = 0; i < numRows; i++)
        {
            var span = ReadEntry(Ar, out var fourCc);
            if (fourCc == 0) continue; // unused row
            Rows.TryAdd(FourCcToString(fourCc), span);
        }

        // Overflow blocks only hold runtime rows the Zen header doesn't need (e.g. "ness"), so they are read best effort
        var guard = 0;
        var next = OverflowOffset;
        while (next > start && next + EntrySize <= Ar.Length && guard++ < 64)
        {
            Ar.Position = next;
            if (Ar.Read<uint>() != Magic) break;
            Ar.Position = next;
            var overflowHeader = ReadEntry(Ar, out _);
            var overflowRows = (int) (overflowHeader.Size / EntrySize) - 1;
            if (overflowRows < 0 || next + overflowHeader.Size > Ar.Length) break;
            for (var i = 0; i < overflowRows; i++)
            {
                var span = ReadEntry(Ar, out var fourCc);
                if (fourCc != 0) Rows.TryAdd(FourCcToString(fourCc), span);
            }
            if (overflowHeader.Offset <= next) break;
            next = overflowHeader.Offset;
        }
    }

    private static FSpan ReadEntry(FArchive Ar, out uint fourCc)
    {
        fourCc = Ar.Read<uint>();
        Ar.Position += sizeof(ushort); // Version + EntrySize for the header, Reserved for rows
        var offsetHigh = Ar.Read<byte>();
        var sizeHigh = Ar.Read<byte>();
        var offsetLow = Ar.Read<uint>();
        var sizeLow = Ar.Read<uint>();
        return new FSpan(((long) offsetHigh << 32) | offsetLow, ((long) sizeHigh << 32) | sizeLow);
    }

    private static string FourCcToString(uint fourCc) => Encoding.ASCII.GetString(BitConverter.GetBytes(fourCc));

    public FSpan Find(string fourCc) => Rows.TryGetValue(fourCc, out var span) ? span : new FSpan(-1, 0);

    /// <summary>Checks for a valid SPOT primary block at the current position without moving it.</summary>
    public static bool IsPresent(FArchive Ar)
    {
        var pos = Ar.Position;
        try
        {
            if (pos + EntrySize > Ar.Length) return false;
            var magic = Ar.Read<uint>();
            var version = Ar.Read<byte>();
            var entrySize = Ar.Read<byte>();
            Ar.Position += 2;
            Ar.Position += sizeof(uint); // overflow offset low
            var size = Ar.Read<uint>();
            return magic == Magic && version == Version && entrySize == EntrySize && size >= EntrySize && size % EntrySize == 0;
        }
        finally
        {
            Ar.Position = pos;
        }
    }

    public static bool TryRead(FArchive Ar, out FPackageOffsetTable table)
    {
        table = null!;
        if (!IsPresent(Ar)) return false;
        table = new FPackageOffsetTable(Ar);
        return true;
    }
}
