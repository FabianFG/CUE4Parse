using System.Runtime.InteropServices;
using CUE4Parse.UE4.Readers;
using CUE4Parse.UE4.Versions;

namespace CUE4Parse.UE4.IO.Objects;

[StructLayout(LayoutKind.Sequential, Size = 12)]
public readonly struct FIoStoreTocCompressedBlockEntry
{
    public const int SIZE = 5 + 3 + 3 + 1;

    private const int OffsetBits = 40;
    private const ulong OffsetMask = (1ul << OffsetBits) - 1ul;
    private const int SizeBits = 24;
    private const uint SizeMask = (1 << SizeBits) - 1;
    private const int SizeShift = 8;

    public long Offset => (long) (Offset_CompressedSize & OffsetMask);
    public uint CompressedSize => (uint) ((Offset_CompressedSize >> OffsetBits) & SizeMask);
    public uint UncompressedSize => UncompressedSize_CompressionMethodIndex & SizeMask;
    public byte CompressionMethodIndex => (byte) (UncompressedSize_CompressionMethodIndex >> SizeBits);
    public readonly ulong Offset_CompressedSize;
    public readonly uint UncompressedSize_CompressionMethodIndex;


    public FIoStoreTocCompressedBlockEntry(FArchive Ar)
    {
        if (Ar.Game is GAME_MisaOnline)
        {
            var uncompressedSizeAndMethod = Ar.Read<uint>();
            var compressedSizeAndOffset = Ar.Read<uint>();
            var offsetHigh = Ar.Read<uint>();
            var offset = ((ulong) offsetHigh << 8) | (compressedSizeAndOffset >> 24);
            Offset_CompressedSize = offset | ((ulong) (compressedSizeAndOffset & SizeMask) << OffsetBits);
            UncompressedSize_CompressionMethodIndex = uncompressedSizeAndMethod;
            return;
        }

        Offset_CompressedSize = Ar.Read<ulong>();
        UncompressedSize_CompressionMethodIndex = Ar.Read<uint>();
    }

    internal static FIoStoreTocCompressedBlockEntry FromMisaOnlineNew(FArchive Ar)
    {
        // 0.5.22695 interleaves the five offset bytes with size and method bytes.
        var bytes = Ar.ReadSpan(SIZE);
        var offset = (ulong) bytes[4] | ((ulong) bytes[9] << 8) | ((ulong) bytes[7] << 16) |
                     ((ulong) bytes[2] << 24) | ((ulong) bytes[8] << 32);
        var compressedSize = (uint) bytes[3] | ((uint) bytes[11] << 8) | ((uint) bytes[10] << 16);
        var uncompressedSize = (uint) bytes[6] | ((uint) bytes[0] << 8) | ((uint) bytes[5] << 16);
        return new FIoStoreTocCompressedBlockEntry(offset | ((ulong) compressedSize << OffsetBits),
            uncompressedSize | ((uint) bytes[1] << SizeBits));
    }

    private FIoStoreTocCompressedBlockEntry(ulong offsetCompressedSize, uint uncompressedSizeCompressionMethodIndex)
    {
        Offset_CompressedSize = offsetCompressedSize;
        UncompressedSize_CompressionMethodIndex = uncompressedSizeCompressionMethodIndex;
    }

    public override string ToString()
    {
        return $"{nameof(Offset)} {Offset}: From {CompressedSize} To {UncompressedSize}";
    }
}
