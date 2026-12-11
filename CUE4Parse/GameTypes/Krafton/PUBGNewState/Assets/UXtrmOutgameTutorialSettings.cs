using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Objects.Engine;
using Newtonsoft.Json;

namespace CUE4Parse.GameTypes.Krafton.PUBGNewState.Assets;

public class UXtrmOutgameTutorialSettings : UDataAsset
{
    public FTutorialControlPreset? ControlPreset { get; internal set; }

    protected internal override void WriteJson(JsonWriter writer, JsonSerializer serializer)
    {
        base.WriteJson(writer, serializer);

        if (ControlPreset is not { } preset)
            return;

        writer.WritePropertyName(nameof(preset.PresetName));
        writer.WriteValue(preset.PresetName);
        writer.WritePropertyName(nameof(preset.ControlFlags));
        serializer.Serialize(writer, preset.ControlFlags);
    }
}

public sealed class FTutorialControlPreset(FAssetArchive Ar)
{
    public readonly string PresetName = Ar.ReadFString();
    public readonly bool[] ControlFlags = Ar.ReadArray(14, Ar.ReadBoolean);
}
