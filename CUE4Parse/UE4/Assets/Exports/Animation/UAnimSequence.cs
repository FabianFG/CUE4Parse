using System.Diagnostics;
using System.Runtime.CompilerServices;
using CUE4Parse.UE4.Assets.Exports.Animation.ACL;
using CUE4Parse.UE4.Assets.Objects;
using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Objects.Core.Math;
using CUE4Parse.UE4.Objects.Engine;
using CUE4Parse.UE4.Objects.Engine.Animation;
using CUE4Parse.UE4.Objects.UObject;
using CUE4Parse.UE4.Readers;
using CUE4Parse.UE4.Versions;
using CUE4Parse.Utils;
using Newtonsoft.Json;
using static CUE4Parse.UE4.Assets.Exports.Animation.AnimationCompressionFormat;

namespace CUE4Parse.UE4.Assets.Exports.Animation
{
    public class UAnimSequence : UAnimSequenceBase
    {

        public int NumFrames;
        public FTrackToSkeletonMap[]? TrackToSkeletonMapTable; // used for raw data
        public FRawAnimSequenceTrack[] RawAnimationData;
        public ResolvedObject? BoneCompressionSettings; // UAnimBoneCompressionSettings
        public ResolvedObject? CurveCompressionSettings; // UAnimCurveCompressionSettings

        #region FCompressedAnimSequence CompressedData
        public FTrackToSkeletonMap[] CompressedTrackToSkeletonMapTable = []; // used for compressed data, missing before 4.12
        public FSmartName[]? CompressedCurveNames;
        //public byte[] CompressedByteStream; The actual data will be in CompressedDataStructure, no need to store as field
        public string? BoneCodecDDCHandle;
        public string? CurveCodecPath;
        public byte[]? CompressedCurveByteStream;
        public FRawCurveTracks? CompressedCurveData; // disappeared in 4.23
        public ICompressedAnimData? CompressedDataStructure;
        public int CompressedRawDataSize;
        #endregion

        public EAdditiveAnimationType AdditiveAnimType;
        public EAdditiveBasePoseType RefPoseType;
        public ResolvedObject? RefPoseSeq;
        public int RefFrameIndex;
        public FName RetargetSource;
        public FTransform[]? RetargetSourceAssetReferencePose;
        public EAnimInterpolationType Interpolation;
        public bool bEnableRootMotion { get; private set; } = false;
        public ERootMotionRootLock RootMotionRootLock { get; private set; } = ERootMotionRootLock.RefPose;
        public bool bForceRootLock { get; private set; } = false;

