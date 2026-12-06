using CUE4Parse.UE4.Assets.Objects;
using CUE4Parse.UE4.Assets.Objects.Properties;
using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Exceptions;
using CUE4Parse.UE4.Objects.UObject;

namespace CUE4Parse.GameTypes.CinderCity.Assets;

internal static class FCinderCityAssetPathList
{
    private const ushort SingleSoftObjectPathFragment = 0x0300;
    private const int MinimumRowSize = 30; // FName, fragment, two FNames, empty FString length.

    internal static Dictionary<FName, FStructFallback> ReadRows(FAssetArchive Ar)
    {
        var count = Ar.Read<int>();
        if (count < 0 || count > (Ar.Length - Ar.Position) / MinimumRowSize)
            throw new ParserException(Ar, $"Invalid AssetPathList row count {count}");

        var rows = new Dictionary<FName, FStructFallback>(count);
        for (var i = 0; i < count; i++)
        {
            var rowName = Ar.ReadFName();
            if (Ar.Read<ushort>() != SingleSoftObjectPathFragment)
                throw new ParserException(Ar, $"Unexpected AssetPathList row fragment at index {i}");

            var valueStart = Ar.Position;
            var path = new FSoftObjectPath(Ar);
            // The cooked package omits the row struct, so this property name is descriptive.
            var property = new FPropertyTag(
                "AssetPath", "SoftObjectProperty", (int) (Ar.Position - valueStart), 0,
                null, false, null, new SoftObjectProperty(path));
            rows.Add(rowName, new FStructFallback([property]));
        }

        return rows;
    }
}
