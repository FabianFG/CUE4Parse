using CUE4Parse.UE4.Crypto;

namespace CUE4Parse.GameTypes.Tencent.RocoKingdomWorld.Encryption.Algorithms;

public class FConfigurableCryptoAlgorithmChaCha20 : IConfigurableCryptoAlgorithm
{
    private static void Decrypt(ReadOnlySpan<byte> encrypted, Span<byte> decrypted, ReadOnlySpan<byte> key,
        ulong cryptOffset)
    {
        var iv = "\0\0\0\0\0\0\0\0\0\0\0\0"u8;
        if (key.Length == 32 + 12)
            iv = key.Slice(32, 12);

        var engine = new ChaChaEngine(key, iv);
        encrypted.CopyTo(decrypted);
        engine.ProcessBytes(decrypted, (long)cryptOffset);
    }

    public byte[] Decrypt(byte[] ciphertext, ReadOnlyMemory<byte> key, ulong cryptOffset = 0)
    {
        var output = new byte[ciphertext.Length];
        Decrypt(ciphertext, output, key.Span, cryptOffset);
        return output;
    }
}
