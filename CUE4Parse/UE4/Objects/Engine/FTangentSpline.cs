using CUE4Parse.UE4.Objects.Core.Math;
using CUE4Parse.UE4.Objects.UObject;
using CUE4Parse.UE4.Readers;

namespace CUE4Parse.UE4.Objects.Engine;

public enum EMappingRangeSpace : byte
{
    Normalized,
    Parent
}

public class FChildSpline
{
    public EMappingRangeSpace MappingRangeSpace;
    public TInterval<float> MappingRange;
    public FSplineInterface Spline;

    public FChildSpline(FArchive Ar)
    {
        MappingRangeSpace = Ar.Read<EMappingRangeSpace>();
        MappingRange = Ar.Read<TInterval<float>>();
        Spline = FSplineInterface.ReadSpline(Ar);
    }
}

public class FMultiSpline : FSplineInterface
{
    public FTangentBezierSpline<FVector> Spline;
    public Dictionary<FName, FChildSpline> Children;

    public FMultiSpline(FArchive Ar) : base(Ar)
    {
        Spline = new FTangentBezierSpline<FVector>(Ar, () => new FVector(Ar));
        Children = Ar.ReadMap(Ar.ReadFName, () => new FChildSpline(Ar));
    }
}

public class FTangentSpline : FMultiSpline
{
    public int ReparamStepsPerSegment;

    public FTangentSpline(FArchive Ar) : base(Ar)
    {
        ReparamStepsPerSegment = Ar.Read<int>();
    }
}
