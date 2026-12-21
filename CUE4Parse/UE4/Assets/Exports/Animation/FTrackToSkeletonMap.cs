using CUE4Parse.UE4.Assets.Objects;
using CUE4Parse.UE4.Assets.Utils;

namespace CUE4Parse.UE4.Assets.Exports.Animation;

[StructFallback]
public struct FTrackToSkeletonMap
{
    public int BoneTreeIndex;

    public FTrackToSkeletonMap(FStructFallback fallback)
    {
        BoneTreeIndex = fallback.GetOrDefault<int>(nameof(BoneTreeIndex));
    }
}
