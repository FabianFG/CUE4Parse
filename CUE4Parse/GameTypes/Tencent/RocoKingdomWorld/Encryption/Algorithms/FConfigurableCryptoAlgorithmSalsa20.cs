using System.Reflection;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Parameters;

namespace CUE4Parse.GameTypes.Tencent.RocoKingdomWorld.Encryption.Algorithms;

public class FConfigurableCryptoAlgorithmSalsa20 : IConfigurableCryptoAlgorithm
{
#pragma warning disable IDE1006
    private static readonly FieldInfo? engineState = typeof(Salsa20Engine).GetField(nameof(engineState), BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo? index = typeof(Salsa20Engine).GetField(nameof(index), BindingFlags.NonPublic | BindingFlags.Instance);
#pragma warning restore IDE1006

    private static void Decrypt(ReadOnlySpan<byte> encrypted, Span<byte> decrypted, ReadOnlySpan<byte> key, ulong cryptOffset)
    {
        var engine = new Salsa20Engine();

        var iv = "\0\0\0\0\0\0\0\0"u8;
        if (key.Length == 32 + 8)
            iv = key.Slice(32, 8);

        engine.Init(false, new ParametersWithIV(new KeyParameter(key), iv));

        if (cryptOffset != 0)
        {
            if (engineState == null)
                throw new NullReferenceException("Salsa20Engine engineState is null");

            if (index == null)
                throw new NullReferenceException("Salsa20Engine index is null");

            uint[] state = (uint[]) engineState.GetValue(engine)!;

            var blockOffset = cryptOffset >> 6;
            var blockIndex = cryptOffset & 0x3F;

            state[8] = (uint) blockOffset;
            state[9] = (uint) (blockOffset >> 32);

            if (blockIndex != 0)
            {
                engine.ReturnByte(0); // get one byte so that the keystream gets generated
                index.SetValue(engine, (int) blockIndex);
            }
        }

        engine.ProcessBytes(encrypted, decrypted);
    }

    public byte[] Decrypt(byte[] ciphertext, ReadOnlyMemory<byte> key, ulong cryptOffset)
    {
        var output = new byte[ciphertext.Length];
        Decrypt(ciphertext, output, key.Span, cryptOffset);
        return output;
    }
}
