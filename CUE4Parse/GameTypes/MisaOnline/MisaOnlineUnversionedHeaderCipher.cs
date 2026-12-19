using System.Globalization;
using System.Text.Json;

namespace CUE4Parse.GameTypes.MisaOnline;

internal static class MisaOnlineUnversionedHeaderCipher
{
    internal const string OptionName = "MisaOnline.NewUnversionedHeaders";
    private static readonly Lazy<Dictionary<string, ulong>> Seeds = new(LoadSeeds);

    internal static bool HasSeed(string typeName) => Seeds.Value.ContainsKey(typeName);

    internal static ulong GetSeed(string typeName, string archiveName, long position)
    {
        if (!Seeds.Value.TryGetValue(typeName, out var seed))
            throw new InvalidDataException($"Misa Online header seed is missing for {typeName} at {archiveName}:{position}");
        return seed;
    }

    private static Dictionary<string, ulong> LoadSeeds()
    {
        var path = Environment.GetEnvironmentVariable("MISA_ONLINE_HEADER_SEEDS");
        if (string.IsNullOrWhiteSpace(path))
        {
            path = Path.Combine(AppContext.BaseDirectory, "misa-header-seeds-42ab7891.json");
            if (!File.Exists(path))
                path = Path.Combine(AppContext.BaseDirectory, "misa-header-seeds-9ee477f8.json");
        }
        if (!File.Exists(path))
            throw new FileNotFoundException("Misa Online header seeds are required. Set MISA_ONLINE_HEADER_SEEDS to their path.", path);

        using var document = JsonDocument.Parse(File.ReadAllBytes(path));
        var root = document.RootElement;
        if (root.GetProperty("build").GetString() is not ("9ee477f8" or "42ab7891"))
            throw new InvalidDataException("Misa Online header seeds are for a different build.");
        var seeds = new Dictionary<string, ulong>(StringComparer.Ordinal);
        foreach (var entry in root.GetProperty("seeds").EnumerateObject())
        {
            var hex = entry.Value.GetString() ?? throw new InvalidDataException($"Missing seed for {entry.Name}");
            seeds.Add(entry.Name, ulong.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        }
        return seeds;
    }

    // The 0.5.22695 FUnversionedHeader reader uses a per-UStruct seed and a
    // four-round byte Feistel before interpreting each normal UE fragment.
    internal static ushort DecodeFragment(ushort stored, ulong seed, int fragmentIndex)
    {
        if (seed == 0)
            return stored;

        var stream = FragmentStream(seed, fragmentIndex);
        var low = (byte) stored;
        var high = (byte) (stored >> 8);
        for (var shift = 24; shift >= 0; shift -= 8)
        {
            var keyByte = (byte) (stream >> shift);
            var total = high + keyByte;
            var value = (byte) (((total * 0xB5) & 0xFF) ^ (total >> 3));
            value = (byte) (value + (keyByte >> 1));
            (low, high) = (high, (byte) (value ^ low));
        }
        return (ushort) (low | high << 8);
    }

    private static ulong FragmentStream(ulong seed, int fragmentIndex)
    {
        var value = unchecked(seed + (ulong) (fragmentIndex + 1) * 0xE859327FC7ABFAEDUL);
        value ^= value >> 31;
        value = unchecked(value * 0x6476A9DDC603E7D5UL);
        value ^= value >> 29;
        value = unchecked(value * 0xC76AA7E8250E3B7BUL);
        return value ^ value >> 32;
    }

    internal static uint ZeroMask(ulong seed, ushort firstFragment, int wordIndex)
    {
        if (seed == 0)
            return 0;
        var value = unchecked(seed + ((ulong) firstFragment << 40) +
            (ulong) (wordIndex + 1) * 0xD24228735D1D16DDUL);
        value ^= value >> 31;
        value = unchecked(value * 0x6476A9DDC603E7D5UL);
        value ^= value >> 29;
        value = unchecked(value * 0xC76AA7E8250E3B7BUL);
        return (uint) ((value >> 48) ^ (value >> 16));
    }
}
