using CUE4Parse.UE4.Readers;

namespace CUE4Parse.UE4.Objects.Engine;

public enum ETangentMode : byte
{
    LegacyAuto,
    LegacyAutoClamped,
    User,
    Broken,
    LegacyLinear,
    Constant,
    Auto,
    AutoClamped,
    Linear,
    Unknown
}

public class FTangentBezierSpline<T> : FSplineInterface
{
    public FPolyBezierSpline<T> Spline;
    public float Tension;
    public ETangentMode[] TangentModes;
    public bool bStationaryEndpoint;

    public FTangentBezierSpline(FArchive Ar, Func<T> readValue) : base(Ar)
    {
        Spline = new FPolyBezierSpline<T>(Ar, readValue);
        Tension = Ar.Read<float>();
        TangentModes = Ar.ReadArray<ETangentMode>();
        bStationaryEndpoint = Ar.ReadBoolean();
    }
}
