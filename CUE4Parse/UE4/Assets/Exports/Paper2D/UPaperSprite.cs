using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Objects.Core.Math;
using CUE4Parse.UE4.Objects.UObject;

namespace CUE4Parse.UE4.Assets.Exports.Paper2D;

public class UPaperSprite : UObject
{
    public FVector2D BakedSourceUV;
    public FVector2D BakedSourceDimension;
    public FPackageIndex? BakedSourceTexture;
    public FPackageIndex? DefaultMaterial;
    public float PixelsPerUnrealUnit = 2.56f;
    public FVector4[] BakedRenderData = [];

    public override void Deserialize(FAssetArchive Ar, long validPos)
    {
        base.Deserialize(Ar, validPos);

        BakedSourceUV = GetOrDefault(nameof(BakedSourceUV), BakedSourceUV);
        BakedSourceDimension = GetOrDefault(nameof(BakedSourceDimension), BakedSourceDimension);
        BakedSourceTexture = GetOrDefault<FPackageIndex>(nameof(BakedSourceTexture));
        DefaultMaterial = GetOrDefault<FPackageIndex>(nameof(DefaultMaterial));
        PixelsPerUnrealUnit = GetOrDefault(nameof(PixelsPerUnrealUnit), PixelsPerUnrealUnit);
        BakedRenderData = GetOrDefault<FVector4[]>(nameof(BakedRenderData), []);
    }
}
