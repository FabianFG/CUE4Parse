using System.Numerics;
using System.Runtime.InteropServices;
using CommunityToolkit.HighPerformance;

namespace CUE4Parse.GameTypes.Tencent.RocoKingdomWorld.Encryption.Algorithms;

public class FConfigurableCryptoAlgorithmRC5 : IConfigurableCryptoAlgorithm
{
    private const uint P = 0xB7E15163;
    private const uint Q = 0x9E3779B9;
    private const int KeyCount = 26;

    public byte[] Decrypt(byte[] ciphertext, ReadOnlyMemory<byte> key, ulong cryptOffset = 0)
    {
        var output = new byte[ciphertext.Length];
        ciphertext.CopyTo(output);

        var keySchedule = (stackalloc uint[KeyCount]);
        GenerateKeySchedule(key.Span[..16], keySchedule);

        var data = output.AsSpan();
        for (int i = 0; i < ciphertext.Length; i += 16)
        {
            DecryptBlock(data.Slice(i, 16), keySchedule);
        }

        return output;
    }

    private static void GenerateKeySchedule(ReadOnlySpan<byte> key, Span<uint> keySchedule)
    {
        var keyInts = (stackalloc uint[4]);
        key.Cast<byte, uint>().CopyTo(keyInts);

        keySchedule[0] = P;
        for (int i = 1; i < keySchedule.Length; i++)
            keySchedule[i] = keySchedule[i - 1] + Q;

        var a = 0u;
        var b = 0u;
        var scheduleIndex = 0;
        var keyIndex = 0;

        for (int i = 0; i < 3 * keySchedule.Length; i++)
        {
            a = keySchedule[scheduleIndex] = BitOperations.RotateLeft(keySchedule[scheduleIndex] + a + b, 3);
            b = keyInts[keyIndex] = BitOperations.RotateLeft(keyInts[keyIndex] + a + b, (int) (a + b));

            scheduleIndex = (scheduleIndex + 1) % keySchedule.Length;
            keyIndex = (keyIndex + 1) % keyInts.Length;
        }
    }

    // fyi: this is nonstandard RC5, don't reuse
    private static void DecryptBlock(Span<byte> block, ReadOnlySpan<uint> keySchedule)
    {
        var ints = block.Cast<byte, uint>();

        for (int i = 25; i >= 2; i--)
        {
            var a = (i - 2) & 3;
            var b = (i - 1) & 3;
            ints[a] = BitOperations.RotateRight(ints[a] - keySchedule[i], (int)(ints[b] & 31)) ^ ints[b];
        }

        for (int i = 0; i < 4; i++)
            ints[i] -= keySchedule[i];
    }
}
