using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Objects.Core.Math;
using CUE4Parse.UE4.Objects.Engine;
using CUE4Parse.UE4.Readers;
using CUE4Parse.UE4.Versions;
using Newtonsoft.Json;

namespace CUE4Parse.UE4.Assets.Exports.SkeletalMesh;

public enum ESkinVertexColorChannel : byte
{
    Red = 0,
    Green = 1,
    Blue = 2,
    Alpha = 3,
    None = Alpha
}

[JsonConverter(typeof(FSkelMeshSectionConverter))]
public class FSkelMeshSection
{

    public short MaterialIndex;
    public int BaseIndex;
    public int NumTriangles;
    public bool bRecomputeTangent;
    public ESkinVertexColorChannel RecomputeTangentsVertexMaskChannel;
    public bool bCastShadow;
    public bool bVisibleInRayTracing;
    public bool bLegacyClothingSection;
    public short CorrespondClothSectionIndex;
    public uint BaseVertexIndex;
    public FSoftVertex[] SoftVertices;
    public FMeshToMeshVertData[][] ClothMappingDataLODs;
    public ushort[] BoneMap;
    public int NumVertices;
    public int MaxBoneInfluences;
    public bool bUse16BitBoneIndex;
    public short CorrespondClothAssetIndex;
    public FClothingSectionData ClothingData;
    public Dictionary<int, int[]> OverlappingVertices;
    public bool bDisabled;
    public int GenerateUpToLodIndex;
    public int OriginalDataSectionIndex;
    public int ChunkedParentSectionIndex;
    public int? CustomData;

    public bool HasClothData => ClothMappingDataLODs.Any(data => data.Length > 0);

    public FSkelMeshSection()
    {
        RecomputeTangentsVertexMaskChannel = ESkinVertexColorChannel.None;
        bCastShadow = true;
        bVisibleInRayTracing = true;
        CorrespondClothSectionIndex = -1;
        SoftVertices = [];
        ClothMappingDataLODs = [];
        BoneMap = [];
        MaxBoneInfluences = 4;
        OverlappingVertices = [];
        GenerateUpToLodIndex = -1;
        OriginalDataSectionIndex = -1;
        ChunkedParentSectionIndex = -1;
    }

