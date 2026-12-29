using CUE4Parse.UE4.AssetRegistry.Readers;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Objects.Core.Serialization;
using CUE4Parse.UE4.Objects.UObject;
using CUE4Parse.UE4.Versions;
using Newtonsoft.Json;

namespace CUE4Parse.UE4.AssetRegistry.Objects
{
    [JsonConverter(typeof(FAssetPackageDataConverter))]
    public class FAssetPackageData
    {
        public readonly FName PackageName;
        public readonly FGuid PackageGuid;
        public readonly FMD5Hash? CookedHash;
        public readonly FMD5Hash? SourceFileMD5;
        public readonly FName[] ImportedClasses = [];
        public readonly long DiskSize;
        public readonly FPackageFileVersion FileVersionUE;
        public readonly int FileVersionLicenseeUE = -1;
        public readonly FCustomVersionContainer? CustomVersions;
        public readonly uint Flags;
        public readonly FSHAHash PackageSavedHash;
        public readonly string? ExtensionText;

        public FAssetPackageData(FAssetRegistryArchive Ar)
        {
            PackageName = Ar.ReadFName();
            DiskSize = Ar.Read<long>();

            if (Ar.Header.Version < FAssetRegistryVersionType.PackageSavedHash)
            {
                PackageGuid = Ar.Read<FGuid>();
            }
            else
            {
                PackageSavedHash = new FSHAHash(Ar);
            }

            if (Ar.Header.Version < FAssetRegistryVersionType.RemovedMD5Hash)
            {
                SourceFileMD5 = new FMD5Hash(Ar);
            }
            else if (Ar.Header.Version >= FAssetRegistryVersionType.AddedCookedMD5Hash)
            {
                CookedHash = new FMD5Hash(Ar);
            }
            if (Ar.Header.Version >= FAssetRegistryVersionType.AddedChunkHashes)
            {
                // TMap<FIoChunkId, FIoHash> ChunkHashes;
                Ar.Position += Ar.Read<int>() * (12 + 20) + 4;
            }
            if (Ar.Header.Version >= FAssetRegistryVersionType.WorkspaceDomain)
            {
                if (Ar.Header.Version >= FAssetRegistryVersionType.PackageFileSummaryVersionChange)
                {
                    FileVersionUE = new FPackageFileVersion(Ar.Read<int>(), Ar.Read<int>());
                }
                else
                {
                    var ue4Version = Ar.Read<int>();
                    FileVersionUE = FPackageFileVersion.CreateUE4Version(ue4Version);
                }

                FileVersionLicenseeUE = Ar.Read<int>();
                Flags = Ar.Read<uint>();
                CustomVersions = new FCustomVersionContainer(Ar);
            }
            if (Ar.Header.Version >= FAssetRegistryVersionType.PackageImportedClasses)
            {
                ImportedClasses = Ar.ReadArray(Ar.ReadFName);
            }
            if (Ar.Header.Version >= FAssetRegistryVersionType.AssetPackageDataHasExtension)
            {
                ExtensionText = Ar.ReadFString();
            }
        }
    }
}
