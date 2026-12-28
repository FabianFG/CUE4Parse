using System.Collections;
using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Objects.Engine;
using CUE4Parse.UE4.Objects.UObject;
using CUE4Parse.Utils;
using Newtonsoft.Json;

namespace CUE4Parse.UE4.Assets.Exports.FastGeoStreaming;

public class USPFastGeoContainer : UFastGeoContainer;
public class UFastGeoContainer : UAssetUserData
{
    public FFastGeoComponentCluster[] ComponentClusters = [];
    public FFastGeoHLOD[] HLODs = [];
    public BitArray? NonRenderOnlyAssetMask;
    public FPackageIndex[] MaterialAssetHardRefs = [];
    public FPackageIndex[] Assets = [];

    public override void Deserialize(FAssetArchive Ar, long validPos)
    {
        base.Deserialize(Ar, validPos);
#if DEBUG
        Log.Debug(nameof(UFastGeoContainer));
#endif
        Assets = GetOrDefault<FPackageIndex[]>(nameof(Assets), []);
        using var fgAr = new FFastGeoArchive(Ar, Assets);
        ComponentClusters = fgAr.ReadArray(() => new FFastGeoComponentCluster(fgAr));
        if (Ar.Game is GAME_SilverPalace)
        {
            HLODs = [];
            return;
        }
        HLODs = fgAr.ReadArray(() => new FFastGeoHLOD(fgAr));
        if (Ar.Game >= GAME_UE5_8)
        {
            var count = Ar.Read<int>();
            NonRenderOnlyAssetMask = new BitArray(Ar.ReadArray<int>(count.Align(32) >> 5));
            MaterialAssetHardRefs = Ar.ReadArray(() => new FPackageIndex(Ar));
        }
    }

    protected internal override void WriteJson(JsonWriter writer, JsonSerializer serializer)
    {
        base.WriteJson(writer, serializer);
        writer.WritePropertyName(nameof(ComponentClusters));
        serializer.Serialize(writer, ComponentClusters);
        writer.WritePropertyName(nameof(HLODs));
        serializer.Serialize(writer, HLODs);

        if (MaterialAssetHardRefs is { Length: > 0 })
        {
            writer.WritePropertyName(nameof(MaterialAssetHardRefs));
            serializer.Serialize(writer, MaterialAssetHardRefs);
        }
    }
}
