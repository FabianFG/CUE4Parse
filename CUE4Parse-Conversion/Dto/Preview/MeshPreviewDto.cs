using CUE4Parse.UE4.Objects.UObject;
using CUE4Parse.UE4.Versions;
using CUE4Parse_Conversion.Dto.Meshes;
using CUE4Parse_Conversion.Options;

namespace CUE4Parse_Conversion.Dto.Preview;

// Slim DTO for previewing meshes without the full data of a MeshLodDto
public sealed partial class MeshPreviewDto
{
    public readonly MeshVertex[] Vertices = [];
    public readonly uint[] Indices = [];
    public readonly MeshSectionDto[] Sections = [];
    private readonly MeshMaterialDto[] _materials = [];
    private readonly float[]?[] _localUVDensities = [];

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
}
