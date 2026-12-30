using System;
using System.Collections.Generic;
using CUE4Parse_Conversion.Dto.Meshes;
using CUE4Parse_Conversion.Formats.Meshes;
using CUE4Parse.UE4.Assets.Exports.GeometryCollection;
using CUE4Parse.UE4.Assets.Exports.StaticMesh;
using CUE4Parse.UE4.Objects.UObject;

namespace CUE4Parse_Conversion.Exporters;

public sealed class StaticMeshExporter(UStaticMesh originalMesh) : MeshExporter<UStaticMesh>(originalMesh)
{
    protected override IEnumerable<FPackageIndex?> MaterialReferences => Mesh.StaticMaterials.Select(slot => slot.MaterialInterface);

    protected override IReadOnlyList<ExportFile> BuildFiles(UStaticMesh originalMesh, IMeshExportFormat format)
    {
        using var dto = new StaticMeshDto(originalMesh, Session.Options);
        if (dto.LODs.Count == 0)
        {
            throw new Exception("Static mesh has no LODs");
        }

        var materialPaths = EnqueueMaterials(dto.Materials);
        return format.BuildStaticMesh(ObjectName, ObjectPath, Session.Options, dto, materialPaths);
    }
}

public sealed class GeometryCollectionExporter(UGeometryCollection originalMesh) : MeshExporter<UGeometryCollection>(originalMesh)
{
    protected override IEnumerable<FPackageIndex?> MaterialReferences => Mesh.Materials;

    protected override IReadOnlyList<ExportFile> BuildFiles(UGeometryCollection originalMesh, IMeshExportFormat format)
    {
        using var dto = new StaticMeshDto(originalMesh, Session.Options);
        if (dto.LODs.Count == 0)
        {
            throw new Exception("Geometry collection mesh has no LODs");
        }

        var materialPaths = EnqueueMaterials(dto.Materials);
        return format.BuildStaticMesh(ObjectName, ObjectPath, Session.Options, dto, materialPaths);
    }
}
