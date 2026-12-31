using CUE4Parse.UE4.Assets.Exports.Engine;
using CUE4Parse.UE4.Assets.Exports.Rig;
using CUE4Parse_Conversion.Dto.Meshes;
using CUE4Parse_Conversion.Formats.Meshes;
using CUE4Parse.UE4.Objects.UObject;

namespace CUE4Parse_Conversion.Exporters;

public sealed class SkinnedAssetExporter(USkinnedAsset originalMesh) : MeshExporter<USkinnedAsset>(originalMesh)
{
    protected override IEnumerable<FPackageIndex?> MaterialReferences => Mesh.SkeletalMaterials.Select(slot => slot.MaterialInterface);

    protected override IReadOnlyList<ExportFile> BuildFiles(USkinnedAsset originalMesh, IMeshExportFormat format)
    {
        using var dto = new SkeletalMeshDto(originalMesh, Session.Options);
        if (dto.LODs.Count == 0)
        {
            throw new Exception("Skeletal mesh has no LODs");
        }

        if (dto.AssetUserData is { Length: > 0 } aud)
        {
            foreach (var data in aud)
            {
                if (data?.TryLoad<UDNAAsset>(out var dna) == true)
                {
                    Session.Add(new DnaExporter(dna));
                }
            }
        }

        var materialPaths = EnqueueMaterials(dto.Materials);
        return format.BuildSkeletalMesh(ObjectName, ObjectPath, Session.Options, dto, materialPaths);
    }
}
