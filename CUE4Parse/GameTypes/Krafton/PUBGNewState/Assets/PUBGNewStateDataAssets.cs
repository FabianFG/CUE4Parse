using CUE4Parse.UE4.Assets.Exports.Animation;
using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Objects.Engine;
using Newtonsoft.Json;

namespace CUE4Parse.GameTypes.Krafton.PUBGNewState.Assets;

public class UAnimNotify_SpawnParticleCrate : UAnimNotify;
public class UWhitezoneMissionCondition : UDataAsset;
public class UInGameMissionDataAsset : UDataAsset;
public class UEventMissionItemDataAsset : UDataAsset;
public class UWeaponAttachmentItemDataAsset : UDataAsset;
public class UWeaponAttachmentBulletDataAsset : UDataAsset;
public class UBPBoostItemDataAsset : UDataAsset;
public class USpawnVehicleItemDataAsset : UDataAsset;
public class UVehicleSpecialEffectData : UDataAsset;
public class UWeaponItemDataAsset : UDataAsset;
public class UDroneItemDataAsset : UWeaponItemDataAsset;
public class UDeployableItemDataAsset : UWeaponItemDataAsset;
public class UThrowableItemDataAsset : UWeaponItemDataAsset;
public class UMeleeItemDataAsset : UWeaponItemDataAsset;
public class NSFactionDataAsset : UDataAsset;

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
