using System.Runtime.InteropServices;
using CUE4Parse.UE4.Readers;
using CUE4Parse.UE4.Versions;

namespace CUE4Parse.UE4.Objects.Engine;

[StructLayout(LayoutKind.Sequential)]
public struct FKnot
{
    public float Value;
    public uint Multiplicity;
}

public class FBSpline<T> : FSplineInterface
{
    public T[] Values;
    public FKnot[] PairKnots;
    public bool bIsClosedLoop;
    public bool bClampEnds;

    public FBSpline(FArchive Ar, Func<T> readValue) : base(Ar)
    {
        Values = Ar.ReadArray(readValue);
        PairKnots = Ar.ReadArray<FKnot>();
        bIsClosedLoop = Ar.ReadBoolean();
        bClampEnds = Ar.ReadBoolean();
    }
}

public class FPolyBezierSpline<T> : FBSpline<T>
{
    public float LoopKnotDelta = 1f;

    public FPolyBezierSpline(FArchive Ar, Func<T> readValue) : base(Ar, readValue)
    {
        if (FFortniteMainBranchObjectVersion.Get(Ar) >= FFortniteMainBranchObjectVersion.Type.SplineComponentReparameterizeOnLoad)
            LoopKnotDelta = Ar.Read<float>();
    }
}
