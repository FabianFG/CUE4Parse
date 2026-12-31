using CUE4Parse_Conversion.Dto.Common;
using CUE4Parse_Conversion.Dto.Meshes;
using System;
using System.Collections.Generic;
using CUE4Parse_Conversion.Options;
using CUE4Parse.UE4.Assets.Exports.Animation;

namespace CUE4Parse_Conversion.Dto.Animations;

public class AnimationDto : ObjectDto
{
    public readonly SkeletonDto Skeleton;
    public readonly IList<AnimationSequenceDto> Sequences = [];

    public readonly float Duration;
    public readonly float StartTime;
    public readonly float PlayRate;

    public AnimationDto(UAnimationAsset animation, float startTime = 0f, float playRate = 1f) : base(animation)
    {
        if (animation.Skeleton == null || !animation.Skeleton.TryLoad<USkeleton>(out var skeleton))
            throw new ArgumentNullException(nameof(animation), "Animation asset does not have a valid skeleton reference");

        Skeleton = new SkeletonDto(skeleton, new ExportOptions());

        switch (animation)
        {
            case UAnimSequence sequence:
            {
                AddSequence(sequence);
                break;
            }
            case UAnimMontage montage:
            {
                foreach (var track in montage.SlotAnimTracks)
                foreach (var segment in track.AnimTrack?.AnimSegments ?? [])
                {
                    AddSegment(segment, track.SlotName.Text);
                }
                break;
            }
            case UAnimComposite composite:
            {
                foreach (var segment in composite.AnimationTrack?.AnimSegments ?? [])
                {
                    AddSegment(segment);
                }
                break;
            }
            default: throw new NotSupportedException($"Unsupported animation asset type: {animation.GetType().Name}");
        }

        if (Sequences.Count > 0)
            Duration = Sequences[^1].EndTime;

        StartTime = startTime;
        PlayRate = playRate;
    }

    private void AddSegment(FAnimSegment segment, string? name = null)
    {
        if (segment.AnimReference is null || !segment.AnimReference.TryLoad<UAnimSequence>(out var sequence))
            return;

        // seq.AnimEndTime = segment.AnimEndTime;
        AddSequence(sequence, name, segment.StartPos, segment.LoopingCount);
    }

    private void AddSequence(UAnimSequence sequence, string? name = null, float startTime = 0.0f, int loopingCount = 1)
    {
        Sequences.Add(new AnimationSequenceDto(sequence, name, startTime, loopingCount));
    }

    public override void Dispose()
    {
        Sequences.Clear();
        Skeleton.Dispose();
    }
}
