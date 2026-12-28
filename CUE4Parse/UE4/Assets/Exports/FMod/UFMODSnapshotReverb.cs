using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Objects.Core.Misc;

namespace CUE4Parse.UE4.Assets.Exports.FMod;

public class UFMODSnapshotReverb : UObject
{
    public FGuid AssetGuid;

    public override void Deserialize(FAssetArchive Ar, long validPos)
    {
        base.Deserialize(Ar, validPos);

        AssetGuid = GetOrDefault<FGuid>(nameof(AssetGuid));
    }
}
