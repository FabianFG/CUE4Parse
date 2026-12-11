using System.Resources;
using Newtonsoft.Json;

namespace CUE4Parse.GameTypes.Krafton;

public static class PUBGNames
{
    private static readonly Lazy<Dictionary<string, string>> _names = new(() => Load("PUBGNameHashMap.json"));

    public static string Restore(string name) => _names.Value.GetValueOrDefault(name, name);

    internal static Dictionary<string, string> Load(string fileName)
    {
        using var stream = typeof(PUBGNames).Assembly.GetManifestResourceStream($"CUE4Parse.Resources.{fileName}") ?? throw new MissingManifestResourceException($"Couldn't find {fileName} in Embedded Resources");
        using var reader = new StreamReader(stream);
        return JsonConvert.DeserializeObject<Dictionary<string, string>>(reader.ReadToEnd()) ?? [];
    }
}

public static class PUBGNewStateNames
{
    private static readonly Dictionary<string, string> _names = PUBGNames.Load("PUBGNewStateNameHashMap.json");

    public static string Restore(string name) => _names.GetValueOrDefault(name, name);
}
