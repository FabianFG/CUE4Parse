using CUE4Parse.UE4.Exceptions;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Readers;
using CUE4Parse.Utils;

namespace CUE4Parse.UE4.IO.Objects;

public enum EIoStoreTocVersion : byte
{
    Invalid = 0,
    Initial,
    DirectoryIndex,
    PartitionSize,
    PerfectHash,
    PerfectHashWithOverflow,
    OnDemandMetaData,
    RemovedOnDemandMetaData,
    ReplaceIoChunkHashWithIoHash,
    AddedSourceHashes,
    ContainerEncryptionMethod,
    TocPatchFlags,
    EncryptedTocSections,

    LatestPlusOne,
    Latest = LatestPlusOne - 1
}

[Flags]
public enum EIoContainerFlags : byte
{
    None,
    Compressed	= (1 << 0),
    Encrypted	= (1 << 1),
    Signed		= (1 << 2),
    Indexed		= (1 << 3),
    OnDemand	= (1 << 4),
    Patch       = (1 << 5),
}

public class FIoStoreTocHeader
{
    public const int SIZE = 144;
    public static byte[] TOC_MAGIC = [0x2D, 0x3D, 0x3D, 0x2D, 0x2D, 0x3D, 0x3D, 0x2D, 0x2D, 0x3D, 0x3D, 0x2D, 0x2D, 0x3D, 0x3D, 0x2D]; // -==--==--==--==-
    public static ReadOnlySpan<byte> TOC_MAGIC_ArcheAgeChronicles => "X5=IoStore=Toc=!"u8;

    public readonly byte[] TocMagic;
    public readonly EIoStoreTocVersion Version;
    private readonly byte _reserved0;
    private readonly ushort _reserved1;
    public readonly uint TocHeaderSize;
    public readonly uint TocEntryCount;
    public readonly uint TocCompressedBlockEntryCount;
    public readonly uint TocCompressedBlockEntrySize;	// For sanity checking
    public readonly uint CompressionMethodNameCount;
    public readonly uint CompressionMethodNameLength;
    public readonly uint CompressionBlockSize;
    public readonly uint DirectoryIndexSize;
    public uint PartitionCount;
    public readonly FIoContainerId ContainerId;
    public readonly FGuid EncryptionKeyGuid;
    public readonly EIoContainerFlags ContainerFlags;
    public EIoEncryptionMethod EncryptionMethod;
    public readonly ushort _reserved4;
    public readonly uint TocChunkPerfectHashSeedsCount;
    public ulong PartitionSize;
    public readonly uint TocChunksWithoutPerfectHashCount;
    public readonly uint TocSourceHashCount;
    public uint EncryptionIVCount;
    public uint ChunkIdsSize;
    public uint ChunkMetaDataSize;
    public uint SourceHashesSize;
    private readonly ulong[] _reserved9;

    internal ulong[] CustomGameData;
    internal readonly bool IsMisaOnlineNewLayout;

    public const uint EncryptedTocSectionIVCount = 2;
    public const uint RuntimeBlockIVIdx = 0;
    public const uint ToolingBlockIVIdx = 1;

