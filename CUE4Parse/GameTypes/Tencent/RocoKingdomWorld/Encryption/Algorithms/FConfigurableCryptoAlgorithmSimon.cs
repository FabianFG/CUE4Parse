using System.Numerics;
using System.Runtime.CompilerServices;
using CommunityToolkit.HighPerformance;

namespace CUE4Parse.GameTypes.Tencent.RocoKingdomWorld.Encryption.Algorithms;

public class FConfigurableCryptoAlgorithmSimon : IConfigurableCryptoAlgorithm
{
    public byte[] Decrypt(byte[] ciphertext, ReadOnlyMemory<byte> key, ulong cryptOffset = 0)
    {
        var output = new byte[ciphertext.Length];
        ciphertext.CopyTo(output);

        Decrypt(output, key.Span[..16]);

        return output;
    }

    private const int RoundKeyCount = 68;

    private static void GenerateKeySchedule(ReadOnlySpan<byte> key, Span<ulong> rk)
    {
        const ulong z2 = 0x7369F885192C0EF5UL;

        var k = key.Cast<byte, ulong>();
        rk[0] = k[0];
        rk[1] = k[1];

        for (int i = 2; i < RoundKeyCount; i++)
        {
            var prev = rk[i - 1];
            var zBit = (z2 >> ((i - 2) % 62)) & 1UL;
            rk[i] = rk[i - 2]
                    ^ BitOperations.RotateRight(prev, 3)
                    ^ BitOperations.RotateRight(prev, 4)
                    ^ 0xFFFFFFFFFFFFFFFCUL
                    ^ zBit;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong RoundFunction(ulong x) =>
        (BitOperations.RotateLeft(x, 1)
         & BitOperations.RotateLeft(x, 8))
        ^ BitOperations.RotateLeft(x, 2);

    private static void Decrypt(Span<byte> data, ReadOnlySpan<byte> key)
    {
        var rk = (stackalloc ulong[RoundKeyCount]);
        GenerateKeySchedule(key, rk);

        for (int i = 0; i < data.Length; i += 16)
        {
            var block = data.Slice(i, 16).Cast<byte, ulong>();
            var x = block[0];
            var y = block[1];

            for (int r = 64; r >= 0; r -= 2)
            {
                x ^= RoundFunction(y) ^ rk[r + 1];
                y ^= RoundFunction(x) ^ rk[r];
            }

            block[0] = x;
            block[1] = y;
        }
    }
}