        public override void Deserialize(FAssetArchive Ar, long validPos)
        {
            base.Deserialize(Ar, validPos);
            if (Ar.Game == GAME_WorldofJadeDynasty) Ar.Position += 28;
            NumFrames = GetOrDefault(nameof(NumFrames), NumFrames);
            BoneCompressionSettings = GetOrDefault<ResolvedObject>(nameof(BoneCompressionSettings));
            CurveCompressionSettings = GetOrDefault<ResolvedObject>(nameof(CurveCompressionSettings));
            AdditiveAnimType = GetOrDefault<EAdditiveAnimationType>(nameof(AdditiveAnimType));
            RefPoseType = GetOrDefault<EAdditiveBasePoseType>(nameof(RefPoseType));
            RefPoseSeq = GetOrDefault<ResolvedObject>(nameof(RefPoseSeq));
            RefFrameIndex = GetOrDefault(nameof(RefFrameIndex), 0);
            RetargetSource = GetOrDefault<FName>(nameof(RetargetSource));
            RetargetSourceAssetReferencePose = GetOrDefault<FTransform[]>(nameof(RetargetSourceAssetReferencePose));
            Interpolation = GetOrDefault<EAnimInterpolationType>(nameof(Interpolation));
            bEnableRootMotion = GetOrDefault(nameof(bEnableRootMotion), bEnableRootMotion);
            RootMotionRootLock = GetOrDefault(nameof(RootMotionRootLock), RootMotionRootLock);
            bForceRootLock = GetOrDefault(nameof(bForceRootLock), bForceRootLock);

            if (BoneCompressionSettings == null && Ar.Game == GAME_RogueCompany)
            {
                BoneCompressionSettings = new ResolvedLoadedObject(Owner!.Provider!.LoadPackageObject("/Game/Animation/KSAnimBoneCompressionSettings.KSAnimBoneCompressionSettings"));
            }

            if (CurveCompressionSettings == null && Ar.Game == GAME_DeltaForceMobile && Owner!.Provider!.TryLoadPackageObject("/Engine/Animation/DefaultAnimCurveCompressionSettings.DefaultAnimCurveCompressionSettings", out var curveSettings))
            {
                CurveCompressionSettings = new ResolvedLoadedObject(curveSettings);
            }

            if (Ar.Game is GAME_SuicideSquad) return; // custom format
            if (Ar.Game == GAME_DaysGone)
            {
                var rawcurvedata = GetOrDefault<FStructFallback>("RawCurveData");
                if (rawcurvedata is not null && rawcurvedata.TryGet("FloatCurves", out FStructFallback[] array, []))
                {
                    Ar.Position += array.Length * sizeof(short);
                }
            }

            var stripFlags = new FStripDataFlags(Ar);
            if (!stripFlags.IsEditorDataStripped())
            {
                if (Ar.Ver > EUnrealEngineObjectUE3Version.NATIVE_RAWANIMDATA_SERIALIZATION)
                {
                    RawAnimationData = Ar.ReadArray(() => new FRawAnimSequenceTrack(Ar));
                }
                if (Ar.Ver >= EUnrealEngineObjectUE4Version.ANIMATION_ADD_TRACKCURVES)
                {
                    if (FUE5MainStreamObjectVersion.Get(Ar) < FUE5MainStreamObjectVersion.Type.RemovingSourceAnimationData)
                    {
                        var sourceRawAnimationData = Ar.ReadArray(() => new FRawAnimSequenceTrack(Ar));
                        if (sourceRawAnimationData.Length > 0)
                        {
                            // Set RawAnimationData to Source
                            RawAnimationData = sourceRawAnimationData;
                        }
                    }
                }
            }

            if (FFrameworkObjectVersion.Get(Ar) < FFrameworkObjectVersion.Type.MoveCompressedAnimDataToTheDDC)
            {
                var compressedData = new FUECompressedAnimData();
                CompressedDataStructure = compressedData;

                // Part of data were serialized as properties
                compressedData.CompressedByteStream = Ar.ReadBytes(Ar.Read<int>());
                if (Ar.Game == GAME_SeaOfThieves && compressedData.CompressedByteStream.Length == 1 && Ar.Length - Ar.Position > 0)
                {
                    // Sea of Thieves has extra int32 == 1 before the CompressedByteStream
                    Ar.Position -= 1;
                    compressedData.CompressedByteStream = Ar.ReadBytes(Ar.Read<int>());
                }

                // Fix layout of "byte swapped" data (workaround for UE4 bug)
                if (compressedData is { KeyEncodingFormat: AnimationKeyFormat.AKF_PerTrackCompression, CompressedScaleOffsets.OffsetData.Length: > 0 })
                {
                    compressedData.CompressedByteStream = TransferPerTrackData(compressedData);
                }
            }
            else
            {
                // UE4.12+
                var bSerializeCompressedData = Ar.ReadBoolean();
                if (Ar.Game == GAME_GameForPeace && GetOrDefault<bool>("bUseStreamable")) Ar.Position += 24;
                if (bSerializeCompressedData)
                {
                    if (Ar.Game < GAME_UE4_23)
                        SerializeCompressedData(Ar);
                    else if (Ar.Game < GAME_UE4_25 && Ar.Game != GAME_AssaultFireFuture)
                        SerializeCompressedData2(Ar);
                    else
                        SerializeCompressedData3(Ar);

                    if (FFortniteMainBranchObjectVersion.Get(Ar) < FFortniteMainBranchObjectVersion.Type.AnimSequenceRawDataOnlyFlagRemoval)
                        Ar.Position += 4;
                }
            }

            if (CompressedCurveData == null && CompressedCurveByteStream is { Length: > 0 } && CompressedCurveNames is { Length: > 0 })
            {
                // To-Do: Uncomment once we support older ACL
                //if (Ar.Game is GAME_DeadIsland2 && CurveCompressionSettings == null)
                //{
                //    CurveCompressionSettings = new ResolvedLoadedObject(Owner!.Provider!.LoadPackageObject("/Game/DSCore/Animation/DA_AnimCurveCompressionSettings.DA_AnimCurveCompressionSettings"));
                //}

                if (!string.IsNullOrEmpty(CurveCodecPath) && CurveCompressionSettings?.Load<UAnimCurveCompressionSettings>()?.GetCodec(CurveCodecPath) is { } codec)
                {
                    CompressedCurveData = new FRawCurveTracks(codec.ConvertCurves(CompressedCurveNames, CompressedCurveByteStream));
                }
                else
                {
                    Log.Warning("Unknown curve compression codec {0}", CurveCodecPath);
                }
            }
        }

