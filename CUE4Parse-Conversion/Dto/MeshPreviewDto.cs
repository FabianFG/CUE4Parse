using CUE4Parse.UE4.Assets.Exports.Engine;
using CUE4Parse.UE4.Assets.Exports.SkeletalMesh;
using CUE4Parse.UE4.Assets.Exports.StaticMesh;
using CUE4Parse.UE4.Objects.Core.Math;
using CUE4Parse.UE4.Objects.UObject;
using CUE4Parse.UE4.Versions;
using CUE4Parse_Conversion.Options;

namespace CUE4Parse_Conversion.Dto;

// Slim DTO for previewing meshes without the full data of a MeshLodDto
public sealed class MeshPreviewDto
{
    public readonly MeshVertex[] Vertices = [];
    public readonly uint[] Indices = [];
    public readonly MeshSectionDto[] Sections = [];
    private readonly MeshMaterialDto[] _materials = [];
    private readonly float[]?[] _localUVDensities = [];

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

    public MeshPreviewDto(USkinnedAsset mesh, float screenSize, ExportOptions options)
    {
        var lodInfo = mesh.LODInfo;
        var lod = FindLod(mesh.LODModels, screenSize, i => lodInfo != null && i < lodInfo.Length ? lodInfo[i].ScreenSize.Value : 0, IsUsable);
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

    public MeshPreviewDto(MeshLodDto<MeshVertex> lod)
    {
        if (lod.IsNanite)
            return;

        Vertices = lod.Vertices;
        Indices = lod.Indices;
        Sections = lod.Sections;
        _materials = [.. lod.Owner.Materials];
    }

    public FPackageIndex? GetMaterial(MeshSectionDto section) => (uint) section.MaterialIndex < _materials.Length ? _materials[section.MaterialIndex].Material : null;
    public float[]? GetLocalUVDensities(MeshSectionDto section) => (uint) section.MaterialIndex < _localUVDensities.Length ? _localUVDensities[section.MaterialIndex] : null;

    private static MeshVertex CreatePreviewVertex(FSkelMeshVertexBase vertex) => new(vertex.Pos, (FVector4) vertex.Normal[2], FVector4.ZeroVector, vertex.UVs[0]);

    private MeshSectionDto[] BuildSections<TSection>(TSection[] source, EGame? game, Func<TSection, MeshSectionDto> createSection)
    {
        if (source.Length == 0)
            return [];

        var count = 0;
        var rules = new MeshExportRules(game, _materials);
        var lastMaterialIndex = _materials.Length - 1;
        var sections = new MeshSectionDto[source.Length];
        foreach (var item in source)
        {
            var section = createSection(item);
            if (lastMaterialIndex >= 0 && (uint) section.MaterialIndex > (uint) lastMaterialIndex)
                section = new MeshSectionDto(Math.Clamp(section.MaterialIndex, 0, lastMaterialIndex), section);
            if (rules.ShouldExportSection(section, false)) // Don't include disabled sections in preview
                sections[count++] = section;
        }

        return count == sections.Length ? sections : sections.AsSpan(0, count).ToArray();
    }

    private static FSkelMeshVertexBase[] GetGPUSkinVertices(FStaticLODModel lod) => lod.VertexBufferGPUSkin switch
    {
        { bUseFullPrecisionUVs: true } buffer => buffer.VertsFloat,
        { } buffer => buffer.VertsHalf,
        _ => []
    };

    private static TLod? FindLod<TLod>(TLod[]? lods, float screenSize, Func<int, float> screenSizeOf, Predicate<TLod> isUsable) where TLod : class
    {
        if (lods == null)
            return null;

        for (var i = lods.Length - 1; i > 0; i--)
        {
            if (screenSizeOf(i) > screenSize && isUsable(lods[i]))
                return lods[i];
        }

        return Array.Find(lods, isUsable);
    }

    private static bool IsUsable(FStaticMeshLODResources lod) => !lod.SkipLod && lod.PositionVertexBuffer!.Verts.Length > 0 && lod.IndexBuffer!.Buffer!.Length >= 3;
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
