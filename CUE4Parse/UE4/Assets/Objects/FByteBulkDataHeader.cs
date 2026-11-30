using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.IO.Objects;
using CUE4Parse.UE4.Versions;
using Newtonsoft.Json;
using static CUE4Parse.UE4.Assets.Objects.EBulkDataFlags;

namespace CUE4Parse.UE4.Assets.Objects;

[JsonConverter(typeof(FByteBulkDataHeaderConverter))]
public readonly struct FByteBulkDataHeader
{
    public readonly EBulkDataFlags BulkDataFlags;
    public readonly int ElementCount;
    public readonly uint SizeOnDisk;
    public readonly long OffsetInFile;
    public readonly FBulkDataCookedIndex CookedIndex;

    /// <summary>
    /// UE6 cooked packages store inline payloads after the export data instead of right after the bulk data meta.
    /// When set, this is the raw position of the payload in the export archive and nothing follows the meta inline.
    /// </summary>
    public long? InlinePayloadPosition { get; init; }

    private const EBulkDataFlags NotInlineFlags = BULKDATA_PayloadAtEndOfFile | BULKDATA_PayloadInSeperateFile |
        BULKDATA_OptionalPayload | BULKDATA_MemoryMappedPayload | BULKDATA_Unused;

    public static bool IsInlinePayload(EBulkDataFlags flags) => (flags & NotInlineFlags) == 0;

    public FByteBulkDataHeader(EBulkDataFlags bulkDataFlags, int elementCount, uint sizeOnDisk, long offsetInFile, FBulkDataCookedIndex cookedIndex)
    {
        BulkDataFlags = bulkDataFlags;
        ElementCount = elementCount;
        SizeOnDisk = sizeOnDisk;
        OffsetInFile = offsetInFile;
        CookedIndex = cookedIndex;
    }

    public FByteBulkDataHeader(FByteBulkDataHeader header)
    {
        BulkDataFlags = header.BulkDataFlags;
        ElementCount = header.ElementCount;
        SizeOnDisk = header.SizeOnDisk;
        OffsetInFile = header.OffsetInFile;
        CookedIndex = header.CookedIndex;
        InlinePayloadPosition = header.InlinePayloadPosition;
    }

    public FByteBulkDataHeader(FAssetArchive Ar)
    {
        CookedIndex = FBulkDataCookedIndex.Default;

        // The bulk data map of the realm the export belongs to wins over the owner package's one.
        // An optional segment has its own map, so using the package's would resolve wrong entries.
        var bulkDataMap = Ar.BulkDataMap ?? (Ar.Owner as IoPackage)?.BulkDataMap;
        if (bulkDataMap is { Length: > 0 })
        {
            var dataIndex = Ar.Read<int>();
            if (dataIndex >= 0 && dataIndex < bulkDataMap.Length)
            {
                var metaData = bulkDataMap[dataIndex];
                BulkDataFlags = (EBulkDataFlags) metaData.Flags;
                ElementCount = (int) metaData.SerialSize;
                SizeOnDisk = (uint) metaData.SerialSize; // ??
                OffsetInFile = (long) metaData.SerialOffset;
                CookedIndex = metaData.CookedIndex;
                // Packages with an inline bulk data section keep the payloads after the export data,
                // their lookup table offset is relative to the start of the package chunk
                if (Ar.InlineBulkDataSection && IsInlinePayload(BulkDataFlags))
                    InlinePayloadPosition = OffsetInFile;
                return;
            }
            Ar.Position -= 4;
        }

        if (Ar.Owner is Package { DataResourceMap.Length: > 0 } pkg)
        {
            var dataIndex = Ar.Read<int>();
            if (dataIndex >= 0 && dataIndex < pkg.DataResourceMap.Length)
            {
                var metaData = pkg.DataResourceMap[dataIndex];
                BulkDataFlags = (EBulkDataFlags) metaData.LegacyBulkDataFlags;
                ElementCount = (int) metaData.RawSize;
                OffsetInFile = metaData.SerialOffset;
                SizeOnDisk = (uint) metaData.SerialSize;
                CookedIndex = metaData.CookedIndex;
                // UE6 cooked packages store inline payloads after the export data with an offset relative to
                // BulkDataStartOffset. Older cooks stored the absolute offset of the payload right after the index.
                if (Ar.Game >= GAME_UE6_0 && IsInlinePayload(BulkDataFlags) && OffsetInFile != Ar.AbsolutePosition)
                    InlinePayloadPosition = pkg.Summary.BulkDataStartOffset + OffsetInFile - Ar.AbsoluteOffset;
                return;
            }
            Ar.Position -= 4;
        }

        BulkDataFlags = Ar.Read<EBulkDataFlags>();
        if (Ar.Game == GAME_APBReloaded && (BulkDataFlags & (EBulkDataFlags) 0x100) != 0)
        {
            BulkDataFlags &= ~(EBulkDataFlags) 0x100;
            BulkDataFlags |= BULKDATA_ForceInlinePayload;
        }

        ElementCount = BulkDataFlags.HasFlag(BULKDATA_Size64Bit) ? (int) Ar.Read<long>() : Ar.Read<int>();
        SizeOnDisk = BulkDataFlags.HasFlag(BULKDATA_Size64Bit) ? (uint) Ar.Read<long>() : Ar.Read<uint>();
        if (Ar.Game == GAME_RocketLeague && Ar.LicenseeVer > 22)
        {
            if (BulkDataFlags.HasFlag(BULKDATA_PayloadAtEndOfFile))
            {
                OffsetInFile = Ar.Read<long>();
            }
            else
            {
                OffsetInFile = Ar.Position;
            }
        }
        else
        {
            OffsetInFile = Ar.Ver >= EUnrealEngineObjectUE4Version.BULKDATA_AT_LARGE_OFFSETS ? Ar.Read<long>() : Ar.Read<int>();
        }
        if (!BulkDataFlags.HasFlag(BULKDATA_NoOffsetFixUp) && Ar.Owner is not null) // UE4.26 flag
        {
            OffsetInFile += Ar.Owner.Summary.BulkDataStartOffset;
        }

        if (BulkDataFlags.HasFlag(BULKDATA_BadDataVersion))
        {
            Ar.Position += sizeof(ushort);
            BulkDataFlags &= ~BULKDATA_BadDataVersion;
        }

        if (BulkDataFlags.HasFlag(BULKDATA_DuplicateNonOptionalPayload))
        {
            Ar.Position += sizeof(EBulkDataFlags); // DuplicateFlags
            Ar.Position += BulkDataFlags.HasFlag(BULKDATA_Size64Bit) ? sizeof(long) : sizeof(uint); // DuplicateSizeOnDisk
            Ar.Position += Ar.Ver >= EUnrealEngineObjectUE4Version.BULKDATA_AT_LARGE_OFFSETS ? sizeof(long) : sizeof(int); // DuplicateOffset
        }

        if (Ar.Game == GAME_LetItDie) Ar.Position += 8;
    }
}