    public FSkelMeshSection(FArchive Ar, bool IsFilterEditorOnly = false) : this()
    {
        var stripDataFlags = new FStripDataFlags(Ar);
        var skelMeshVer = FSkeletalMeshCustomVersion.Get(Ar);

        MaterialIndex = Ar.Read<short>();

        if (Ar.Ver < EUnrealEngineObjectUE3Version.DeprecatedOldLodformat)
        {
            BaseIndex = Ar.Read<short>();
            Ar.Position += sizeof(short) * 6;
            NumTriangles = Ar.Read<int>();
            if (Ar.Ver < EUnrealEngineObjectUE3Version.DeprecateSkelMeshArray)
            {
                Ar.SkipArray<short>();
            }
            return;
        }

        if (skelMeshVer < FSkeletalMeshCustomVersion.Type.CombineSectionWithChunk)
        {
            var dummyChunkIndex = Ar.Read<ushort>();
        }

        if (!stripDataFlags.IsAudioVisualDataStripped())
        {
            BaseIndex = Ar.Read<int>();
            NumTriangles = Ar.Ver >= EUnrealEngineObjectUE3Version.DWORD_SKELETAL_MESH_INDICES ? Ar.Read<int>() : Ar.Read<short>();
        }

        if (Ar.Ver >= EUnrealEngineObjectUE3Version.SKELETAL_MESH_SORTING_OPTIONS && skelMeshVer < FSkeletalMeshCustomVersion.Type.RemoveTriangleSorting)
        {
            var dummyTriangleSorting = Ar.Read<byte>(); // TEnumAsByte<ETriangleSortOption>
        }

        if (Ar.Game == GAME_BioshockInfinite)
        {
            Ar.Position += sizeof(byte);
        }

        if (Ar.Game == GAME_LifeIsStrange && Ar.LicenseeVer >= 17)
        {
            var bReadArray = Ar.ReadFlag();

            if (bReadArray) Ar.SkipArray<byte>();
        }

        if (Ar.Ver >= EUnrealEngineObjectUE4Version.APEX_CLOTH)
        {
            if (skelMeshVer < FSkeletalMeshCustomVersion.Type.DeprecateSectionDisabledFlag)
            {
                bLegacyClothingSection = Ar.ReadBoolean();
            }

            if (skelMeshVer < FSkeletalMeshCustomVersion.Type.RemoveDuplicatedClothingSections)
            {
                CorrespondClothSectionIndex = Ar.Read<short>();
            }
        }

        if (Ar.Ver >= EUnrealEngineObjectUE4Version.APEX_CLOTH_LOD && skelMeshVer < FSkeletalMeshCustomVersion.Type.RemoveEnableClothLOD)
        {
            var dummyEnableClothLOD = Ar.Read<byte>();
        }

        if (Ar.Game == GAME_DaysGone) return;

        if (FRecomputeTangentCustomVersion.Get(Ar) >= FRecomputeTangentCustomVersion.Type.RuntimeRecomputeTangent)
        {
            bRecomputeTangent = Ar.ReadBoolean();
        }

        RecomputeTangentsVertexMaskChannel = FRecomputeTangentCustomVersion.Get(Ar) >= FRecomputeTangentCustomVersion.Type.RecomputeTangentVertexColorMask ? Ar.Read<ESkinVertexColorChannel>() : ESkinVertexColorChannel.None;
        bCastShadow = FEditorObjectVersion.Get(Ar) < FEditorObjectVersion.Type.RefactorMeshEditorMaterials || Ar.ReadBoolean();
        bVisibleInRayTracing = FUE5MainStreamObjectVersion.Get(Ar) < FUE5MainStreamObjectVersion.Type.SkelMeshSectionVisibleInRayTracingFlagAdded || Ar.ReadBoolean();

        if (Ar.Game == GAME_TrainSimWorld2020) Ar.Position += 8;

        if (skelMeshVer >= FSkeletalMeshCustomVersion.Type.CombineSectionWithChunk)
        {
            if (!stripDataFlags.IsAudioVisualDataStripped())
            {
                BaseVertexIndex = Ar.Read<uint>();
            }

            if (!stripDataFlags.IsEditorDataStripped() && !IsFilterEditorOnly)
            {
                if (skelMeshVer < FSkeletalMeshCustomVersion.Type.CombineSoftAndRigidVerts)
                {
                    var legacyRigidVertices = Ar.ReadArray(() => new FRigidVertex(Ar));
                }

                SoftVertices = Ar.ReadArray(() => new FSoftVertex(Ar));
            }

            if (FAnimObjectVersion.Get(Ar) >= FAnimObjectVersion.Type.IncreaseBoneIndexLimitPerChunk)
            {
                bUse16BitBoneIndex = Ar.ReadBoolean();
            }

            BoneMap = Ar.ReadArray<ushort>();

            if (skelMeshVer >= FSkeletalMeshCustomVersion.Type.SaveNumVertices)
            {
                NumVertices = Ar.Read<int>();
            }

            if (skelMeshVer < FSkeletalMeshCustomVersion.Type.CombineSoftAndRigidVerts)
            {
                var dummyNumRigidVerts = Ar.Read<int>();
                var dummyNumSoftVerts = Ar.Read<int>();

                if (dummyNumRigidVerts + dummyNumSoftVerts != SoftVertices.Length)
                {
                    Log.Error("Legacy NumSoftVerts + NumRigidVerts != SoftVertices.Num()");
                }
            }

            MaxBoneInfluences = Ar.Read<int>();
            ClothMappingDataLODs = FUE5ReleaseStreamObjectVersion.Get(Ar) < FUE5ReleaseStreamObjectVersion.Type.AddClothMappingLODBias ? new[] { Ar.ReadArray(() => new FMeshToMeshVertData(Ar)) } : Ar.ReadArray(() => Ar.ReadArray(() => new FMeshToMeshVertData(Ar)));

            if (skelMeshVer < FSkeletalMeshCustomVersion.Type.RemoveDuplicatedClothingSections)
            {
                var dummyPhysicalMeshVertices = Ar.ReadArray(() => new FVector(Ar));
                var dummyPhysicalMeshNormals = Ar.ReadArray(() => new FVector(Ar));
            }

            CorrespondClothAssetIndex = Ar.Read<short>();

            if (skelMeshVer < FSkeletalMeshCustomVersion.Type.NewClothingSystemAdded)
            {
                var dummyClothAssetSubmeshIndex = Ar.Read<short>();
            }
            else
            {
                // UE4.16+
                ClothingData = Ar.Read<FClothingSectionData>();
            }

            if (Ar.Game is GAME_KingdomHearts3 or GAME_FinalFantasy7Remake)
            {
                var shouldReadArray = Ar.Read<int>();
                var arrayLength = Ar.Read<int>();
                if (shouldReadArray == 1)
                {
                    Ar.Position += Ar.Game == GAME_KingdomHearts3 ? arrayLength * 24 : arrayLength * 16;
                }
            }

            if (FOverlappingVerticesCustomVersion.Get(Ar) >= FOverlappingVerticesCustomVersion.Type.DetectOVerlappingVertices)
            {
                OverlappingVertices = Ar.ReadMap(Ar.Read<int>, Ar.ReadArray<int>);
            }

            if (FReleaseObjectVersion.Get(Ar) >= FReleaseObjectVersion.Type.AddSkeletalMeshSectionDisable)
            {
                bDisabled = Ar.ReadBoolean();
            }

            if (FSkeletalMeshCustomVersion.Get(Ar) >= FSkeletalMeshCustomVersion.Type.SectionIgnoreByReduceAdded)
            {
                GenerateUpToLodIndex = Ar.Read<int>();
            }
            else
            {
                GenerateUpToLodIndex = -1;
            }

            if (FEditorObjectVersion.Get(Ar) >= FEditorObjectVersion.Type.SkeletalMeshBuildRefactor)
            {
                OriginalDataSectionIndex = Ar.Read<int>();
                ChunkedParentSectionIndex = Ar.Read<int>();
            }
            else
            {
                OriginalDataSectionIndex = -1;
                ChunkedParentSectionIndex = -1;
            }

            if (Ar.Game is GAME_NewGundamBreaker) Ar.Position += 4;
        }
    }

