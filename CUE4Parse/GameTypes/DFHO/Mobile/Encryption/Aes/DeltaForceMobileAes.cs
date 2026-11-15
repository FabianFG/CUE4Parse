using System.Security.Cryptography;
using System.Text;
using CUE4Parse.Encryption.Aes;
using CUE4Parse.UE4.VirtualFileSystem;
using CUE4Parse.Utils;
using AesProvider = CUE4Parse.Encryption.Aes.Aes;

namespace CUE4Parse.GameTypes.DFHO.Mobile.Encryption.Aes;

public static class DeltaForceMobileAes
{
    public static byte[] DeltaForceMobileDecrypt(byte[] bytes, int beginOffset, int count, bool isIndex, IAesVfsReader reader, object? customData = null)
    {
        if (bytes.Length < beginOffset + count)
            throw new IndexOutOfRangeException("beginOffset + count is larger than the length of bytes");
        if (count % 16 != 0)
            throw new ArgumentException("count must be a multiple of 16");

        // the submitted key only serves GUIDs the keychain lacks
        var stored = (DeltaForceMobileKeychain.Keys.GetValueOrDefault(reader.EncryptionKeyGuid) ?? reader.AesKey)?.Key
            ?? throw new NullReferenceException("reader.AesKey");

        // the per-pak key mixes in the GUID as EGuidFormats.Digits, which FGuid.ToString() emits
        var digest = SHA1.HashData(Encoding.ASCII.GetBytes(reader.EncryptionKeyGuid.ToString()));

        var effective = new byte[32];
        for (var i = 0; i < 32; i++)
            effective[i] = (byte) (stored[i] ^ digest[i % 20]);

        var output = AesProvider.Decrypt(bytes, beginOffset, count, new FAesKey(effective));

        // not latched from the index like DeltaForceAes, a failed key trial would poison the latch
        TensorUtils.Xor(output.AsSpan(), SHA1.HashData(effective)[10]);

        return output;
    }
}
