using CUE4Parse.UE4.Exceptions;
using CUE4Parse.UE4.Objects.Core.Math;
using CUE4Parse.UE4.Readers;

namespace CUE4Parse.UE4.Objects.Engine;

public enum EOutOfBoundsHandlingMode : byte
{
    Zero,
    Constant,
    Cycle
}

public static class FSplineTypeId
{
    public static uint Generate(string implName, string valueTypeName)
    {
        return ((Hash(implName) & 0xFFFF) << 16) | (Hash(valueTypeName) & 0xFFFF);
    }

    private static uint Hash(string value)
    {
        var result = 2166136261u;
        foreach (var c in value)
        {
            result ^= c;
            result = unchecked(result * 16777619u);
        }
        return result;
    }
}

public abstract class FSplineInterface
{
    private static readonly Dictionary<uint, Func<FArchive, FSplineInterface>> Factories = CreateFactories();

    public int Version;
    public uint TypeId;
    public EOutOfBoundsHandlingMode PreInfinityMode;
    public EOutOfBoundsHandlingMode PostInfinityMode;

    protected FSplineInterface(FArchive Ar)
    {
        Version = Ar.Read<int>();
        TypeId = Ar.Read<uint>();
        PreInfinityMode = Ar.Read<EOutOfBoundsHandlingMode>();
        PostInfinityMode = Ar.Read<EOutOfBoundsHandlingMode>();
    }

    public static FSplineInterface ReadSpline(FArchive Ar)
    {
        var position = Ar.Position;
        Ar.Position += sizeof(int);
        var typeId = Ar.Read<uint>();
        Ar.Position = position;

        if (!Factories.TryGetValue(typeId, out var factory))
            throw new ParserException(Ar, $"Unknown spline type id 0x{typeId:X8}");

        return factory(Ar);
    }

    private static Dictionary<uint, Func<FArchive, FSplineInterface>> CreateFactories()
    {
        var factories = new Dictionary<uint, Func<FArchive, FSplineInterface>>
        {
            [FSplineTypeId.Generate("MultiSpline.TangentBezier", "Vector")] = Ar => new FMultiSpline(Ar)
        };
        AddFactories(factories, "Float", Ar => Ar.Read<float>());
        AddFactories(factories, "Double", Ar => Ar.Read<double>());
        AddFactories(factories, "Vector", Ar => new FVector(Ar));
        AddFactories(factories, "Quat", Ar => new FQuat(Ar));
        return factories;
    }

    private static void AddFactories<T>(Dictionary<uint, Func<FArchive, FSplineInterface>> factories, string valueTypeName, Func<FArchive, T> readValue)
    {
        factories[FSplineTypeId.Generate("TangentBezier", valueTypeName)] = Ar => new FTangentBezierSpline<T>(Ar, () => readValue(Ar));
        factories[FSplineTypeId.Generate("PolyBezier", valueTypeName)] = Ar => new FPolyBezierSpline<T>(Ar, () => readValue(Ar));
        foreach (var implName in new[] { "BSpline", "BSpline1", "BSpline2", "BSpline3" })
            factories[FSplineTypeId.Generate(implName, valueTypeName)] = Ar => new FBSpline<T>(Ar, () => readValue(Ar));
    }
}