        protected internal override void WriteJson(JsonWriter writer, JsonSerializer serializer)
        {
            base.WriteJson(writer, serializer);

            // Follow field order of FCompressedAnimSequence CompressedData

            if (CompressedTrackToSkeletonMapTable is { Length: > 0 })
            {
                writer.WritePropertyName("CompressedTrackToSkeletonMapTable");
                writer.WriteStartArray();
                foreach (var trackToSkeletonMap in CompressedTrackToSkeletonMapTable)
                {
                    writer.WriteValue(trackToSkeletonMap.BoneTreeIndex);
                }
                writer.WriteEndArray();
            }

            if (CompressedCurveNames is { Length: > 0 })
            {
                writer.WritePropertyName("CompressedCurveNames");
                serializer.Serialize(writer, CompressedCurveNames);
            }

            /*if (CompressedByteStream is { Length: > 0 })
            {
                writer.WritePropertyName("CompressedByteStream");
                writer.WriteValue(CompressedByteStream);
            }*/

            /*if (CompressedCurveByteStream is { Length: > 0 })
            {
                writer.WritePropertyName("CompressedCurveByteStream");
                writer.WriteValue(CompressedCurveByteStream);
            }*/

            if (CompressedCurveData != null)
            {
                writer.WritePropertyName("CompressedCurveData");
                serializer.Serialize(writer, CompressedCurveData);
            }

            if (CompressedDataStructure != null)
            {
                writer.WritePropertyName("CompressedDataStructure");
                serializer.Serialize(writer, CompressedDataStructure);
            }

            if (CompressedRawDataSize > 0)
            {
                writer.WritePropertyName("CompressedRawDataSize");
                writer.WriteValue(CompressedRawDataSize);
            }
        }

