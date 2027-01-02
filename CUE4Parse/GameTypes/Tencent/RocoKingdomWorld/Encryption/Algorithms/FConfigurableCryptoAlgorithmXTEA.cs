using Berrysoft.XXTea;

namespace CUE4Parse.GameTypes.Tencent.RocoKingdomWorld.Encryption.Algorithms;

public class FConfigurableCryptoAlgorithmXTEA : IConfigurableCryptoAlgorithm
{
    public byte[] Decrypt(byte[] ciphertext, ReadOnlyMemory<byte> key, ulong cryptOffset = 0)
        => new XTeaCryptor().Decrypt(ciphertext, key.Span);
}
