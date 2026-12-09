using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Versions;

namespace CUE4Parse.UE4.Objects.UObject;

public struct FStateFrame : IUStruct
{
    public FPackageIndex Node;
    public FPackageIndex StateNode;
    public FPushedState[] StateStack;
    public ulong ProbeMask;
    public int LatentAction;
    public int Offset;

    public FStateFrame(FAssetArchive Ar)
    {
        if (Ar.Ver >= EUnrealEngineObjectUE3Version.Release51)
        {
            Node = new FPackageIndex(Ar);
            StateNode = new FPackageIndex(Ar);
        }
        else
        {
            var oldClass = Ar.Read<int>(); // FPackageIndex - OldClass
            if (oldClass != 0)
            {
                Ar.Position += sizeof(int); // int - iOldNode
            }
        }

        if (Ar.Ver < EUnrealEngineObjectUE3Version.Release52)
        {
            Ar.Position += sizeof(int); // FPackageIndex - Tmp
        }

        if (Ar.Ver < EUnrealEngineObjectUE3Version.REDUCED_PROBEMASK_REMOVED_IGNOREMASK)
        {
            ProbeMask = Ar.Read<ulong>();
        }
        else
        {
            ProbeMask = (ulong) Ar.Read<int>();
        }

        if (Ar.Ver >= EUnrealEngineObjectUE3Version.REDUCED_STATEFRAME_LATENTACTION_SIZE)
        {
            LatentAction = Ar.Read<short>();
        }
        else if (Ar.Ver >= EUnrealEngineObjectUE3Version.Release55)
        {
            LatentAction = Ar.Read<int>();
        }

        if (Ar.Ver >= EUnrealEngineObjectUE3Version.AddedStateStackToUStateFrame)
        {
            StateStack = Ar.ReadArray(() => new FPushedState(Ar));
        }

        if (Node is { IsNull: false })
        {
            Offset = Ar.Read<int>();
        }
    }
}

public struct FPushedState
{
    public FPackageIndex State;
    public FPackageIndex Node;
    public int Offset;

    public FPushedState(FAssetArchive Ar)
    {
        State = new FPackageIndex(Ar);
        Node = new FPackageIndex(Ar);
        Offset = Ar.Read<int>();
    }
}
