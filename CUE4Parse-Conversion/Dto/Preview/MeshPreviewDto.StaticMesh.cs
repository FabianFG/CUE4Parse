using CUE4Parse.UE4.Assets.Exports.StaticMesh;
using CUE4Parse.UE4.Objects.Core.Math;
using CUE4Parse_Conversion.Dto.Meshes;
using CUE4Parse_Conversion.Options;

namespace CUE4Parse_Conversion.Dto.Preview;

public sealed partial class MeshPreviewDto
{
    public MeshPreviewDto(UStaticMesh mesh, float screenSize, ExportOptions options)
    {
        var renderData = mesh.RenderData;
        var lod = FindLod(renderData?.LODs, screenSize, i => i < renderData!.ScreenSize.Length ? renderData.ScreenSize[i] : 0, IsUsable);
        if (lod == null)
            return;

        var positions = lod.PositionVertexBuffer!.Verts;
        var attributes = lod.VertexBuffer!.UV;
        Vertices = new MeshVertex[positions.Length];
        for (var i = 0; i < Vertices.Length; i++)
        {
            var vertex = attributes[i];
            Vertices[i] = new MeshVertex(positions[i], (FVector4) vertex.Normal[2], FVector4.ZeroVector, vertex.UV[0]);
        }

        Indices = lod.IndexBuffer!.Buffer!;
        var materials = mesh.StaticMaterials;
        _materials = new MeshMaterialDto[materials.Length];
        _localUVDensities = new float[]?[materials.Length];
        for (var i = 0; i < materials.Length; i++)
        {
            _materials[i] = new MeshMaterialDto(materials[i]);
            _localUVDensities[i] = materials[i].UVChannelData is { bInitialized: true } uv ? uv.LocalUVDensities : null;
        }

        Sections = BuildSections(lod.Sections, mesh.Game, static section => new MeshSectionDto(section));
    }

    private static bool IsUsable(FStaticMeshLODResources lod) => !lod.SkipLod && lod.PositionVertexBuffer!.Verts.Length > 0 && lod.IndexBuffer!.Buffer!.Length >= 3;
}
