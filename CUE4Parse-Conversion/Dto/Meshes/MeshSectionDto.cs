using CUE4Parse.UE4.Assets.Exports.SkeletalMesh;
using CUE4Parse.UE4.Assets.Exports.StaticMesh;
using CUE4Parse.UE4.Objects.Chaos.GeometryCollection;

namespace CUE4Parse_Conversion.Dto.Meshes;

public struct MeshSectionDto(int index, int firstIndex, int numFaces, bool castShadow)
{
    public readonly int MaterialIndex = index;
    public readonly bool CastShadow = castShadow;
    public readonly bool IsDisabled;
    public readonly bool EnableCollision = true;
    public int FirstIndex = firstIndex;
    public int NumFaces = numFaces;

    public readonly bool IsValid => MaterialIndex > -1;

    public MeshSectionDto(int index, MeshSectionDto section) : this(index, section.FirstIndex, section.NumFaces, section.CastShadow)
    {
        IsDisabled = section.IsDisabled;
        EnableCollision = section.EnableCollision;
    }

    public MeshSectionDto(FStaticMeshSection section) : this(section.MaterialIndex, section.FirstIndex, section.NumTriangles, section.bCastShadow)
    {
        EnableCollision = section.bEnableCollision;
    }

    public MeshSectionDto(FSkelMeshSection section) : this(section.MaterialIndex, section.BaseIndex, section.NumTriangles, section.bCastShadow)
    {
        IsDisabled = section.bDisabled;
    }

    public MeshSectionDto(FGeometryCollectionMeshElement section) : this(section.MaterialIndex, (int)section.TriangleStart * 3, (int)section.TriangleCount, true)
    {

    }

    public MeshSectionDto(FGeometryCollectionSection section) : this(section.MaterialID, section.FirstIndex, section.NumTriangles, true)
    {

    }
}
