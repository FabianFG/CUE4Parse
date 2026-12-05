using System.Runtime.InteropServices;
using CUE4Parse.UE4.Exceptions;
using CUE4Parse.UE4.Objects.UObject;
using CUE4Parse.UE4.Readers;
using CUE4Parse.UE4.Versions;

namespace CUE4Parse.UE4.IO.Objects
{
    [StructLayout(LayoutKind.Sequential)]
    public readonly struct FIoContainerHeaderLocalizedPackage
    {
        public readonly FPackageId SourcePackageId;
        public readonly FMappedName SourcePackageName;
    }

    [StructLayout(LayoutKind.Sequential)]
    public readonly struct FIoContainerHeaderPackageRedirect
    {
        public readonly FPackageId SourcePackageId;
        public readonly FPackageId TargetPackageId;
        public readonly FMappedName SourcePackageName;
    }

    public readonly struct FIoContainerHeaderSoftPackageReferences
    {
        public readonly FPackageId[] PackageIds;
        public readonly byte[] PackageIndices;
        public readonly bool bContainsSoftPackageReferences;

        public FIoContainerHeaderSoftPackageReferences(FArchive Ar)
        {
            bContainsSoftPackageReferences = Ar.ReadBoolean();
            if (bContainsSoftPackageReferences)
            {
                PackageIds = Ar.ReadArray<FPackageId>();
                PackageIndices = Ar.ReadArray<byte>();
            }
            else
            {
                PackageIds = [];
                PackageIndices = [];
            }
        }
    }

    public enum EIoContainerHeaderVersion // : uint
    {
        EarlyAccess = -2, // UE5 Early Access Zen container header
        BeforeVersionWasAdded = -1, // Custom constant to indicate pre-UE5 data
        Initial = 0,
        LocalizedPackages = 1,
        OptionalSegmentPackages = 2,
        NoExportInfo = 3,
        SoftPackageReferences = 4,
        SoftPackageReferencesOffset  = 5,
        Unknown6 = 6, // not seen in shipped data; layout unknown, read like 5
        PackageCountAndStoreSizeFirst = 7, // Fortnite 44.00 (UE6): u32 package count + u32 store-entries size, THEN the ids and entries

        LatestPlusOne,
        Latest = LatestPlusOne - 1
    }

    public class FIoContainerHeader
    {
        private const int Signature = 0x496f436e;
        public readonly EIoContainerHeaderVersion Version;
        public readonly FIoContainerId ContainerId;

        public FPackageId[] PackageIds;
        public FFilePackageStoreEntry[] StoreEntries;
        public FFilePackageStoreEntry[] OptionalSegmentStoreEntries;
        public FPackageId[] OptionalSegmentPackageIds;

        public FNameEntrySerialized[]? ContainerNameMap; // RedirectsNameMap
        public FIoContainerHeaderLocalizedPackage[]? LocalizedPackages;
        public FIoContainerHeaderPackageRedirect[] PackageRedirects;
        public FIoContainerHeaderSerialInfo SoftPackageReferencesSerialInfo;
        public FIoContainerHeaderSoftPackageReferences SoftPackageReferences;

        public FIoContainerHeader(FArchive Ar)
        {
            Version = Ar.Game >= GAME_UE5_0 ? Ar.Game is GAME_UE5_EA_Legacy or GAME_TheMatrixAwakens ? EIoContainerHeaderVersion.EarlyAccess : EIoContainerHeaderVersion.Initial : EIoContainerHeaderVersion.BeforeVersionWasAdded;
            if (Version == EIoContainerHeaderVersion.Initial)
            {
                var signature = Ar.Read<uint>();
                if (signature != Signature)
                {
                    throw new ParserException(Ar, $"Invalid container header signature: 0x{signature:X8} != 0x{Signature:X8}");
                }

                Version = Ar.Read<EIoContainerHeaderVersion>();
            }

            ContainerId = Ar.Read<FIoContainerId>();
            var packageCount = Version < EIoContainerHeaderVersion.OptionalSegmentPackages ? Ar.Read<uint>() : 0;
            if (Version == EIoContainerHeaderVersion.BeforeVersionWasAdded)
            {
                var namesSize = Ar.Read<int>();
                var namesPos = Ar.Position;
                var nameHashesSize = Ar.Read<int>();
                var continuePos = Ar.Position + nameHashesSize;
                if (namesSize > 0 && nameHashesSize > 0)
                {
                    Ar.Position = namesPos;
                    ContainerNameMap = FNameEntrySerialized.LoadNameBatch(Ar, nameHashesSize / sizeof(ulong) - 1);
                }
                Ar.Position = continuePos;
            }

            ReadPackageIdsAndEntries(Ar, out PackageIds, out StoreEntries);

            if (Version >= EIoContainerHeaderVersion.OptionalSegmentPackages)
            {
                ReadPackageIdsAndEntries(Ar, out OptionalSegmentPackageIds, out OptionalSegmentStoreEntries);
            }
            ReadTail(Ar);
        }

        private void ReadTail(FArchive Ar)
        {
            if (Version >= EIoContainerHeaderVersion.Initial)
            {
                ContainerNameMap = FNameEntrySerialized.LoadNameBatch(Ar);
            }
            if (Version >= EIoContainerHeaderVersion.PackageCountAndStoreSizeFirst)
            {
                // v7 (Fortnite 44.00) changed the localized-package / redirect tail (4-byte aligned, a
                // 20-byte prefix, then 16-byte {FPackageId, FMappedName} records) and it isn't fully
                // decoded yet. Nothing in CUE4Parse reads these fields (package loading only needs the
                // ids + store entries above), so leave them empty instead of misreading them.
                LocalizedPackages = [];
                PackageRedirects = [];
                return;
            }
            if (Version >= EIoContainerHeaderVersion.LocalizedPackages)
            {
                LocalizedPackages = Ar.ReadArray<FIoContainerHeaderLocalizedPackage>();
            }
            PackageRedirects = Ar.ReadArray<FIoContainerHeaderPackageRedirect>();
            if (Version == EIoContainerHeaderVersion.SoftPackageReferences)
            {
                SoftPackageReferences = new FIoContainerHeaderSoftPackageReferences(Ar);
            }
            else if (Version >= EIoContainerHeaderVersion.SoftPackageReferencesOffset)
            {
                SoftPackageReferencesSerialInfo = new FIoContainerHeaderSerialInfo(Ar);
            }
        }

        private void ReadPackageIdsAndEntries(FArchive Ar, out FPackageId[] packageIds, out FFilePackageStoreEntry[] storeEntries)
        {
            if (Version >= EIoContainerHeaderVersion.PackageCountAndStoreSizeFirst)
            {
                // reverse-engineered from Fortnite 44.00: the count and size moved ahead of the ids
                var count = Ar.Read<int>();
                var size = Ar.Read<int>();
                packageIds = Ar.ReadArray<FPackageId>(count);
                var end = Ar.Position + size;
                storeEntries = Ar.ReadArray(count, () => new FFilePackageStoreEntry(Ar, Version));
                Ar.Position = end;
                return;
            }

            packageIds = Ar.ReadArray<FPackageId>();
            var storeEntriesSize = Ar.Read<int>();
            var storeEntriesEnd = Ar.Position + storeEntriesSize;
            storeEntries = Ar.ReadArray(packageIds.Length, () => new FFilePackageStoreEntry(Ar, Version));
            Ar.Position = storeEntriesEnd;
        }
    }
}
