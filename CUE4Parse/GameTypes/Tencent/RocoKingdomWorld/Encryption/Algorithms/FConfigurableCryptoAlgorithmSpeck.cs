using System.Numerics;
using CommunityToolkit.HighPerformance;

namespace CUE4Parse.GameTypes.Tencent.RocoKingdomWorld.Encryption.Algorithms;

public class FConfigurableCryptoAlgorithmSpeck : IConfigurableCryptoAlgorithm
{
    private const int Rounds = 32;

    public byte[] Decrypt(byte[] ciphertext, ReadOnlyMemory<byte> key, ulong cryptOffset = 0)
    {
        var output = new byte[ciphertext.Length];
        ciphertext.CopyTo(output);

        Decrypt(output, key.Span[..16]);

        return output;
    }

    // fyi: this is nonstandard Speck, don't reuse
    private static void Decrypt(Span<byte> data, ReadOnlySpan<byte> key)
    {
        Span<ulong> roundKeys = stackalloc ulong[32];

        var keySpan = key.Cast<byte, ulong>();
        var b = keySpan[0];
        var a = keySpan[1];

        roundKeys[0] = a;

        for (var i = 0; i < Rounds - 1; i++)
        {
            b = (b + BitOperations.RotateRight(a, 8)) ^ (ulong) i;
            a = BitOperations.RotateLeft(b, 3) ^ a;
            roundKeys[i + 1] = a;
        }

        var span = data.Cast<byte, ulong>();
        for (var offset = 0; offset < span.Length; offset += 2)
        {
            var right = span[offset + 1];
            var left = span[offset];
            for (var i = Rounds - 1; i >= 0; i--)
            {
                right = BitOperations.RotateRight(right ^ left, 3);
                left = BitOperations.RotateLeft((left ^ roundKeys[i]) - right, 8);
            }

            span[offset + 1] = right;
            span[offset] = left;
        }
    }
}
