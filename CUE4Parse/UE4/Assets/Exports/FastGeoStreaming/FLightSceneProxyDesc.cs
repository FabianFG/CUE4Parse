using CUE4Parse.UE4.Objects.Core.Math;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Objects.UObject;

namespace CUE4Parse.UE4.Assets.Exports.FastGeoStreaming;

public enum ELightRenderingQuality : byte
{
    /** Full-quality shading with all light features. */
    High,
    /** Simplified shading. IES profiles, light functions and area (capsule) shape are dropped. */
    Medium,
    /** Cheapest shading (diffuse only). IES profiles, light functions, area (capsule) shape and dynamic shadows are dropped. */
    Low,
};

public enum ECastRayTracedShadow
{
    /** Ray traced shadows disabled for this light */
    Disabled,
    /** Ray traced shadows follow Cast Ray Traced Shadows project setting */
    UseProjectSetting,
    /** Ray traced shadows enabled for this light */
    Enabled,
}
public enum EMegaLightsShadowMethod
{
    /** Recommended. Uses the default MegaLights shadow method. */
    Default,
    /** Preferred method, which guarantees fixed MegaLights cost and correct area shadows, but is dependent on the BVH representation quality. */
    RayTracing,
    /** Has a significant per light cost, but can cast shadows directly from the Nanite geometry using rasterization. */
    VirtualShadowMap,
}

public enum ELightComponentType : byte
{
    Directional,
    Point,
    Spot,
    Rect,
};

public class FLightSceneProxyDesc(FFastGeoArchive Ar)
{
    public bool bContactShadowLengthInWS = Ar.ReadBoolean();
    public bool bMovable = Ar.ReadBoolean();
    public bool bStaticLighting = Ar.ReadBoolean();
    public bool bStaticShadowing = Ar.ReadBoolean();
    public bool bCastDynamicShadow = Ar.ReadBoolean();
    public bool bCastStaticShadow = Ar.ReadBoolean();
    public bool bCastTranslucentShadows = Ar.ReadBoolean();
    public bool bTransmission = Ar.ReadBoolean();
    public bool bCastVolumetricShadow = Ar.ReadBoolean();
    public bool bCastHairStrandsDeepShadow = Ar.ReadBoolean();
    public bool bCastShadowsFromCinematicObjectsOnly = Ar.ReadBoolean();
    public bool bForceCachedShadowsForMovablePrimitives = Ar.ReadBoolean();
    public bool bAffectReflection = Ar.ReadBoolean();
    public bool bAffectGlobalIllumination = Ar.ReadBoolean();
    public bool bAffectTranslucentLighting = Ar.ReadBoolean();
    public bool bUsedAsAtmosphereSunLight = Ar.ReadBoolean();
    public bool bUseRayTracedDistanceFieldShadows = Ar.ReadBoolean();
    public bool bAllowMegaLights = Ar.ReadBoolean();
    public bool bIsPrecomputedLightingValid = Ar.ReadBoolean();
    public bool bEnableLightShaftBloom = Ar.ReadBoolean();
    public FLinearColor Color = Ar.Read<FLinearColor>();
    public float IndirectLightingScale = Ar.Read<float>();
    public float VolumetricScatteringIntensity = Ar.Read<float>();
    public float RayEndBias = Ar.Read<float>();
    public float ShadowResolutionScale = Ar.Read<float>();
    public float ShadowBias = Ar.Read<float>();
    public float ShadowSlopeBias = Ar.Read<float>();
    public float ShadowSharpen = Ar.Read<float>();
    public float ContactShadowLength = Ar.Read<float>();
    public float ContactShadowCastingIntensity = Ar.Read<float>();
    public float ContactShadowNonCastingIntensity = Ar.Read<float>();
    public float SpecularScale = Ar.Read<float>();
    public float DiffuseScale = Ar.Read<float>();
    public FGuid LightGuid = Ar.Read<FGuid>();
    public int MapBuildDataShadowMapChannel = Ar.Read<int>();
    public int PreviewShadowMapChannel = Ar.Read<int>();
    public float RayStartOffsetDepthScale = Ar.Read<float>();
    public FVector LightFunctionScale = new FVector(Ar);
    public float LightFunctionFadeDistance = Ar.Read<float>();
    public float LightFunctionDisabledBrightness = Ar.Read<float>();
    public FPackageIndex LightFunctionMaterial = Ar.ReadFPackageIndex();
    public FPackageIndex IESTexture = Ar.ReadFPackageIndex();
    public ECastRayTracedShadow CastRaytracedShadow = Ar.Read<ECastRayTracedShadow>();
    public ELightRenderingQuality LightRenderingQuality = Ar.Game >= GAME_UE6_0 ? Ar.Read<ELightRenderingQuality>() : ELightRenderingQuality.High;
    public float BloomScale = Ar.Read<float>();
    public float BloomThreshold = Ar.Read<float>();
    public float BloomMaxBrightness = Ar.Read<float>();
    public FColor BloomTint = Ar.Read<FColor>();
    public EMegaLightsShadowMethod MegaLightsShadowMethod = Ar.Read<EMegaLightsShadowMethod>();
    public byte AtmosphereSunLightIndex = Ar.Read<byte>();
    public FLinearColor AtmosphereSunDiskColorScale = Ar.Read<FLinearColor>();
    public ELightComponentType LightType = Ar.Read<ELightComponentType>();
    public byte LightingChannelMask = Ar.Read<byte>();
    public byte ViewLightingChannelMask = Ar.Read<byte>();
    public FName ComponentName = Ar.ReadFName();
    public FName LevelName = Ar.ReadFName();
    public uint SamplesPerPixel = Ar.Read<uint>();
    public float DeepShadowLayerDistribution = Ar.Read<float>();
}

