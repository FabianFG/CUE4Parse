using CUE4Parse.UE4.Objects.Core.Math;
using CUE4Parse.UE4.Readers;
using CUE4Parse.UE4.Versions;

namespace CUE4Parse.UE4.Objects.Engine;

public enum EInterpCurveMode : byte
{
    CIM_Linear,
    CIM_CurveAuto,
    CIM_Constant,
    CIM_CurveUser,
    CIM_CurveBreak,
    CIM_CurveAutoClamped,
    CIM_Unknown
}

public readonly struct FInterpCurvePoint<T>
{
    public readonly float InVal;
    public readonly T OutVal;
    public readonly T ArriveTangent;
    public readonly T LeaveTangent;
    public readonly EInterpCurveMode InterpMode;

    public FInterpCurvePoint(FArchive Ar, Func<T> readValue)
    {
        InVal = Ar.Read<float>();
        OutVal = readValue();
        ArriveTangent = readValue();
        LeaveTangent = readValue();
        InterpMode = Ar.Read<EInterpCurveMode>();
    }
}

public class FInterpCurve<T>
{
    public FInterpCurvePoint<T>[] Points;
    public bool bIsLooped;
    public float LoopKeyOffset;

    public FInterpCurve(FArchive Ar, Func<T> readValue)
    {
        Points = Ar.ReadArray(() => new FInterpCurvePoint<T>(Ar, readValue));
        if (Ar.Ver >= EUnrealEngineObjectUE4Version.INTERPCURVE_SUPPORTS_LOOPING)
        {
            bIsLooped = Ar.ReadBoolean();
            LoopKeyOffset = Ar.Read<float>();
        }
    }
}

public class FLegacyTangentSpline
{
    public FInterpCurve<FVector> PositionCurve;
    public FInterpCurve<FQuat> RotationCurve;
    public FInterpCurve<FVector> ScaleCurve;
    public FInterpCurve<float> ReparamTable;

    public FLegacyTangentSpline(FArchive Ar)
    {
        PositionCurve = new FInterpCurve<FVector>(Ar, () => new FVector(Ar));
        RotationCurve = new FInterpCurve<FQuat>(Ar, () => new FQuat(Ar));
        ScaleCurve = new FInterpCurve<FVector>(Ar, () => new FVector(Ar));
        ReparamTable = new FInterpCurve<float>(Ar, Ar.Read<float>);
    }
}
