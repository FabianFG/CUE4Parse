using CUE4Parse.Encryption.Aes;
using CUE4Parse.UE4.Exceptions;

namespace CUE4Parse.GameTypes.RL.Encryption.Aes;

public static class RocketLeagueAes
{
    private static readonly FAesKey DefaultKey = new(
    [
        0xC7, 0xDF, 0x6B, 0x13, 0x25, 0x2A, 0xCC, 0x71,
        0x47, 0xBB, 0x51, 0xC9, 0x8A, 0xD7, 0xE3, 0x4B,
        0x7F, 0xE5, 0x00, 0xB7, 0x7F, 0xA5, 0xFA, 0xB2,
        0x93, 0xE2, 0xF2, 0x4E, 0x6B, 0x17, 0xE7, 0x79
    ]);

    private static readonly FAesKey CoalescedKey = new(
    [
        0xD7, 0x8C, 0x32, 0x4A, 0x94, 0x42, 0x94, 0x3C,
        0x6D, 0x65, 0xCE, 0x98, 0x81, 0x85, 0x4C, 0x41,
        0x68, 0x99, 0x22, 0x0C, 0xC7, 0xA1, 0x46, 0x40,
        0x93, 0x9B, 0x96, 0x3C, 0x93, 0x2A, 0x6F, 0xAF
    ]);

    public static void DecryptCoalesced(byte[] inputData, out byte[] outputData)
    {
        outputData = inputData.Decrypt(CoalescedKey);
    }

    private static readonly HttpClient HttpClient = new();
    private static readonly FAesKey[] KeyList = LoadKeys();

    private static FAesKey[] LoadKeys()
    {
        try
        {
            // at the moment it's using this repo that gets updated every update
            var content = HttpClient
                .GetStringAsync("https://raw.githubusercontent.com/ShinyEmii/Toga-Files/refs/heads/master/aes.txt")
                .GetAwaiter()
                .GetResult();

            var keys = new List<FAesKey> { DefaultKey };

            foreach (var line in content.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
            {
                keys.Add(new FAesKey(Convert.FromBase64String(line.Trim())));
            }

            return keys.ToArray();
        }
        catch
        {
            return [DefaultKey];
        }
    }

    private static bool TryDecryptWithKey(byte[] inputData, FAesKey key, int checkSumDataOffset, int checkSumDataSize, bool upk, out byte[]? outputData)
    {
        outputData = null;

        try
        {
            outputData = inputData.Decrypt(key);
            return Validate(outputData.AsSpan(checkSumDataOffset), upk);
        }
        catch
        {
            return false;
        }
    }

    private static bool Validate(ReadOnlySpan<byte> span, bool upk)
    {
        if (!upk) return span[..4].SequenceEqual("RIFF"u8);

        bool bFullZero = !span.ContainsAnyExcept((byte)0);

        bool bCounting = true;
        if (span.Length > 1)
        {
            for (int i = 1; i < span.Length; i++)
            {
                if (span[i] != (byte) ((span[i - 1] + 1) % 255))
                {
                    bCounting = false;
                    break;
                }
            }
        }

        return bCounting || bFullZero;
    }

    public static bool Decrypt(byte[] inputData, int checkSumDataOffset, int checkSumDataSize, bool upk, out byte[] outputData)
    {
        var offset = upk ? checkSumDataOffset : 0;
        var readOffset = offset & ~0xF;
        var dataOffset = offset - readOffset;
        var original = inputData.AsSpan(readOffset, dataOffset == 0 ? 16 : 32);
        var test = new byte[original.Length];
        foreach (var key in KeyList)
        {
            original.CopyTo(test);
            test.DecryptInPlace(key);
            if (!Validate(test[dataOffset..], upk))
                continue;

            if (!TryDecryptWithKey(inputData, key, checkSumDataOffset, checkSumDataSize, upk, out var result))
                continue;

            outputData = result!;
            return true;
        }

        throw new InvalidAesKeyException("No valid decryption key found");
    }

    private static bool TryDecryptWithKeyCTR(byte[] inputData, FAesKey key, int checkSumDataOffset, int checkSumDataSize, ReadOnlySpan<byte> nonce)
    {
        try
        {
            inputData.AsSpan().CryptCtrInPlace(key, nonce);
            return Validate(inputData.AsSpan(checkSumDataOffset), true);
        }
        catch
        {
            return false;
        }
    }

    public static bool DecryptCTR(byte[] inputData, int checkSumDataOffset, int checkSumDataSize, ReadOnlySpan<byte> nonce, ref int keyIndex)
    {
        if (keyIndex >= 0 && keyIndex < KeyList.Length)
        {
            if (keyIndex >= 0 && keyIndex < KeyList.Length)
            {
                inputData.AsSpan().CryptCtrInPlace(KeyList[keyIndex], nonce);
            }
            return true;
        }

        var offset = checkSumDataOffset;
        var dataOffset = offset & 0xF;
        var original = inputData.AsSpan(offset, 16);
        var test = new byte[original.Length];
        var output = new byte[inputData.Length];
        for (int index = 0; index < KeyList.Length; index++)
        {
            FAesKey? key = KeyList[index];
            original.CopyTo(test);
            test.CryptCtrInPlace(key, nonce, (uint) checkSumDataOffset / 16, dataOffset);
            if (!Validate(test, true))
                continue;

            inputData.CopyTo(output);
            if (!TryDecryptWithKeyCTR(output, key, checkSumDataOffset, checkSumDataSize, nonce))
                continue;

            output.CopyTo(inputData);
            keyIndex = index;
            return true;
        }

        throw new InvalidAesKeyException("No valid CTR decryption key found");
    }
}
