using CUE4Parse.UE4.Assets;
using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Versions;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace CUE4Parse.UE4.Objects.UObject;

[Flags]
public enum EStateFlags : uint
{
    Editable    = 1 << 0,
    Auto        = 1 << 1,
    Simulated   = 1 << 2,
}

[SkipObjectRegistration]
public class UState : UStruct
{
    public ulong ProbeMask;
    public ulong IgnoreMask;
    [JsonConverter(typeof(StringEnumConverter))]
    public EStateFlags StateFlags;
    public short LabelTableOffset;
    private ushort _isUE3;
    public Dictionary<FName, FPackageIndex /*UFunction*/> FuncMapLegacy;

    public override void Deserialize(FAssetArchive Ar, long validPos)
    {
        base.Deserialize(Ar, validPos);
        if (Ar.Game >= GAME_UE4_0) return;
        _isUE3 = 1;

        if (Ar.Ver < EUnrealEngineObjectUE3Version.REDUCED_PROBEMASK_REMOVED_IGNOREMASK)
        {
            ProbeMask = Ar.Read<ulong>();
            IgnoreMask = Ar.Read<ulong>();
        }
        else
        {
            ProbeMask = Ar.Read<uint>();
        }

        LabelTableOffset = Ar.Read<short>();
        StateFlags = Ar.Read<EStateFlags>();
        if (Ar.Ver > EUnrealEngineObjectUE3Version.MovedFriendlyNameToUFunction)
        {
            FuncMapLegacy = Ar.ReadMap(Ar.ReadFName, () => new FPackageIndex(Ar));
        }

        if (Ar.Game is GAME_Mars)
        {
            CustomGameData = Ar.ReadMap(Ar.Read<uint>, () => new FPackageIndex(Ar));
        }
    }

    protected internal override void WriteJson(JsonWriter writer, JsonSerializer serializer)
    {
        base.WriteJson(writer, serializer);

        if (_isUE3 == 0) return;

        writer.WritePropertyName(nameof(ProbeMask));
        writer.WriteValue(ProbeMask);

        writer.WritePropertyName(nameof(IgnoreMask));
        writer.WriteValue(IgnoreMask);

        writer.WritePropertyName(nameof(LabelTableOffset));
        writer.WriteValue(LabelTableOffset);

        writer.WritePropertyName(nameof(StateFlags));
        writer.WriteValue(StateFlags);

        if (FuncMapLegacy is { Count: > 0 })
        {
            writer.WritePropertyName(nameof(FuncMapLegacy));
            serializer.Serialize(writer, FuncMapLegacy);
        }
    }
}
