namespace CUE4Parse_Conversion.Options;

public readonly struct ExportDirectories
{
    public string? RawDataDirectory { get; init; }
    public string? PropertiesDirectory { get; init; }
    public string? TextureDirectory { get; init; }
    public string? AudioDirectory { get; init; }
    public string? CodeDirectory { get; init; }
    public string? ModelDirectory { get; init; }
}
