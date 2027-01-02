namespace CUE4Parse.GameTypes.Tencent.RocoKingdomWorld.Encryption;

internal interface IConfigurableCryptoAlgorithm
{
    public byte[] Decrypt(byte[] ciphertext, ReadOnlyMemory<byte> key, ulong cryptOffset = 0);
    public byte[] DecryptChunked(byte[] ciphertext, ReadOnlyMemory<byte> key, ulong cryptOffset = 0) => Decrypt(ciphertext, key, cryptOffset);
}
