using CUE4Parse.UE4;
using CUE4Parse.UE4.Assets.Objects;
using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Objects.UObject;
using CUE4Parse.UE4.Versions;

namespace CUE4Parse.GameTypes.SMG.UE4.Assets.Objects;

public class FActorReference : IUStruct
{
    public bool bIsAlias;
    public string ActorName;
    public byte Type;
    public byte SelectedType;
    public FStructFallback LegacyValue;

    public FActorReference(FAssetArchive Ar, UStruct? struc)
    {
        if (Ar.Game < GAME_UE4_0)
        {
            LegacyValue = new FStructFallback(Ar, struc);
            return;
        }

        bIsAlias = Ar.ReadBoolean();
        ActorName = Ar.ReadFString();
        Type = Ar.Read<byte>();
        SelectedType = Ar.Read<byte>();
    }
}

public class FCoverReference : FActorReference
{
    public int SlotIdx;

    public FCoverReference(FAssetArchive Ar, UStruct? struc) : base(Ar, struc?.Super?.Load<UStruct>())
    {
        if (Ar.Game < GAME_UE4_0)
        {
            SlotIdx = Ar.Read<int>();
            if (Ar.Ver < EUnrealEngineObjectUE3Version.REMOVED_DIR_COVERREF)
            {
                // dummy serialize direction
                var HelloIAmAUselessInt = Ar.Read<int>();
            }
        }
    }
}