public class FLocalLightSceneProxyDesc : FLightSceneProxyDesc
{
    public float MaxDrawDistance;
    public float MaxDistanceFadeRange;
    public float ShadowMaxDrawDistance;
    public float InverseExposureBlend;
    public float AttenuationRadius;
    public FVector ClipMin;
    public FVector ClipMax;

    public FLocalLightSceneProxyDesc(FFastGeoArchive Ar) : base(Ar)
    {
        MaxDrawDistance = Ar.Read<float>();
        MaxDistanceFadeRange = Ar.Read<float>();
        ShadowMaxDrawDistance = Ar.Game >= GAME_UE6_0 ? Ar.Read<float>() : 0.0f;
        InverseExposureBlend = Ar.Read<float>();
        AttenuationRadius = Ar.Read<float>();

        if (Ar.Game >= GAME_UE6_0)
        {
            ClipMin = Ar.Read<FVector>();
            ClipMax = Ar.Read<FVector>();
        }
    }
}

public class FPointLightSceneProxyDesc : FLocalLightSceneProxyDesc
{
    public float LightFalloffExponent;
    public float SourceRadius;
    public float SoftSourceRadius;
    public float SourceLength;
    public bool bUseInverseSquaredFalloff;

    public FPointLightSceneProxyDesc(FFastGeoArchive Ar) : base(Ar)
    {
        LightFalloffExponent = Ar.Read<float>();
        SourceRadius = Ar.Read<float>();
        SoftSourceRadius = Ar.Read<float>();
        SourceLength = Ar.Read<float>();
        bUseInverseSquaredFalloff = Ar.ReadBoolean();
    }
}

public class FSpotLightSceneProxy : FPointLightSceneProxyDesc
{
    public float InnerConeAngle;
    public float OuterConeAngle;

    public FSpotLightSceneProxy(FFastGeoArchive Ar) : base(Ar)
    {
        InnerConeAngle = Ar.Read<float>();
        OuterConeAngle = Ar.Read<float>();
    }
}

public class FRectLightSceneProxyDesc : FLocalLightSceneProxyDesc
{
    public float SourceWidth;
    public float SourceHeight;
    public float BarnDoorAngle;
    public float BarnDoorLength;
    public float LightFunctionConeAngle;
    public FPackageIndex SourceTexture;
    public FVector2D SourceTextureScale;
    public FVector2D SourceTextureOffset;

    public FRectLightSceneProxyDesc(FFastGeoArchive Ar) : base(Ar)
    {
        SourceWidth = Ar.Read<float>();
        SourceHeight = Ar.Read<float>();
        BarnDoorAngle = Ar.Read<float>();
        BarnDoorLength = Ar.Read<float>();
        LightFunctionConeAngle = Ar.Read<float>();
        SourceTexture = Ar.ReadFPackageIndex();
        SourceTextureScale = Ar.Read<FVector2D>();
        SourceTextureOffset = Ar.Read<FVector2D>();
    }
}
