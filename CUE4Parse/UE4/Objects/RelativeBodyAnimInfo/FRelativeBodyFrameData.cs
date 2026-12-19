using CUE4Parse.UE4;
using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Objects.Core.Math;

namespace CUE4Parse.UE4.Objects.RelativeBodyAnimInfo;

public readonly struct FRelativeBodyFrameData(FAssetArchive Ar) : IUStruct
{
    public readonly FVector[] LocalPairPts = Ar.ReadArray<FVector>();
}
