using CommunityToolkit.HighPerformance;

namespace CUE4Parse.GameTypes.Tencent.RocoKingdomWorld.Encryption.Algorithms;

public class FConfigurableCryptoAlgorithmXTEA : IConfigurableCryptoAlgorithm
{
    public byte[] Decrypt(byte[] ciphertext, ReadOnlyMemory<byte> key, ulong cryptOffset = 0)
    {
        var output = new byte[ciphertext.Length];
        ciphertext.CopyTo(output);

        Decrypt(output, key.Span[..16]);

        return output;
    }

    private static void Decrypt(Span<byte> data, ReadOnlySpan<byte> key)
    {
        const uint delta = 0x9E3779B9u;
        const int rounds = 32;

        var k = key.Cast<byte, uint>();

        for (int i = 0; i < data.Length; i += 8)
        {
            var block = data.Slice(i, 8).Cast<byte, uint>();

            var a = block[0];
            var b = block[1];
            var sum = unchecked(delta * rounds);

            for (int r = 0; r < rounds; r++)
            {
                b -= (((a << 4) ^ (a >> 5)) + a) ^ (sum + k[(int) ((sum >> 11) & 3)]);
                sum -= delta;
                a -= (((b << 4) ^ (b >> 5)) + b) ^ (sum + k[(int) (sum & 3)]);
            }

            block[0] = a;
            block[1] = b;
        }
    }
}
