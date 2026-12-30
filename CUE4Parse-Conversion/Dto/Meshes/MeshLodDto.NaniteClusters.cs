using CUE4Parse.UE4.Assets.Exports.Nanite;
using CUE4Parse.UE4.Objects.Core.Math;
using CUE4Parse.UE4.Objects.Meshes;
using CUE4Parse_Conversion.Options;

namespace CUE4Parse_Conversion.Dto.Meshes;

public partial class MeshLodDto<TVertex>
{
    internal static MeshLodDto<TNaniteVertex> FromNaniteClusters<TNaniteVertex>(MeshDto<TNaniteVertex> owner, ExportOptions options, FCluster[] clusters, int sectionCount, int numTexCoords, int numVertices) where TNaniteVertex : struct, IMeshVertex, INaniteVertex<TNaniteVertex>
    {
        var sections = new MeshSectionDto[sectionCount];
        for (var i = 0; i < sectionCount; i++)
        {
            sections[i] = new MeshSectionDto(i, 0, 0, true);
        }

        foreach (var cluster in clusters)
        {
            if (!cluster.ShouldUseMaterialTable())
            {
                sections[cluster.Material0Index].NumFaces += (int) cluster.Material0Length;
                sections[cluster.Material1Index].NumFaces += (int) cluster.Material1Length;
                sections[cluster.Material2Index].NumFaces += (int) (cluster.NumTris - (cluster.Material1Length + cluster.Material0Length));
            }
            else foreach (FMaterialRange range in cluster.MaterialRanges)
            {
                sections[range.MaterialIndex].NumFaces += (int) range.TriLength;
            }
        }

        var triBufferWriteOffsets = new int[sections.Length];
        for (int i = 1; i < sections.Length; i++)
        {
            sections[i].FirstIndex = triBufferWriteOffsets[i] = triBufferWriteOffsets[i - 1] + sections[i - 1].NumFaces * 3;
        }

        var indices = new uint[triBufferWriteOffsets[^1] + sections[^1].NumFaces * 3];
        var extraUvs = new FMeshUVFloat[Math.Max(0, numTexCoords - 1)][];
        var vertices = new TNaniteVertex[numVertices];
        var vertexColors = new FColor[vertices.Length];

        for (var i = 0; i < extraUvs.Length; i++)
        {
            extraUvs[i] = new FMeshUVFloat[vertices.Length];
        }

        var vertOffsetTracker = 0u;
        foreach (var cluster in clusters)
        {
            var globalVertOffset = vertOffsetTracker;
            vertOffsetTracker += cluster.NumVerts;

            for (var i = 0u; i < cluster.Vertices.Length; i++)
            {
                if (cluster.Vertices[i] is not { Attributes: { } attributes } vert) continue;

                var vertOffset = i + globalVertOffset;
                vertices[vertOffset] = TNaniteVertex.FromNanite(vert.Pos, attributes, cluster.bHasTangents);

                var extraUvCount = Math.Min(extraUvs.Length, attributes.UVs.Length - 1);
                for (var j = 0; j < extraUvCount; j++)
                {
                    extraUvs[j][vertOffset].U = attributes.UVs[j + 1].X;
                    extraUvs[j][vertOffset].V = attributes.UVs[j + 1].Y;
                }

                vertexColors[vertOffset] = attributes.Color;
            }

            if (!cluster.ShouldUseMaterialTable())
            {
                WriteIndices(cluster.Material0Index, 0, cluster.Material0Length);
                WriteIndices(cluster.Material1Index, cluster.Material0Length, cluster.Material1Length);
                WriteIndices(cluster.Material2Index, cluster.Material0Length + cluster.Material1Length, cluster.NumTris - (cluster.Material0Length + cluster.Material1Length));
            }
            else foreach (FMaterialRange range in cluster.MaterialRanges)
            {
                WriteIndices(range.MaterialIndex, range.TriStart, range.TriLength);
            }

            void WriteIndices(uint matIndex, uint triStart, uint triLength)
            {
                if (triLength <= 0) return;

                var writeAt = triBufferWriteOffsets[matIndex];
                triBufferWriteOffsets[matIndex] = writeAt + (int) triLength * 3;
                for (long t = 0; t < triLength; t++, writeAt += 3)
                {
                    indices[writeAt + 0] = cluster.TriIndices[triStart + t].X + globalVertOffset;
                    indices[writeAt + 1] = cluster.TriIndices[triStart + t].Y + globalVertOffset;
                    indices[writeAt + 2] = cluster.TriIndices[triStart + t].Z + globalVertOffset;
                }
            }
        }

        return new MeshLodDto<TNaniteVertex>(owner, options, uint.MaxValue, indices, vertices, sections, extraUvs, vertexColors, 1.0f, false);
    }
}
