using CUE4Parse.GameTypes.DFHO.Mobile.Assets.Exports;
using CUE4Parse.UE4.Assets.Exports.Texture;
using CUE4Parse.UE4.Assets.Objects;
using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Objects.Core.Math;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Objects.UObject;
using CUE4Parse.UE4.Readers;
using CUE4Parse.UE4.Versions;
using Newtonsoft.Json;

namespace CUE4Parse.UE4.Assets.Exports.Material;

[SkipObjectRegistration]
public class UMaterialInterface : UUnrealMaterial
{
    public bool bUseMobileSpecular;
    public float MobileSpecularPower = 16.0f;
    public EMobileSpecularMask MobileSpecularMask = EMobileSpecularMask.MSM_Constant;
    public FPackageIndex? FlattenedTexture;
    public FPackageIndex? MobileBaseTexture;
    public FPackageIndex? MobileNormalTexture;
    public FPackageIndex? MobileMaskTexture;

    public FStructFallback? CachedExpressionData;
    public FMaterialTextureInfo[] TextureStreamingData = Array.Empty<FMaterialTextureInfo>();
    public List<FMaterialResource>? LoadedMaterialResources { get; private set; }

    public override void Deserialize(FAssetArchive Ar, long validPos)
    {
        if(Ar.Game == GAME_WorldofJadeDynasty) Ar.Position += 24;
        base.Deserialize(Ar, validPos);
        bUseMobileSpecular = GetOrDefault(nameof(bUseMobileSpecular), bUseMobileSpecular);
        MobileSpecularPower = GetOrDefault(nameof(MobileSpecularPower), MobileSpecularPower);
        MobileSpecularMask = GetOrDefault(nameof(MobileSpecularMask), MobileSpecularMask);
        FlattenedTexture = GetOrDefault<FPackageIndex?>(nameof(FlattenedTexture));
        MobileBaseTexture = GetOrDefault<FPackageIndex?>(nameof(MobileBaseTexture));
        MobileNormalTexture = GetOrDefault<FPackageIndex?>(nameof(MobileNormalTexture));
        MobileMaskTexture = GetOrDefault<FPackageIndex?>(nameof(MobileMaskTexture));
        TextureStreamingData = GetOrDefault(nameof(TextureStreamingData), Array.Empty<FMaterialTextureInfo>());

        var bSavedCachedExpressionData = (Ar.Game is GAME_DeltaForce or GAME_DeltaForceMobile || FUE5ReleaseStreamObjectVersion.Get(Ar) >= FUE5ReleaseStreamObjectVersion.Type.MaterialInterfaceSavedCachedData) && Ar.ReadBoolean();
        if (bSavedCachedExpressionData)
        {
            CachedExpressionData = new FStructFallback(Ar, "MaterialCachedExpressionData");
        }

        if (Ar.Game == GAME_HogwartsLegacy) CustomGameData = new FSHAHash(Ar);
    }

    protected internal override void WriteJson(JsonWriter writer, JsonSerializer serializer)
    {
        base.WriteJson(writer, serializer);

        if (LoadedMaterialResources is not null)
        {
            writer.WritePropertyName("LoadedMaterialResources");
            serializer.Serialize(writer, LoadedMaterialResources);
        }

        if (CachedExpressionData is not null)
        {
            writer.WritePropertyName("CachedExpressionData");
            serializer.Serialize(writer, CachedExpressionData);
        }

    }

    public override void GetParams(CMaterialParams parameters)
    {
        if (FlattenedTexture != null) parameters.Diffuse = FlattenedTexture;
        if (MobileBaseTexture != null) parameters.Diffuse = MobileBaseTexture;
        if (MobileNormalTexture != null) parameters.Normal = MobileNormalTexture;
        if (MobileMaskTexture != null)
        {
            parameters.Opacity = MobileMaskTexture;
            parameters.OpacityFromAlpha = false;
        }
        parameters.UseMobileSpecular = bUseMobileSpecular;
        parameters.MobileSpecularPower = MobileSpecularPower;
        parameters.MobileSpecularMask = MobileSpecularMask;
    }

    public override void GetParams(CMaterialParams2 parameters, EMaterialDepth depth)
    {
        if (FlattenedTexture != null)
            parameters.VerifyTexture("Diffuse", FlattenedTexture, false);
        if (MobileBaseTexture != null)
            parameters.VerifyTexture("Diffuse", MobileBaseTexture, false);
        if (MobileNormalTexture != null)
            parameters.VerifyTexture("Normal", MobileNormalTexture, false);

        for (int i = 0; i < TextureStreamingData.Length; i++)
        {
            var name = TextureStreamingData[i].TextureName.Text;
            if (!parameters.Textures.TryGetValue(name, out var texture))
                continue;

            parameters.VerifyTexture(name, texture, false);
        }

        // *****************************************
        // CachedExpressionData ONLY AFTER THIS LINE
        // *****************************************

        if (CachedExpressionData == null) return;
        if (CachedExpressionData.TryGetValue(out FStructFallback materialParameters, "Parameters"))
        {
            ParseCachedDataLegacy(parameters, materialParameters);
        }
        else
        {
            ParseCachedData(parameters, CachedExpressionData);
        }
    }

