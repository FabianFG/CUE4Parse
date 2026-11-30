using System.Collections.Concurrent;

namespace CUE4Parse.GameTypes.MisaOnline;

internal static class MisaOnlineUnversionedPropertyIndex
{
    private static readonly ConcurrentDictionary<int, int[]> SourceIndices = new();

    public static int[] GetSourceIndices(int propertyCount) => SourceIndices.GetOrAdd(propertyCount, CreateSourceIndices);

    private static int[] CreateSourceIndices(int count)
    {
        // The game assigns each property a deterministic shuffled slot in its unversioned schema.
        var slots = new int[count];
        for (var i = 0; i < count; i++)
            slots[i] = i;

        unchecked
        {
            ulong state = (ulong) count * 0xF3806919639CC53BUL ^ 0x79981627BEC4F3D5UL;
            for (var remaining = count; remaining > 1; remaining--)
            {
                var value = state + 0x4BE3A20E04E3EA3BUL;
                value ^= value >> 31;
                value *= 0x6476A9DDC603E7D5UL;
                value ^= value >> 29;
                value *= 0xC76AA7E8250E3B7BUL;

                var random = (uint) (value >> 32);
                var chosen = (int) (((ulong) remaining * random) >> 32);
                state = value ^ random;
                (slots[remaining - 1], slots[chosen]) = (slots[chosen], slots[remaining - 1]);
            }
        }

        var unchanged = true;
        for (var i = 0; i < count; i++)
            unchanged &= slots[i] == i;
        if (unchanged && count > 0)
            for (var i = 0; i < count; i++)
                slots[i] = (i + 1) % count;

        var sourceIndices = new int[count];
        for (var sourceIndex = 0; sourceIndex < count; sourceIndex++)
            sourceIndices[slots[sourceIndex]] = sourceIndex;
        return sourceIndices;
    }
}
