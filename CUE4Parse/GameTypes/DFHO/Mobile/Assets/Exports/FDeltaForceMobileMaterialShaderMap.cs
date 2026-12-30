using CUE4Parse.UE4.Assets.Exports.Material;
using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Exceptions;
using CUE4Parse.UE4.Objects.UObject;
using Newtonsoft.Json;
using static CUE4Parse.UE4.Assets.Exports.Material.FMaterialResourceProxyReader;

namespace CUE4Parse.GameTypes.DFHO.Mobile.Assets.Exports;

public sealed class FDeltaForceMobileMaterialShaderMap : FMaterialShaderMap
{
    [JsonIgnore] public readonly IReadOnlyList<FNameEntrySerialized> ShaderMapNames;

    public FDeltaForceMobileMaterialShaderMap(FAssetArchive Ar, long end, EShaderPlatform platform, FNameEntrySerialized[] names)
    {
        ShaderMapId = new FMaterialShaderMapId(Ar);

        if (Content is null)
            throw new ParserException(Ar, "Shader map has not been initialized");

        ShaderPlatform = Content.ShaderPlatform = platform;
        ShaderMapNames = names;

        // ShaderMapData, deserialization would need to be added if someone cares
        Ar.Position = end;
    }
}

public sealed class FDeltaForceMobileMaterialResources
{
    public readonly List<FMaterialResource> Resources;

    public FDeltaForceMobileMaterialResources(FAssetArchive Ar, long validPos, int numResources)
    {
        var names = Ar.ReadArray(() => new FNameEntrySerialized(Ar));

        var locationCount = Ar.Read<int>();
        if (locationCount != numResources)
            throw new ParserException(Ar, "Invalid Delta Force Mobile shader map resource table");

        var locations = Ar.ReadArray(locationCount, () => (Location: Ar.Read<FMaterialResourceLocOnDisk>(), Platform: Ar.Read<EShaderPlatform>()));
        var numBytes = Ar.Read<uint>();
        var start = Ar.Position;
        var end = start + numBytes;
        if (end > validPos)
            throw new ParserException(Ar, "Delta Force Mobile shader map resources exceed the asset");

        Resources = new List<FMaterialResource>(locationCount);
        for (var i = 0; i < locationCount; i++)
        {
            var (location, platform) = locations[i];
            var resourceStart = start + location.Offset;
            var resourceEnd = i + 1 < locationCount ? start + locations[i + 1].Location.Offset : end;

            Ar.Position = resourceStart;
            var resource = new FMaterialResource();
            var bCooked = Ar.ReadBoolean();
            var bValid = bCooked && Ar.ReadBoolean();
            if (bValid)
            {
                resource.LoadedShaderMap = new FDeltaForceMobileMaterialShaderMap(Ar, resourceEnd, platform, names);
            }

            Resources.Add(resource);
        }

        var remaining = end - Ar.Position;
        if (remaining != 0)
        {
            Log.Warning("Delta Force Mobile shader resource block in {Asset} {Action} {Bytes} bytes", Ar.Name, remaining > 0 ? "skipped" : "exceeded", Math.Abs(remaining));
            Ar.Position = end;
        }
    }
}
