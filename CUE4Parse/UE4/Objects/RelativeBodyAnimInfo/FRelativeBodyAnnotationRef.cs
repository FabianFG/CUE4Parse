using CUE4Parse.UE4;
using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Objects.UObject;

namespace CUE4Parse.UE4.Objects.RelativeBodyAnimInfo;

public readonly struct FRelativeBodyAnnotationRef(FAssetArchive Ar) : IUStruct
{
    public readonly FSoftObjectPath Annotation = new(Ar);
    public readonly float Time = Ar.Read<float>();
}