        private void SerializeCompressedData(FAssetArchive Ar)
        {
            var compressedData = new FUECompressedAnimData();
            CompressedDataStructure = compressedData;

            // These fields were serialized as properties in pre-UE4.12 engine version
            compressedData.KeyEncodingFormat = Ar.Read<AnimationKeyFormat>();
            compressedData.TranslationCompressionFormat = Ar.Read<AnimationCompressionFormat>();
            compressedData.RotationCompressionFormat = Ar.Read<AnimationCompressionFormat>();
            compressedData.ScaleCompressionFormat = Ar.Read<AnimationCompressionFormat>();

            compressedData.CompressedTrackOffsets = Ar.ReadArray<int>();
            compressedData.CompressedScaleOffsets = new FCompressedOffsetData(Ar);

            if (Ar.Game >= GAME_UE4_21)
            {
                // UE4.21+ - added compressed segments; disappeared in 4.23
                var compressedSegments = Ar.ReadArray<FCompressedSegment>();
                if (compressedSegments.Length > 0)
                {
                    Log.Information("animation has CompressedSegments!");
                }
            }

            CompressedTrackToSkeletonMapTable = Ar.ReadArray<FTrackToSkeletonMap>();

            if (Ar.Game < GAME_UE4_22)
            {
                CompressedCurveData = new FRawCurveTracks(new FStructFallback(Ar, "RawCurveTracks"));
            }
            else
            {
                CompressedCurveNames = Ar.ReadArray(() => new FSmartName(Ar));
            }

            if (Ar.Versions["AnimSequence.HasCompressedRawSize"])
            {
                // UE4.17+
                CompressedRawDataSize = Ar.Read<int>();
            }

            if (Ar.Game >= GAME_UE4_22)
            {
                compressedData.CompressedNumberOfFrames = Ar.Read<int>();
            }

            var nameIndex = Ar.Read<int>(); //ACL thing - KeyEncodingFormat FName
            Ar.Position -= 4;
            if (nameIndex >= 0 && nameIndex < Ar.NameMap?.Length)
            {
                var format = Ar.ReadFName();
                if ("AKF_" + format.Text != compressedData.KeyEncodingFormat.ToString() && !format.Text.StartsWith("ACL")) Ar.Position -= 8;
                compressedData.CompressedByteStream = Ar.ReadBytes(Ar.Read<int>());
                if (format.Text.StartsWith("ACL"))
                {
                    CompressedDataStructure = new UAnimBoneCompressionCodec_ACLSafe().AllocateAnimData();
                    CompressedDataStructure.Bind(compressedData.CompressedByteStream);
                }
            }
            else
            {
                // compressed data
                compressedData.CompressedByteStream = Ar.ReadBytes(Ar.Read<int>());
            }

            if (Ar.Game >= GAME_UE4_22)
            {
                CurveCodecPath = Ar.ReadFString();
                CompressedCurveByteStream = Ar.ReadBytes(Ar.Read<int>());
            }

            // Fix layout of "byte swapped" data (workaround for UE4 bug)
            if (compressedData is { KeyEncodingFormat: AnimationKeyFormat.AKF_PerTrackCompression, CompressedScaleOffsets.OffsetData.Length: > 0 } && Ar.Game < GAME_UE4_23)
            {
                compressedData.CompressedByteStream = TransferPerTrackData(compressedData);
            }
        }

        // UE4.23-4.24 has changed compressed data layout for streaming, so it's worth making a separate
        // serializer function for it.
        private void SerializeCompressedData2(FAssetArchive Ar)
        {
            CompressedRawDataSize = Ar.Read<int>();
            CompressedTrackToSkeletonMapTable = Ar.ReadArray<FTrackToSkeletonMap>();
            CompressedCurveNames = Ar.ReadArray(() => new FSmartName(Ar));

            var compressedData = new FUECompressedAnimData();
            CompressedDataStructure = compressedData;
            CompressedDataStructure.SerializeCompressedData(Ar);

            var serializedByteStream = ReadSerializedByteStream(Ar);
            compressedData.Bind(serializedByteStream);
            NumFrames = CompressedDataStructure.CompressedNumberOfFrames;

            CurveCodecPath = Ar.ReadFString();
            CompressedCurveByteStream = Ar.ReadBytes(Ar.Read<int>());
        }