    private void ParseCachedDataLegacy(CMaterialParams2 parameters, FStructFallback materialParameters)
    {
        if (!materialParameters.TryGetAllValues(out FStructFallback[] runtimeEntries, "RuntimeEntries"))
            return;

        if (materialParameters.TryGetValue(out float[] scalarValues, "ScalarValues") &&
            runtimeEntries.Length > 0 &&
            runtimeEntries[0].TryGetValue(out FMaterialParameterInfo[] scalarParameterInfos, "ParameterInfos"))
            for (int i = 0; i < scalarParameterInfos.Length; i++)
                parameters.Scalars[scalarParameterInfos[i].Name.Text] = scalarValues[i];

        if (materialParameters.TryGetValue(out FLinearColor[] vectorValues, "VectorValues") &&
            runtimeEntries.Length > 1 &&
            runtimeEntries[1].TryGetValue(out FMaterialParameterInfo[] vectorParameterInfos, "ParameterInfos"))
            for (int i = 0; i < vectorParameterInfos.Length; i++)
                parameters.Colors[vectorParameterInfos[i].Name.Text] = vectorValues[i];

        if (materialParameters.TryGetValue(out FPackageIndex[] textureValues, "TextureValues") &&
            runtimeEntries.Length > 2 &&
            runtimeEntries[2].TryGetValue(out FMaterialParameterInfo[] textureParameterInfos, "ParameterInfos"))
        {
            for (int i = 0; i < textureParameterInfos.Length; i++)
            {
                parameters.VerifyTexture(textureParameterInfos[i].Name.Text, textureValues[i]);
            }
        }
    }

    private void ParseCachedData(CMaterialParams2 parameters, FStructFallback materialParameters)
    {
        if (!materialParameters.TryGetAllValues(out FStructFallback[] runtimeEntries, "RuntimeEntries"))
            return;

        if (materialParameters.TryGetValue(out float[] scalarValues, "ScalarValues") &&
            runtimeEntries.Length > 0 &&
            runtimeEntries[0].TryGetValue(out FMaterialParameterInfo[] scalarParameterInfos, "ParameterInfoSet"))
            for (int i = 0; i < scalarParameterInfos.Length; i++)
                parameters.Scalars[scalarParameterInfos[i].Name.Text] = scalarValues[i];

        if (materialParameters.TryGetValue(out FLinearColor[] vectorValues, "VectorValues") &&
            runtimeEntries.Length > 1 &&
            runtimeEntries[1].TryGetValue(out FMaterialParameterInfo[] vectorParameterInfos, "ParameterInfoSet"))
            for (int i = 0; i < vectorParameterInfos.Length; i++)
                parameters.Colors[vectorParameterInfos[i].Name.Text] = vectorValues[i];

        if (materialParameters.TryGetValue(out FSoftObjectPath[] textureValues, "TextureValues") &&
            runtimeEntries.Length > 3 &&
            runtimeEntries[3].TryGetValue(out FMaterialParameterInfo[] textureParameterInfos, "ParameterInfoSet"))
        {
            for (int i = 0; i < textureParameterInfos.Length; i++)
            {
                parameters.VerifyTexture(textureParameterInfos[i].Name.Text, textureValues[i]);
            }
        }
    }

    protected void DeserializeInlineShaderMaps(FAssetArchive Ar, long validPos)
    {
        var numLoadedResources = Ar.Read<int>();
        if (numLoadedResources > 0)
        {
            if (Ar.Game is GAME_DeltaForce or GAME_DeltaForceMobile)
            {
                LoadedMaterialResources = new FDeltaForceMobileMaterialResources(Ar, validPos, numLoadedResources).Resources;
                return;
            }

            FMaterialResourceProxyReader resourceAr;
            if (Ar.Game is GAME_Stalker2)
            {
                var ShaderMaps = new FByteBulkData(Ar);
                using var ShaderMapsAr = new FByteArchive("ShaderMaps", ShaderMaps.Data!, Ar.Versions);
                resourceAr = new FMaterialResourceProxyReader(ShaderMapsAr);
            }
            else
            {
                resourceAr = new FMaterialResourceProxyReader(Ar);
            }

            LoadedMaterialResources = new List<FMaterialResource>(numLoadedResources);
            for (var resourceIndex = 0; resourceIndex < numLoadedResources; ++resourceIndex)
            {
                var loadedResource = new FMaterialResource();
                loadedResource.DeserializeInlineShaderMap(resourceAr);
                LoadedMaterialResources.Add(loadedResource);
            }
        }
    }
}
