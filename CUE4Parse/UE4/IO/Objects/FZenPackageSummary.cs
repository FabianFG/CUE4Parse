using System.Runtime.InteropServices;
using CUE4Parse.UE4.Objects.Core.Serialization;
using CUE4Parse.UE4.Objects.UObject;
using CUE4Parse.UE4.Readers;
using CUE4Parse.UE4.Versions;

namespace CUE4Parse.UE4.IO.Objects;

public enum EZenPackageVersion : uint
{
    Initial,
    DataResourceTable,
    ImportedPackageNames,
    ExportDependencies,
    InlineBulkDataSection, // UE6: bulk data lookup table and inline payloads follow the export data

    LatestPlusOne,
    Latest = LatestPlusOne - 1
}

public struct FZenPackageVersioningInfo
{
    public EZenPackageVersion ZenVersion;
    public FPackageFileVersion PackageVersion;
    public int LicenseeVersion;
    public FCustomVersionContainer CustomVersions;

    public FZenPackageVersioningInfo(FArchive Ar)
    {
        ZenVersion = Ar.Read<EZenPackageVersion>();
        PackageVersion = new FPackageFileVersion(Ar.Read<int>(), Ar.Read<int>());
        LicenseeVersion = Ar.Read<int>();
        CustomVersions = new FCustomVersionContainer(Ar);
    }
}

[StructLayout(LayoutKind.Sequential)]
public struct FZenPackageCellOffsets
{
    public int CellImportMapOffset;
    public int CellExportMapOffset;
}

[StructLayout(LayoutKind.Sequential)]
public readonly struct FCellExportMapEntry
{
    public const int Size = 40;

    public readonly ulong CookedSerialOffset;
    public readonly ulong CookedSerialLayoutSize;
    public readonly ulong CookedSerialSize;
    public readonly FMappedName CppClassInfo;
    public readonly ulong PublicExportHash;
}

public readonly struct FZenPackageSummary
{
    /// <summary>Size of the summary when the package has a UE6 offset table (HeaderSize, Name, PackageFlags)</summary>
    public const int OffsetTableSummarySize = 16;

    /// <summary>
    /// UE6 WITH_OFFSET_TABLE packages have a 16 byte summary directly followed by a "SPOT" offset table
    /// instead of the section offsets. Doesn't move the archive.
    /// </summary>
    public static bool HasOffsetTable(FArchive Ar)
    {
        var pos = Ar.Position;
        try
        {
            Ar.Position = OffsetTableSummarySize;
            return FPackageOffsetTable.IsPresent(Ar);
        }
        finally
        {
            Ar.Position = pos;
        }
    }

    public readonly uint bHasVersioningInfo;
    public readonly uint HeaderSize;
    public readonly FMappedName Name;
    public readonly EPackageFlags PackageFlags;
    public readonly uint CookedHeaderSize;
    public readonly int ImportedPublicExportHashesOffset;
    public readonly int ImportMapOffset;
    public readonly int ExportMapOffset;
    public readonly int ExportBundleEntriesOffset;
    public readonly int GraphDataOffset = 0;
    public readonly int DependencyBundleHeadersOffset = 0;
    public readonly int DependencyBundleEntriesOffset = 0;
    public readonly int ImportedPackageNamesOffset = 0;

    public FZenPackageSummary(FArchive Ar)
    {
        if (Ar.Game is GAME_UE5_EA_Legacy or GAME_TheMatrixAwakens)
        {
            // Pre-CL-17014898 / cf116088 Zen summary: no versioning info and no imported public export hashes.
            HeaderSize = Ar.Read<uint>();
            Name = Ar.Read<FMappedName>();
            PackageFlags = Ar.Read<EPackageFlags>();
            CookedHeaderSize = Ar.Read<uint>();
            ImportMapOffset = Ar.Read<int>();
            ExportMapOffset = Ar.Read<int>();
            ExportBundleEntriesOffset = Ar.Read<int>();
            GraphDataOffset = Ar.Read<int>();
            Ar.Position += sizeof(int); // reserved
            bHasVersioningInfo = 0;
            ImportedPublicExportHashesOffset = ImportMapOffset;
            return;
        }

        bHasVersioningInfo = Ar.Read<uint>();
        HeaderSize = Ar.Read<uint>();
        Name = Ar.Read<FMappedName>();
        PackageFlags = Ar.Read<EPackageFlags>();
        CookedHeaderSize = Ar.Read<uint>();
        ImportedPublicExportHashesOffset = Ar.Read<int>();
        ImportMapOffset = Ar.Read<int>();
        ExportMapOffset = Ar.Read<int>();
        ExportBundleEntriesOffset = Ar.Read<int>();

        if (Ar.Game >= GAME_UE5_3)
        {
            DependencyBundleHeadersOffset = Ar.Read<int>();
            DependencyBundleEntriesOffset = Ar.Read<int>();
            ImportedPackageNamesOffset = Ar.Read<int>();
        }
        else
        {
            GraphDataOffset = Ar.Read<int>();
        }
    }
}