    public FIoStoreTocHeader(FArchive Ar)
    {
        TocMagic = Ar.ReadBytes(16);
        var magic = Ar.Game switch
        {
            GAME_ArcheAgeChronicles => TOC_MAGIC_ArcheAgeChronicles,
            _ => TOC_MAGIC,
        };
        if (!TocMagic.SequenceEqual(magic))
            throw new ParserException(Ar, "Invalid utoc magic");
        Version = Ar.Read<EIoStoreTocVersion>();
        _reserved0 = Ar.Read<byte>();
        _reserved1 = Ar.Read<ushort>();
        if (Ar.Game is GAME_MisaOnline)
        {
            TocHeaderSize = Ar.Read<uint>();
            TocEntryCount = Ar.Read<uint>();
            var firstField = Ar.Read<uint>();
            if (firstField < 4096) // 0.5.22695 starts with PartitionCount; older clients start with a compression block size.
            {
                IsMisaOnlineNewLayout = true;
                PartitionCount = firstField;
                TocChunksWithoutPerfectHashCount = Ar.Read<uint>();
                TocCompressedBlockEntrySize = Ar.Read<uint>();
                CompressionBlockSize = Ar.Read<uint>();
                TocChunkPerfectHashSeedsCount = Ar.Read<uint>();
                DirectoryIndexSize = Ar.Read<uint>();
                Ar.Position += sizeof(uint); // reserved
                ContainerId = Ar.Read<FIoContainerId>();
                EncryptionKeyGuid = Ar.Read<FGuid>();
                ContainerFlags = Ar.Read<EIoContainerFlags>();
                EncryptionMethod = Ar.Read<EIoEncryptionMethod>();
                _reserved4 = Ar.Read<ushort>();
                TocCompressedBlockEntryCount = Ar.Read<uint>();
                PartitionSize = Ar.Read<ulong>();
                CompressionMethodNameCount = Ar.Read<uint>();
                CompressionMethodNameLength = Ar.Read<uint>();
            }
            else
            {
                CompressionBlockSize = firstField;
                PartitionCount = Ar.Read<uint>();
                TocChunkPerfectHashSeedsCount = Ar.Read<uint>();
                TocCompressedBlockEntryCount = Ar.Read<uint>();
                DirectoryIndexSize = Ar.Read<uint>();
                CompressionMethodNameLength = Ar.Read<uint>();
                TocChunksWithoutPerfectHashCount = Ar.Read<uint>();
                PartitionSize = Ar.Read<ulong>();
                EncryptionKeyGuid = Ar.Read<FGuid>();
                ContainerFlags = Ar.Read<EIoContainerFlags>();
                EncryptionMethod = Ar.Read<EIoEncryptionMethod>();
                _reserved4 = Ar.Read<ushort>();
                TocCompressedBlockEntrySize = Ar.Read<uint>();
                ContainerId = Ar.Read<FIoContainerId>();
                CompressionMethodNameCount = Ar.Read<uint>();
                Ar.Position += sizeof(uint); // reserved
            }
            CustomGameData = Ar.ReadArray<ulong>(5);
            Ar.Position = Ar.Position.Align(4);
            return;
        }
        if (Ar.Game is GAME_ArcheAgeChronicles) Ar.Position += 8;
        TocHeaderSize = Ar.Read<uint>();
        TocEntryCount = Ar.Read<uint>();
        TocCompressedBlockEntryCount = Ar.Read<uint>();
        TocCompressedBlockEntrySize = Ar.Read<uint>();
        CompressionMethodNameCount = Ar.Read<uint>();
        CompressionMethodNameLength = Ar.Read<uint>();
        CompressionBlockSize = Ar.Read<uint>();
        DirectoryIndexSize = Ar.Read<uint>();
        PartitionCount = Ar.Read<uint>();
        ContainerId = Ar.Read<FIoContainerId>();
        EncryptionKeyGuid = Ar.Read<FGuid>();
        ContainerFlags = Ar.Read<EIoContainerFlags>();
        EncryptionMethod = Ar.Read<EIoEncryptionMethod>();
        _reserved4 = Ar.Read<ushort>();
        TocChunkPerfectHashSeedsCount = Ar.Read<uint>();
        PartitionSize = Ar.Read<ulong>();
        TocChunksWithoutPerfectHashCount = Ar.Read<uint>();
        if (Ar.Game < GAME_UE6_0 && Version < EIoStoreTocVersion.ContainerEncryptionMethod)
        {
            Ar.Position += sizeof(uint); // _reserved7
            CustomGameData = Ar.ReadArray<ulong>(5); // _reserved8
        }
        else
        {
            TocSourceHashCount = Ar.Read<uint>(); // _reserved7
            EncryptionIVCount = Ar.Read<uint>(); // _reserved8[0]
            ChunkIdsSize = Ar.Read<uint>(); // _reserved8[1]
            ChunkMetaDataSize = Ar.Read<uint>();
            SourceHashesSize = Ar.Read<uint>();
            _reserved9 = Ar.ReadArray<ulong>(3);
        }

        Ar.Position = Ar.Position.Align(4);
    }

    public bool HasEncryptedTocSections() => Version >= EIoStoreTocVersion.EncryptedTocSections && ContainerFlags.HasFlag(EIoContainerFlags.Encrypted) && !EncryptionMethodExcludesStoredIVs();
    public uint GetTocSectionIVCount() => HasEncryptedTocSections() && EncryptionMethodNeedsStoredIVs() ? EncryptedTocSectionIVCount : 0;

    public bool EncryptionMethodNeedsStoredIVs() => EncryptionMethod == EIoEncryptionMethod.AES_CTR;
    private bool EncryptionMethodExcludesStoredIVs() => EncryptionMethod == EIoEncryptionMethod.None || EncryptionMethod == EIoEncryptionMethod.AES;
}
