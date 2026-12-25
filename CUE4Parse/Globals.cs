global using static CUE4Parse.UE4.Versions.EGame;
global using static CUE4Parse.CUE4ParseLog;
global using UECompression = CUE4Parse.Compression.Compression;

using System.Diagnostics.CodeAnalysis;

namespace CUE4Parse;

[SuppressMessage("ReSharper", "ConvertToConstant.Global")]
[SuppressMessage("ReSharper", "FieldCanBeMadeReadOnly.Global")]
public static class Globals
{
    public static bool LogVfsMounts = true;
    public static bool FatalObjectSerializationErrors = false;
    public static bool WarnMissingImportPackage = true;
}