    // Reference: FArchive& operator<<(FArchive& Ar, FSkelMeshRenderSection& S)
    public void SerializeRenderItem(FAssetArchive Ar)
    {
        var stripDataFlags = new FStripDataFlags(Ar);
        if (Ar.Game == GAME_Raven2) Ar.Position += 4;
        MaterialIndex = Ar.Read<short>();
        BaseIndex = Ar.Read<int>();
        NumTriangles = Ar.Read<int>();
        if (Ar.Game == GAME_Paragon) Ar.Position += 1; // bool
        bRecomputeTangent = Ar.ReadBoolean();
        RecomputeTangentsVertexMaskChannel = FRecomputeTangentCustomVersion.Get(Ar) >= FRecomputeTangentCustomVersion.Type.RecomputeTangentVertexColorMask ? Ar.Read<ESkinVertexColorChannel>() : ESkinVertexColorChannel.None;
        if (Ar.Game == GAME_WutheringWaves && Ar.NameMap?.Any(n => n.Name == "KuroRuntimeLODBias_PackedData2") == true)
        {
            Ar.Position += 4; // WuWa 3.6+: extra int32 field after RecomputeTangentsVertexMaskChannel
        }
        if (Ar.Game is GAME_DeltaForce or GAME_DeltaForceMobile) Ar.Position += 3;
        if (Ar.Game == GAME_BigRumbleBoxingCreedChampions) Ar.Position += 4;
        bCastShadow = FEditorObjectVersion.Get(Ar) < FEditorObjectVersion.Type.RefactorMeshEditorMaterials || Ar.ReadBoolean();
        if (Ar.Game is GAME_FinalFantasy7Rebirth or GAME_HogwartsLegacy or GAME_Snowbreak or GAME_ChasingKaleidoRIDER or GAME_NeedForSpeedMobile) Ar.Position += 4;
        bVisibleInRayTracing = FUE5MainStreamObjectVersion.Get(Ar) < FUE5MainStreamObjectVersion.Type.SkelMeshSectionVisibleInRayTracingFlagAdded || Ar.ReadBoolean();
        if (Ar.Game is GAME_MonsterHunterOutlanders) Ar.Position += 4;
        BaseVertexIndex = Ar.Read<uint>();
        ClothMappingDataLODs = FUE5ReleaseStreamObjectVersion.Get(Ar) < FUE5ReleaseStreamObjectVersion.Type.AddClothMappingLODBias ? [Ar.ReadArray(() => new FMeshToMeshVertData(Ar))] : Ar.ReadArray(() => Ar.ReadArray(() => new FMeshToMeshVertData(Ar)));
        if (Ar.Game is GAME_GearsofWarEDay) SkipGearsofWarCustomData(Ar);
        if (Ar.Game is GAME_TamasShadowveil) Ar.Position += 8;
        BoneMap = Ar.ReadArray<ushort>();
        NumVertices = Ar.Read<int>();

        if (FUE5MainStreamObjectVersion.Get(Ar) >= FUE5MainStreamObjectVersion.Type.SkeletalMeshUnifiedBoneMap)
        {
            const uint unifiedBoneMapBit = 1u << 31;
            var packedBits = Ar.Read<int>();

            MaxBoneInfluences = (int)(packedBits & ~unifiedBoneMapBit);
        }
        else
        {
            MaxBoneInfluences = Ar.Read<int>();
        }

        CorrespondClothAssetIndex = Ar.Read<short>();
        ClothingData = Ar.Read<FClothingSectionData>();

        if (Ar.Game == GAME_Paragon) return;

        if (Ar.Game < GAME_UE4_23 || !stripDataFlags.IsClassDataStripped(1)) // DuplicatedVertices, introduced in UE4.23
        {
            Ar.SkipFixedArray(4); // DupVertData
            Ar.SkipFixedArray(8); // DupVertIndexData
        }

        if (FReleaseObjectVersion.Get(Ar) >= FReleaseObjectVersion.Type.AddSkeletalMeshSectionDisable)
        {
            bDisabled = Ar.ReadBoolean();
        }

        if (Ar.Game is GAME_InfinityNikki) CustomData = Ar.Read<int>();
        if (Ar.Game is GAME_DeadIsland2)
        {
            Ar.SkipFixedArray(18);
            Ar.Position += 2;
        }

        Ar.Position += Ar.Game switch
        {
            GAME_OutlastTrials => 1,
            GAME_RogueCompany or GAME_BladeAndSoul or GAME_SYNCED or
                GAME_StarWarsHunters or GAME_NeedForSpeedMobile or GAME_ValorantSource => 4,
            GAME_FragPunk or GAME_InfinityNikki => 8,
            GAME_SuicideSquad => 11,
            GAME_MortalKombat1 => 12,
            GAME_Strinova => 18,
            GAME_FateTrigger => 19,
            GAME_LordOfMysteries => 32,
            _ => 0,
        };
    }

    private void SkipGearsofWarCustomData(FAssetArchive Ar)
    {
        var count = Ar.Read<int>();
        for (var i = 0; i < count; i++)
        {
            Ar.Position += 112;
            var count1 = Ar.Read<int>();
            for (var j = 0; j < count1; j++)
            {
                Ar.Position += 16;
                Ar.SkipFixedArray(3);
            }
            Ar.SkipMultipleFixedArrays([3, 3, 4, 4]);
            Ar.Position += 30;
        }

        Ar.Position += 4;
        count = Ar.Read<int>();
        for (var i = 0; i < count; i++)
        {
            Ar.Position += 160;
            Ar.SkipFixedArray(3);
            Ar.Position += 4;
        }
        Ar.SkipMultipleFixedArrays([3, 7]);
    }
}
