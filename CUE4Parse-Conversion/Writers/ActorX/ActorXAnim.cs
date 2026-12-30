using CUE4Parse_Conversion.Writers.ActorX.Structs;
using CUE4Parse_Conversion.Writers.ActorX.Structs.Animations;
using CUE4Parse.UE4.Exceptions;
using CUE4Parse.UE4.Objects.Core.Math;
using CUE4Parse.UE4.Writers;

namespace CUE4Parse_Conversion.Writers.ActorX;

public sealed class ActorXAnim()
{
    private readonly FArchiveWriter _archive = new();

    public ActorXAnim(CAnimSet anim, int seqIdx) : this()
    {
        DoExportPsa(anim, seqIdx);
    }

    public void Save(FArchiveWriter archive)
    {
        archive.Write(_archive.GetBuffer());
    }

    private void DoExportPsa(CAnimSet anim, int seqIdx)
    {
        var mainHdr = new VChunkHeader { TypeFlag = Constants.PSA_VERSION };
        _archive.SerializeChunkHeader(mainHdr, "ANIMHEAD");

        var sequence = anim.Sequences[seqIdx];
        var refSkeleton = anim.Skeleton.ReferenceSkeleton ?? throw new ParserException($"Missing reference skeleton for {anim.Skeleton.Name}");
        var numBones = anim.Skeleton.BoneCount;
        var parentScales = refSkeleton.GetParentScales(sequence); // PSA has no bone scale, see BoneScaleExtensions

        var boneHdr = new VChunkHeader { DataCount = numBones, DataSize = Constants.FNamedBoneBinary_SIZE };
        _archive.SerializeChunkHeader(boneHdr, "BONENAMES");
        for (var boneIndex = 0; boneIndex < numBones; boneIndex++)
        {
            var boneInfo = refSkeleton.FinalRefBoneInfo[boneIndex];
            var boneTransform = refSkeleton.FinalRefBonePose[boneIndex];
            var bone = new FNamedBoneBinary
            {
                Name = boneInfo.Name.Text,
                Flags = 0, // reserved
                NumChildren = 0, // unknown here
                ParentIndex = boneInfo.ParentIndex, // unknown for UAnimSet?? edit 2023: no
                BonePos =
                {
                    Orientation = boneTransform.Rotation,
                    Position = boneTransform.Translation * parentScales[boneIndex],
                    Size = boneTransform.Scale3D,
                    Length = 1.0f
                }
            };
            bone.Serialize(_archive);
        }

        var animHdr = new VChunkHeader { DataCount = 1, DataSize = Constants.ANIM_INFO_SIZE };
        _archive.SerializeChunkHeader(animHdr, "ANIMINFO");
        var animInfo = new AnimInfoBinary
        {
            Name = sequence.Name,
            Group = /*??S.Groups.Length > 0 ? S.Groups[0] :*/ "None",
            TotalBones = numBones,
            RootInclude = 0, // unused
            KeyCompressionStyle = 0, // reserved
            KeyQuotum = sequence.NumFrames * numBones, // reserved, but fill with keys count
            KeyReduction = 0, // reserved
            TrackTime = sequence.NumFrames,
            AnimRate = sequence.FramesPerSecond,
            StartBone = 0, // reserved
            FirstRawFrame = 0, // useless, but used in UnrealEd when importing
            NumRawFrames = sequence.NumFrames
        };
        animInfo.Serialize(_archive);

        var keyHdr = new VChunkHeader { DataCount = sequence.NumFrames * numBones, DataSize = Constants.VQuatAnimKey_SIZE };
        _archive.SerializeChunkHeader(keyHdr, "ANIMKEYS");
        for (int frame = 0; frame < sequence.NumFrames; frame++)
        {
            for (int boneIndex = 0; boneIndex < numBones; boneIndex++)
            {
                var boneTransform = refSkeleton.FinalRefBonePose[boneIndex];
                var position = boneTransform.Translation;
                var orientation = boneTransform.Rotation;
                var scale = boneTransform.Scale3D;

                if (sequence.OriginalSequence.FindTrackForBoneIndex(boneIndex) >= 0)
                {
                    sequence.Tracks[boneIndex].GetBoneTransform(frame, sequence.NumFrames, ref orientation, ref position, ref scale);
                }
                position.Scale(parentScales[boneIndex]);

                // MIRROR_MESH
                orientation.Y *= -1;
                if (boneIndex == 0) orientation.W *= -1; // because the importer has invert enabled by default...
                position.Y *= -1;

                var key = new VQuatAnimKey(position, orientation, 1);
                key.Serialize(_archive);
            }
        }

        // UE3 source code reference: UEditorEngine::ImportPSAIntoAnimSet()
        // The function doesn't perform any checks for chunk names etc, so we're very restricted in
        // using very strict order of chunks. If main chunk has version (TypeFlag) at least 20090127,
        // importer will always read "SCALEKEYS" chunk.
        // edit 2023: can we stop breaking FTransform in different chunks???
        if (mainHdr.TypeFlag >= 20090127)
        {
            var scaleKeysHdr = new VChunkHeader { DataCount = keyHdr.DataCount, DataSize = Constants.VScaleAnimKey_SIZE };
            _archive.SerializeChunkHeader(scaleKeysHdr, "SCALEKEYS");
            for (int frame = 0; frame < sequence.NumFrames; frame++)
            {
                for (int boneIndex = 0; boneIndex < numBones; boneIndex++)
                {
                    var restScale = refSkeleton.FinalRefBonePose[boneIndex].Scale3D;
                    var boneScale = restScale;
                    if (sequence.OriginalSequence.FindTrackForBoneIndex(boneIndex) >= 0)
                    {
                        var bonePosition = FVector.ZeroVector;
                        var boneOrientation = FQuat.Identity;
                        sequence.Tracks[boneIndex].GetBoneTransform(frame, sequence.NumFrames, ref boneOrientation, ref bonePosition, ref boneScale);
                    }

                    var key = new VScaleAnimKey(boneScale.RelativeTo(restScale), 1);
                    key.Serialize(_archive);
                }
            }
        }
    }
}
