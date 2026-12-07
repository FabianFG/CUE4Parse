namespace CUE4Parse.UE4.Assets.Exports.FastGeoStreaming;

public class FFastGeoComponentCluster
{
    public string Name;
    public int ComponentClusterIndex;
    public FFastGeoStaticMeshComponent[] StaticMeshComponents = [];
    public FFastGeoInstancedStaticMeshComponent[] InstancedStaticMeshComponents = [];
    public FFastGeoSkinnedMeshComponent[] SkinnedMeshComponents = [];
    public FFastGeoInstancedSkinnedMeshComponent[] InstancedSkinnedMeshComponents = [];
    public FFastGeoProceduralISMComponent[] ProceduralISMComponents = [];
    public FFastGeoDecalComponent[] DecalComponents = [];
    public FFastGeoRectLightComponent[] RectLightComponents = [];
    public FFastGeoSpotLightComponent[] SpotLightComponents = [];
    public FFastGeoPointLightComponent[] PointLightComponents = [];

    public FFastGeoComponentCluster(FFastGeoArchive Ar)
    {
        Name = Ar.ReadFString();
        ComponentClusterIndex = Ar.Read<int>();
        if (Ar.Game is GAME_GearsofWarEDay) Ar.Position += 16;
        StaticMeshComponents = Ar.ReadArray(() => new FFastGeoStaticMeshComponent(Ar));
        if (Ar.Game is GAME_WutheringWaves) return;
        InstancedStaticMeshComponents = Ar.ReadArray(() => new FFastGeoInstancedStaticMeshComponent(Ar));
        if (Ar.Game is GAME_SilverPalace) return;
        if (Ar.Game is GAME_Splitgate2)
        {
            DecalComponents = Ar.ReadArray(() => new FFastGeoDecalComponent(Ar));
            return;
        }
        SkinnedMeshComponents = Ar.ReadArray(() => new FFastGeoSkinnedMeshComponent(Ar));
        InstancedSkinnedMeshComponents = Ar.ReadArray(() => new FFastGeoInstancedSkinnedMeshComponent(Ar));
        ProceduralISMComponents = Ar.Game >= GAME_UE5_7 ? Ar.ReadArray(() => new FFastGeoProceduralISMComponent(Ar)) : [];

        if (Ar.Game is GAME_PhantomBladeZero) DecalComponents = Ar.ReadArray(() => new FFastGeoDecalComponent(Ar));

        if (Ar.Game >= GAME_UE5_8)
        {
            DecalComponents = Ar.ReadArray(() => new FFastGeoDecalComponent(Ar));
            RectLightComponents = Ar.ReadArray(() => new FFastGeoRectLightComponent(Ar));
            SpotLightComponents = Ar.ReadArray(() => new FFastGeoSpotLightComponent(Ar));
            PointLightComponents = Ar.ReadArray(() => new FFastGeoPointLightComponent(Ar));
        }
    }
}
