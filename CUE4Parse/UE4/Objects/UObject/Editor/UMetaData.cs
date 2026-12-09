using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Versions;
using Newtonsoft.Json;

namespace CUE4Parse.UE4.Objects.UObject.Editor;

/// <summary>
/// This class is typically editor only, but it's sometimes put in cooked assets, like for ShadowTrackerExtraEditor.
/// </summary>
public class UMetaData : Assets.Exports.UObject
{
    private Dictionary<FPackageIndex, Dictionary<FName, string>> ObjectMetaDataMap;
    private Dictionary<FName, string>? RootMetaDataMap;

    public override void Deserialize(FAssetArchive Ar, long validPos)
    {
        base.Deserialize(Ar, validPos);

        if (Ar.Ver <= EUnrealEngineObjectUE3Version.FIXED_PREFAB_SEQUENCES) // unknown remove date, present in Mirror's Edge(536)
        {
            Ar.ReadMap(() => (Ar.ReadFString(), Ar.ReadMap(() => (Ar.ReadFName(), Ar.ReadFString()))));
        }
        else
        {
            ObjectMetaDataMap = Ar.ReadMap(() => (new FPackageIndex(Ar), Ar.ReadMap(() => (Ar.ReadFName(), Ar.ReadFString()))));
        }

        if (FEditorObjectVersion.Get(Ar) >= FEditorObjectVersion.Type.RootMetaDataSupport)
        {
            RootMetaDataMap = Ar.ReadMap(() => (Ar.ReadFName(), Ar.ReadFString()));
        }
    }

    protected internal override void WriteJson(JsonWriter writer, JsonSerializer serializer)
    {
        base.WriteJson(writer, serializer);

        if (ObjectMetaDataMap is { Count: > 0 })
        {
            writer.WritePropertyName("ObjectMetaDataMap");
            serializer.Serialize(writer, ObjectMetaDataMap);
        }

        if (RootMetaDataMap is { Count: > 0 })
        {
            writer.WritePropertyName("RootMetaDataMap");
            serializer.Serialize(writer, RootMetaDataMap);
        }
    }
}
