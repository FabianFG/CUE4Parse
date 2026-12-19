using CUE4Parse.UE4;
using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Objects.Core.Math;
using CUE4Parse.UE4.Objects.UObject;

namespace CUE4Parse.UE4.Objects.RelativeBodyAnimInfo;

public enum ERelativeBodyNodeConstraintType : byte
{
    Full = 0,
    Normal = 1,
    InPlane = 2
}

public readonly struct FRelativeBodyNodeData
{
    public readonly FName BoneName;
    public readonly FTransform LocalOffsetTfm;
    public readonly bool bForceFixed;
    public readonly bool bAttachBone;
    public readonly bool bAllowScale;
    public readonly bool bForceUndamped;
    public readonly bool bForceGlobal;

    public FRelativeBodyNodeData(FAssetArchive Ar)
    {
        BoneName = Ar.ReadFName();
        LocalOffsetTfm = new FTransform(Ar);

        var bitField = Ar.Read<byte>();
        bForceFixed = (bitField & 0x01) != 0;
        bAttachBone = (bitField & 0x02) != 0;
        bAllowScale = (bitField & 0x04) != 0;
        bForceUndamped = (bitField & 0x08) != 0;
        bForceGlobal = (bitField & 0x10) != 0;
    }
}

public readonly struct FRelativeBodyEdgeNodeData(FAssetArchive Ar)
{
    public readonly sbyte NodeIndex = Ar.Read<sbyte>();
    public readonly bool bPelvisOffsetAnchor = (Ar.Read<byte>() & 0x01) != 0;
}

public readonly struct FRelativeBodyPairData(FAssetArchive Ar)
{
    public readonly ERelativeBodyNodeConstraintType ConstraintType = Ar.Read<ERelativeBodyNodeConstraintType>();
    public readonly FVector PlaneNormal = Ar.Read<FVector>();
}

public readonly struct FRelativeBodyGraphData(FAssetArchive Ar) : IUStruct
{
    public readonly uint UID = Ar.Read<uint>();
    public readonly FRelativeBodyNodeData[] Nodes = Ar.ReadArray(() => new FRelativeBodyNodeData(Ar));
    public readonly FRelativeBodyPairData[] Edges = Ar.ReadArray(() => new FRelativeBodyPairData(Ar));
    public readonly FRelativeBodyEdgeNodeData[] EdgeNodes = Ar.ReadArray(() => new FRelativeBodyEdgeNodeData(Ar));
}
