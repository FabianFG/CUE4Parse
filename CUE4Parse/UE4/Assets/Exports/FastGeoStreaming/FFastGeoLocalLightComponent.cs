namespace CUE4Parse.UE4.Assets.Exports.FastGeoStreaming;

public class FFastGeoRectLightComponent : FFastGeoLocalLightComponent
{
    public FFastGeoRectLightComponent(FFastGeoArchive Ar) : base(Ar)
    {
        SceneProxy = new FRectLightSceneProxyDesc(Ar);
    }
}

public class FFastGeoSpotLightComponent : FFastGeoPointLightComponentBase
{
    public FFastGeoSpotLightComponent(FFastGeoArchive Ar) : base(Ar)
    {
        SceneProxy = new FSpotLightSceneProxy(Ar);
    }
}

public class FFastGeoPointLightComponent(FFastGeoArchive Ar) : FFastGeoPointLightComponentBase(Ar);

public class FFastGeoPointLightComponentBase : FFastGeoLocalLightComponent
{
    public FFastGeoPointLightComponentBase(FFastGeoArchive Ar) : base(Ar)
    {
        SceneProxy = new FPointLightSceneProxyDesc(Ar);
    }
}

public class FFastGeoLocalLightComponent : FFastGeoComponent
{
    public bool bAffectsWorld;
    public bool bSourceComponentIsVisible;
    public FLocalLightSceneProxyDesc? SceneProxy;

    public FFastGeoLocalLightComponent(FFastGeoArchive Ar) : base(Ar)
    {
        bAffectsWorld = Ar.ReadBoolean();
        bSourceComponentIsVisible = Ar.ReadBoolean();
    }
}
