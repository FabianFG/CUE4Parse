using CUE4Parse.UE4.Assets.Objects;
using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Objects.Meshes;
using CUE4Parse.UE4.Versions;

namespace CUE4Parse.UE4.Assets.Exports.StaticMesh;

public class FStaticMeshRayTracingProxyLOD
{
    public bool bBuffersInlined = false;

    public bool bOwnsBuffers;
    public bool bOwnsRayTracingGeometry;

    public FStaticMeshSection[] Sections;
    public FPositionVertexBuffer PositionVertexBuffer;
    public FStaticMeshVertexBuffer VertexBuffer;
    public FColorVertexBuffer ColorVertexBuffer;
    public FRawStaticIndexBuffer IndexBuffer;

    public FByteBulkData StreamableData;

    public FStaticMeshRayTracingProxyLOD(FAssetArchive Ar)
    {
        bOwnsBuffers = Ar.ReadBoolean();

        if (bOwnsBuffers)
        {
            Sections = Ar.ReadArray(() => new FStaticMeshSection(Ar));
        }

        // UE6: the legacy UBOOL became a flags dword (bit0 = owns geometry, bit1 = opacity micromap array, bit2 = opacity micromap index buffer)
        var rayTracingFlags = Ar.Read<uint>();
        bOwnsRayTracingGeometry = (rayTracingFlags & 1u) != 0;
        if (bOwnsRayTracingGeometry && (rayTracingFlags & 6u) != 0)
        {
            Ar.SkipFixedArray(8); // SectionOpacityMicromapLinks (IndexBufferOffset, BaseLocation)
            if ((rayTracingFlags & 2u) != 0)
            {
                Ar.SkipBulkArrayData(); // FOpacityMicromapArray::Data
                Ar.SkipFixedArray(10); // FOpacityMicromapArray::Entries (ByteOffset, SubdivisionLevel, bTwoState)
            }
            if ((rayTracingFlags & 4u) != 0)
                _ = new FRawStaticIndexBuffer(Ar); // OpacityMicromapIndexBuffer
        }

        if (Ar.Game >= GAME_UE5_6)
            bBuffersInlined = Ar.ReadBoolean(); // always false ???

        if (bBuffersInlined)
        {
            SerializeBuffers(Ar);
        }
        else
        {
            StreamableData = new FByteBulkData(Ar);
        }

        if (Ar.Game >= GAME_UE5_6)
            SerializeMetaData(Ar);
    }

    private void SerializeBuffers(FAssetArchive Ar)
    {
        if (bOwnsBuffers)
        {
            PositionVertexBuffer = new FPositionVertexBuffer(Ar);
            VertexBuffer = new FStaticMeshVertexBuffer(Ar);
            ColorVertexBuffer = new FColorVertexBuffer(Ar);
            IndexBuffer = new FRawStaticIndexBuffer(Ar);
        }

        // In UE 5.6 this was moved into its own function "SerializeRayTracingGeometry"
        if (bOwnsRayTracingGeometry)
            Ar.SkipBulkArrayData();
    }

    private void SerializeMetaData(FAssetArchive Ar)
    {
        if (bOwnsBuffers)
        {
            Ar.Position += sizeof(uint); // BuffersSize
            Ar.Position += 2 * sizeof(uint); // PositionVertexBuffer
            Ar.Position += 2 * sizeof(uint) + 2 * sizeof(int); // StaticMeshVertexBuffer
            Ar.Position += 2 * sizeof(uint); // ColorVertexBuffer
            Ar.Position += 2 * sizeof(int); // IndexBuffer
        }

        if (bOwnsRayTracingGeometry)
        {
            Ar.Position += 2 * sizeof(uint); // OfflineBVHOffset + OfflineBVHSize
            _ = Ar.ReadArray<int>(6); // RawDataHeader
        }
    }
}
