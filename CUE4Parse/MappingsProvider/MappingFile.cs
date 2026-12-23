using CUE4Parse.MappingsProvider.Jmap;
using CUE4Parse.MappingsProvider.Usmap;

namespace CUE4Parse.MappingsProvider;

public static class MappingFile
{
    public static bool IsSupported(string path) =>
        path.EndsWith(".usmap", StringComparison.OrdinalIgnoreCase) ||
        path.EndsWith(".jmap", StringComparison.OrdinalIgnoreCase) ||
        path.EndsWith(".jmap.gz", StringComparison.OrdinalIgnoreCase);

    public static ITypeMappingsProvider CreateProvider(string path) => path switch
    {
        _ when path.EndsWith(".jmap", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".jmap.gz", StringComparison.OrdinalIgnoreCase) => new JmapTypeMappingsProvider(path),
        _ => new FileUsmapTypeMappingsProvider(path, StringComparer.Ordinal)
    };
}
