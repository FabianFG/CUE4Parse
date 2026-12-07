using CUE4Parse.UE4.Exceptions;
using CUE4Parse.UE4.Readers;

namespace CUE4Parse.UE4.Objects.Engine;

public enum ESplineType : byte
{
    Unimplemented,
    LegacyTangent,
    Tangent
}

public struct FSpline : IUStruct
{
    public ESplineType Implementation;
    public FLegacyTangentSpline? LegacySpline;
    public FTangentSpline? Spline;

    public FSpline(FArchive Ar)
    {
        Implementation = Ar.Read<ESplineType>();

        switch (Implementation)
        {
            case ESplineType.Unimplemented:
                break;
            case ESplineType.LegacyTangent:
                LegacySpline = new FLegacyTangentSpline(Ar);
                break;
            case ESplineType.Tangent:
                Spline = new FTangentSpline(Ar);
                break;
            default:
                throw new ParserException(Ar, $"Unknown FSpline implementation {(byte) Implementation}");
        }
    }
}
