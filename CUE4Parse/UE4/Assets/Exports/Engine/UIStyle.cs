using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Objects.UObject;
using CUE4Parse.UE4.Versions;
using Newtonsoft.Json;

namespace CUE4Parse.UE4.Assets.Exports.Engine;

public class UUIRoot : UObject;

public class UUIStyle : UUIRoot
{
    public Dictionary<FPackageIndex, FPackageIndex> StateDataMap;

    public override void Deserialize(FAssetArchive Ar, long validPos)
    {
        base.Deserialize(Ar, validPos);
        if (Ar.Ver < EUnrealEngineObjectUE3Version.CHANGED_UISTATES)
        {
            // previously this map was a UClass* to UIStyle_Data map
            StateDataMap = Ar.ReadMap(() => new FPackageIndex(Ar), () => new FPackageIndex(Ar));
        }
        else
        {
            StateDataMap = Ar.ReadMap(() => new FPackageIndex(Ar), () => new FPackageIndex(Ar));
        }
    }

    protected internal override void WriteJson(JsonWriter writer, JsonSerializer serializer)
    {
        base.WriteJson(writer, serializer);
        writer.WritePropertyName(nameof(StateDataMap));
        serializer.Serialize(writer, StateDataMap);
    }
}

public class UUISkin : UUIRoot
{
    public Dictionary<FGuid, FGuid>? OldWidgetStyleMap;
    public Dictionary<FName, FUIMouseCursor>? CursorMap;

    public override void Deserialize(FAssetArchive Ar, long validPos)
    {
        base.Deserialize(Ar, validPos);
        if (Ar.Ver < EUnrealEngineObjectUE3Version.REFACTORED_UISKIN)
        {
            OldWidgetStyleMap = Ar.ReadMap(Ar.Read<FGuid>, Ar.Read<FGuid>);
        }

        if (Ar.Ver >=EUnrealEngineObjectUE3Version.ADDED_CURSOR_MAP)
        {
            CursorMap = Ar.ReadMap(Ar.ReadFName, () => new FUIMouseCursor(Ar));
        }
    }

    protected internal override void WriteJson(JsonWriter writer, JsonSerializer serializer)
    {
        base.WriteJson(writer, serializer);
        writer.WritePropertyName(nameof(OldWidgetStyleMap));
        serializer.Serialize(writer, OldWidgetStyleMap);
        writer.WritePropertyName(nameof(CursorMap));
        serializer.Serialize(writer, CursorMap);
    }

    public struct FUIMouseCursor(FAssetArchive Ar)
    {
        public FName CursorStyle = Ar.ReadFName();
        public FPackageIndex Cursor = new(Ar);
    }
}