        // UE4.25 has changed data layout, and therefore serialization order has been changed too.
        // In UE4.25 serialization is done in FCompressedAnimSequence::SerializeCompressedData().
        private void SerializeCompressedData3(FAssetArchive Ar)
        {
            CompressedRawDataSize = Ar.Read<int>();
            if (Ar.Game is GAME_DeltaForceMobile && CompressedRawDataSize < 0) CompressedRawDataSize = Ar.Read<int>(); // newer cooks lead with a -2 marker
            CompressedTrackToSkeletonMapTable = Ar.ReadArray<FTrackToSkeletonMap>();
            CompressedCurveNames = Ar.ReadArray(() => new FSmartName(Ar));

            var serializedByteStream = ReadSerializedByteStream(Ar);

            BoneCodecDDCHandle = Ar.ReadFString();
            CurveCodecPath = Ar.ReadFString();

            var numCurveBytes = Ar.Read<int>();
            CompressedCurveByteStream = Ar.ReadBytes(numCurveBytes);

            var boneCompressionCodec = BoneCompressionSettings?.Load<UAnimBoneCompressionSettings>()?.GetCodec(BoneCodecDDCHandle, Ar.Game);
            if (boneCompressionCodec != null)
            {
                CompressedDataStructure = boneCompressionCodec.AllocateAnimData();
                CompressedDataStructure.SerializeCompressedData(Ar);
                CompressedDataStructure.Bind(serializedByteStream);
                NumFrames = CompressedDataStructure.CompressedNumberOfFrames;
            }
            else if (serializedByteStream.Length > 0)
            {
                Log.Warning("Unknown bone compression codec {0}", BoneCodecDDCHandle);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static byte[] ReadSerializedByteStream(FAssetArchive Ar)
        {
            var numBytes = Ar.Read<int>();
            var bUseBulkDataForLoad = Ar.ReadBoolean();
            if (Ar.Game == GAME_WorldofJadeDynasty)
                numBytes = (numBytes << 24) | (numBytes & 0xFFFF00) | (byte)(numBytes >> 24);

            // In UE4.23 CompressedByteStream field exists in FUECompressedAnimData (as TArrayView) and in
            // FCompressedAnimSequence (as byte array). Serialization is done in FCompressedAnimSequence,
            // either as TArray or as bulk, and then array is separated onto multiple "views" for
            // FUECompressedAnimData. We'll use a different name for "joined" serialized array here to
            // avoid confuse.
            byte[] serializedByteStream;

            if (Ar.Game is GAME_RocoKingdomWorld)
            {
                Ar.Position += 16;
                numBytes -= 16;
            }

            if (bUseBulkDataForLoad)
            {
                var bulkData = new FByteBulkData(Ar);
                using var bulkAr = new FByteArchive("AnimSequenceBulkData", bulkData.Data, Ar.Versions);
                serializedByteStream = bulkAr.ReadBytes(numBytes);
            }
            else
            {
                serializedByteStream = Ar.ReadBytes(numBytes);
            }
            return serializedByteStream;
        }

        public bool IsValidAdditive()
        {
            if (AdditiveAnimType == EAdditiveAnimationType.AAT_None) return false;
            return RefPoseType switch
            {
                EAdditiveBasePoseType.ABPT_RefPose => true,
                EAdditiveBasePoseType.ABPT_AnimScaled => RefPoseSeq != null && RefPoseSeq.Name.Text != Name,
                EAdditiveBasePoseType.ABPT_AnimFrame => RefPoseSeq != null && RefPoseSeq.Name.Text != Name && RefFrameIndex >= 0,
                EAdditiveBasePoseType.ABPT_LocalAnimFrame => RefFrameIndex >= 0,
                _ => false
            };
        }

        // WARNING: the following functions uses some logic to use either CompressedTrackToSkeletonMapTable or TrackToSkeletonMapTable.
        // This logic should be the same everywhere. Note: CompressedTrackToSkeletonMapTable appeared in UE4.12, so it will always be
        // empty when loading animations from older engines.

        public int GetNumTracks() => CompressedTrackToSkeletonMapTable.Length > 0 ?
            CompressedTrackToSkeletonMapTable.Length :
            TrackToSkeletonMapTable?.Length ?? 0;

        public int GetTrackBoneIndex(int trackIndex) => CompressedTrackToSkeletonMapTable.Length > 0 ?
            CompressedTrackToSkeletonMapTable[trackIndex].BoneTreeIndex :
            TrackToSkeletonMapTable?[trackIndex].BoneTreeIndex ?? -1;

        public FTrackToSkeletonMap[] GetTrackMap() => CompressedTrackToSkeletonMapTable.Length > 0 ? CompressedTrackToSkeletonMapTable : TrackToSkeletonMapTable ?? [];

        public int FindTrackForBoneIndex(int boneIndex) {
            var trackMap = GetTrackMap();
            for (var trackIndex = 0; trackIndex < trackMap.Length; trackIndex++)
            {
                if (trackMap[trackIndex].BoneTreeIndex == boneIndex)
                    return trackIndex;
            }
            return -1;
        }

        private static readonly int[] NumComponentsPerMask = { 3, 1, 1, 2, 1, 2, 2, 3 }; // number of identity bits in value, 0 == all bits

        private byte[] TransferPerTrackData(FUECompressedAnimData compressedData)
        {
            var dst = new byte[compressedData.CompressedByteStream.Length];

            var compressedTrackOffsets = compressedData.CompressedTrackOffsets;
            var compressedScaleOffsets = compressedData.CompressedScaleOffsets;

            var numTracks = compressedTrackOffsets.Length / 2;

            var srcOffset = 0;

            for (var trackIndex = 0; trackIndex < numTracks; trackIndex++)
            {
                for (var kind = 0; kind < 3; kind++)
                {
                    // Get track offset
                    var offset = 0;
                    switch (kind)
                    {
                        case 0: // translation data
                            offset = compressedTrackOffsets[trackIndex * 2];
                            break;
                        case 1: // rotation data
                            offset = compressedTrackOffsets[trackIndex * 2 + 1];
                            break;
                        default: // case 2 - scale data
                            offset = compressedScaleOffsets.GetOffsetData(trackIndex, 0);
                            break;
                    }
                    if (offset == -1)
                    {
                        continue;
                    }

                    var dstOffset = offset;

                    // Copy data

                    [MethodImpl(MethodImplOptions.AggressiveInlining)]
                    void Copy(int size)
                    {
                        Buffer.BlockCopy(compressedData.CompressedByteStream, srcOffset, dst, dstOffset, size);
                        srcOffset += size;
                        dstOffset += size;
                    }

                    // Decode animation header
                    var packedInfo = BitConverter.ToUInt32(compressedData.CompressedByteStream, srcOffset);
                    Copy(sizeof(uint));

                    var keyFormat = (AnimationCompressionFormat) (packedInfo >> 28);
                    var componentMask = (int) ((packedInfo >> 24) & 0xF);
                    var numKeys = (int) (packedInfo & 0xFFFFFF);
                    var hasTimeTracks = (componentMask & 8) != 0;

                    var numComponents = NumComponentsPerMask[componentMask & 7];

                    // mins/randes
                    if (keyFormat == ACF_IntervalFixed32NoW)
                    {
                        Copy(sizeof(float) * numComponents * 2);
                    }

                    // keys
                    switch (keyFormat)
                    {
                        case ACF_Float96NoW:
                            Copy(sizeof(float) * numComponents * numKeys);
                            break;
                        case ACF_Fixed48NoW:
                            Copy(sizeof(ushort) * numComponents * numKeys);
                            break;
                        case ACF_IntervalFixed32NoW:
                        case ACF_Fixed32NoW:
                        case ACF_Float32NoW:
                            Copy(sizeof(uint) * numKeys); // always stored full data, ComponentMask used only for mins/ranges
                            break;
                        case ACF_Identity:
                            // nothing
                            break;
                    }

                    // time data
                    if (hasTimeTracks)
                    {
                        // padding
                        var currentOffset = dstOffset;
                        var alignedOffset = currentOffset.Align(4);
                        if (alignedOffset != currentOffset)
                        {
                            Copy(alignedOffset - currentOffset);
                        }
                        // copy time
                        Copy((NumFrames < 256 ? sizeof(byte) : sizeof(ushort)) * numKeys);
                    }

                    {
                        // align to 4 bytes
                        var currentOffset = dstOffset;
                        var alignedOffset = currentOffset.Align(4);
                        Trace.Assert(alignedOffset <= dst.Length);
                        if (alignedOffset != currentOffset)
                        {
                            Copy(alignedOffset - currentOffset);
                        }
                    }
                }
            }

            return dst;
        }
    }
}
