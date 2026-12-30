using CUE4Parse.UE4.Assets.Exports.Engine;
using CUE4Parse.UE4.Assets.Exports.SkeletalMesh;
using CUE4Parse.UE4.Objects.Core.Math;
using CUE4Parse_Conversion.Dto.Meshes;
using CUE4Parse_Conversion.Options;

namespace CUE4Parse_Conversion.Dto.Preview;

public sealed partial class MeshPreviewDto
{
    public MeshPreviewDto(USkinnedAsset mesh, float screenSize, ExportOptions options)
    {
        var lodInfo = mesh.LODInfo;
        var lod = FindLod(mesh.LODModels, screenSize, i => i < lodInfo.Length ? lodInfo[i].ScreenSize.Value : 0, IsUsable);
        if (lod == null)
            return;

        var gpuVertices = GetGPUSkinVertices(lod);
        if (gpuVertices.Length > 0)
        {
            Vertices = new MeshVertex[gpuVertices.Length];
            for (var i = 0; i < gpuVertices.Length; i++)
            {
                Vertices[i] = CreatePreviewVertex(gpuVertices[i]);
            }
        }
        else
        {
            var vertexCount = 0;
            foreach (var section in lod.Sections)
            {
                vertexCount += section.SoftVertices.Length;
            }

            var i = 0;
            Vertices = new MeshVertex[vertexCount];
            foreach (var section in lod.Sections)
            {
                foreach (var vertex in section.SoftVertices)
                {
                    Vertices[i++] = CreatePreviewVertex(vertex);
                }
            }
        }

        Indices = lod.Indices!.Buffer!;

        var materials = mesh.SkeletalMaterials;
        _materials = new MeshMaterialDto[materials.Length];
        _localUVDensities = new float[]?[materials.Length];
        for (var i = 0; i < materials.Length; i++)
        {
            _materials[i] = new MeshMaterialDto(materials[i]);
            _localUVDensities[i] = materials[i].UVChannelData is { bInitialized: true } uv ? uv.LocalUVDensities : null;
        }

        Sections = BuildSections(lod.Sections, mesh.Game, static section => new MeshSectionDto(section));
    }

    private static MeshVertex CreatePreviewVertex(FSkelMeshVertexBase vertex) => new(vertex.Pos, (FVector4) vertex.Normal[2], FVector4.ZeroVector, vertex.UVs[0]);

    private static FSkelMeshVertexBase[] GetGPUSkinVertices(FStaticLODModel lod) => lod.VertexBufferGPUSkin switch
    {
        { bUseFullPrecisionUVs: true } buffer => buffer.VertsFloat,
        { } buffer => buffer.VertsHalf,
        _ => []
    };

    private static bool IsUsable(FStaticLODModel lod)
    {
        if (lod.Indices?.Buffer is not { Length: >= 3 })
            return false;
        if (GetGPUSkinVertices(lod).Length > 0)
            return true;

        foreach (var section in lod.Sections)
        {
            if (section.SoftVertices.Length > 0)
                return true;
        }

        return false;
    }
}
