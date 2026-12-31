using System.Numerics;
using CUE4Parse.Encryption.Aes;
using CUE4Parse.GameTypes.ABI.UE4.Lua;
using CUE4Parse.UE4.Exceptions;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Versions;
using CUE4Parse.UE4.VirtualFileSystem;
using CUE4Parse.Utils;

namespace CUE4Parse.GameTypes.ABI.Encryption.SM4;

public static class ABIDecryption
{
    public static readonly string[] encryptedFiles = ["ini", "lua", "uasset", "umap"];

    private static readonly byte[] _iniDecryptKey = [0x97, 0x67, 0x87, 0xDE, 0xEA, 0x18, 0x47, 0x0D, 0xA8, 0x07, 0x90, 0xB6, 0x45, 0x27, 0x23, 0x14];

    private static readonly byte[] _uassetDecryptKey37 = [0x43, 0x23, 0x07, 0x67, 0x19, 0xAB, 0xAC, 0xEF, 0xFE, 0x3C, 0xB3, 0xA8, 0x71, 0x57, 0x12, 0x40];
    private static readonly byte[] _uassetDecryptKey38 = [0x3C, 0x17, 0x08, 0xD5, 0xBD, 0x80, 0xD8, 0x15, 0x62, 0x37, 0xDD, 0x59, 0x15, 0x1C, 0x28, 0xA8];
    private static readonly byte[] _uassetDecryptKey39 = [0xDF, 0x2E, 0xBD, 0x77, 0xDE, 0xAB, 0xDC, 0x56, 0xC2, 0x29, 0xD6, 0xD9, 0xA4, 0x99, 0xA8, 0xAC];
    private static readonly byte[] _uassetDecryptKey3A = [0xE5, 0x0D, 0x9F, 0x97, 0x0B, 0x1B, 0x48, 0xF2, 0x45, 0x95, 0x9C, 0x35, 0x01, 0x05, 0xEF, 0xC3];
    private static readonly byte[] _uassetDecryptKey3B = [0x57, 0xDD, 0x28, 0x73, 0xEC, 0xA6, 0x36, 0x7A, 0x83, 0xE3, 0x16, 0x89, 0x06, 0x6B, 0xFD, 0x12];

    #region Mobile
    private static readonly byte[] _pakInfoMobileKey87 = [0x44, 0x23, 0x07, 0x67, 0x19, 0xAB, 0xBC, 0xAF, 0xFE, 0x3C, 0xB3, 0xA8, 0x71, 0x57, 0x12, 0x40];
    private static readonly byte[] _pakInfoMobileKey88 = [0xAB, 0x35, 0xA6, 0x17, 0xC7, 0x38, 0xA9, 0x1A, 0x8B, 0x3A, 0xAB, 0xDD, 0x10, 0x81, 0xF2, 0x63];
    private static readonly byte[] _pakInfoMobileKey89 = [0x92, 0xEC, 0x5C, 0xCD, 0x7D, 0x84, 0xF5, 0xA4, 0xD7, 0x86, 0x36, 0xA7, 0xD9, 0x0C, 0x7D, 0xAF];
    private static readonly byte[] _pakInfoMobileKey8A = [0xE2, 0xB7, 0x28, 0x99, 0xCC, 0x7B, 0xEC, 0x5D, 0x0C, 0x3F, 0xEE, 0x5F, 0xD0, 0x7F, 0xB2, 0x61];

    private static readonly byte[] _pakIndexMobileKey = [0xF3, 0x7F, 0x02, 0xC1, 0x8B, 0x29, 0x5E, 0x5B, 0xC9, 0x8C, 0xA3, 0xD6, 0x38, 0x97, 0x0B, 0xEC];

    private static readonly byte[] _iniDecryptMobileKey45 = [0x0D, 0x46, 0xCB, 0x87, 0x0B, 0x4B, 0x4C, 0x4D, 0x30, 0xB3, 0xF0, 0x72, 0xDA, 0x5C, 0x1D, 0x1C];
    private static readonly byte[] _iniDecryptMobileKey46 = [0x01, 0x23, 0x45, 0x67, 0x89, 0xAB, 0xCD, 0xEF, 0xFE, 0xDC, 0xBA, 0x98, 0x76, 0x54, 0x32, 0x10];

    private static readonly byte[] _uassetDecryptMobileKey38 = [0x43, 0x23, 0x07, 0x67, 0x19, 0xAB, 0xAC, 0xEE, 0xFE, 0x3C, 0xB3, 0xAB, 0x71, 0x58, 0x12, 0x40];
    private static readonly byte[] _uassetDecryptMobileKey39 = [0x43, 0x23, 0x07, 0x67, 0x19, 0xAB, 0xAC, 0xF0, 0xFE, 0x3C, 0xB3, 0xAC, 0x71, 0x58, 0x12, 0x40];
    private static readonly byte[] _uassetDecryptMobileKey3A = [0xF6, 0xA5, 0xD8, 0x49, 0xF8, 0x69, 0xDA, 0x0D, 0xBC, 0x2D, 0x1B, 0x8C, 0xFD, 0x6E, 0xDE, 0x4F];
    private static readonly byte[] _uassetDecryptMobileKey3B = [0x7C, 0x8A, 0x3A, 0xAB, 0xDD, 0x4E, 0x81, 0x30, 0xA1, 0x8F, 0x3E, 0xEE, 0x5F, 0xD0, 0x02, 0x73];
    private static readonly byte[] _uassetDecryptMobileKey3C = [0xB7, 0x03, 0x35, 0xA6, 0x17, 0xC7, 0x38, 0xA9, 0x1A, 0x4C, 0xFB, 0x6C, 0x9F, 0x4E, 0xBF, 0x30];

    // UALauncher/PackageFileSummary.lua
    private static readonly FAesKey _packageFileSummaryDecryptMobileKey10003 = new("0xA48636E51889BB6BDB8BBD2E9F1043B425D445B627D647B868D988BA2B71E253");
    private static readonly FAesKey _packageFileSummaryDecryptMobileKey10006 = new("0x90654634A5D887BA2B9C4B7DEE5FD080F16211C031641346F528990A7BAD1E8F");
    private static readonly FAesKey _packageFileSummaryDecryptMobileKey10009 = new("0x2EF7681749F92B9C0DFB6C1B8C3CAD1ECD7CED9D0E7FF061D242F2E6D4064CFB");
    private static readonly FAesKey _packageFileSummaryDecryptMobileKey10011 = new("0xDA581485B728990AB9EC9B0C3FB021920374E455C637E7EE9D4DBE2FA04FC031");
    #endregion

    private static readonly byte[] _uassetMagic = [0xc1, 0x83, 0x2a, 0x9e, 0xf9, 0xff, 0xff, 0xff];
    private const int UassetMagicLength = 8;

    public static byte[] ABIDecrypt(byte[] bytes, int beginOffset, int count, bool isIndex, IAesVfsReader reader, object? customData = null)
    {
        if (bytes.Length < beginOffset + count)
            throw new IndexOutOfRangeException("beginOffset + count is larger than the length of bytes");
        if (count % 16 != 0)
            throw new ArgumentException("count must be a multiple of 16");

        var output = new byte[count];
        Buffer.BlockCopy(bytes, beginOffset, output, 0, count);

        if (isIndex)
        {
            if (reader.Game is GAME_ArenaBreakoutMobile)
            {
                Sm4Helper.Decrypt(ref output, _pakIndexMobileKey, SM4Mode.None, SboxMode.None);
            }
            else
            {
                if (reader.AesKey == null)
                    throw new NullReferenceException("reader.AesKey");

                Sm4Helper.Decrypt(ref output, reader.AesKey.Key, SM4Mode.A, SboxMode.None);
            }

            return output;
        }

        for (var i = 0; i < count; i++)
        {
            if (output[i] != 0 && output[i] != 0x93)
                output[i] ^= 0x93;
        }

        return output;
    }

    public static byte[] AbiDecryptPackageSummary(byte[] bytes)
    {
        var magic = BitConverter.ToUInt32(bytes);
        var encryptedLength = BitConverter.ToUInt16(bytes, 6);

        if ((magic & 0xFFFF0000) == 0x00010000)
        {
            var key = magic switch
            {
                0x00010003 => _packageFileSummaryDecryptMobileKey10003,
                0x00010006 => _packageFileSummaryDecryptMobileKey10006,
                0x00010009 => _packageFileSummaryDecryptMobileKey10009,
                0x00010011 => _packageFileSummaryDecryptMobileKey10011,
                _ => throw new ParserException($"Missing package key for 0x{magic:X8} (encryption is not supported).")
            };

            var result = (byte[]) bytes.Clone();
            result.DecryptInPlace(UassetMagicLength, encryptedLength, key);
            _uassetMagic.CopyTo(result, 0);
            return result;
        }

        // For PC base is 0x03000000, for mobile 0x04000000
        (byte[] currentKey, SM4Mode mode, SboxMode sboxMode) = magic switch
        {
            0x03000337 or 0x04000337 => (_uassetDecryptKey37, SM4Mode.C, SboxMode.Mode37),
            0x03000338 => (_uassetDecryptKey38, SM4Mode.C, SboxMode.Mode38),
            0x03000339 => (_uassetDecryptKey39, SM4Mode.D, SboxMode.Mode39),
            0x0300033A => (_uassetDecryptKey3A, SM4Mode.E, SboxMode.Mode3A),
            0x0300033B => (_uassetDecryptKey3B, SM4Mode.F, SboxMode.Mode3B),

            0x04000338 => (_uassetDecryptMobileKey38, SM4Mode.C, SboxMode.Mode38Mobile),
            0x04000339 => (_uassetDecryptMobileKey39, SM4Mode.C, SboxMode.Mode39Mobile),
            0x0400033A => (_uassetDecryptMobileKey3A, SM4Mode.MobileD, SboxMode.Mode3AMobile),
            0x0400033B => (_uassetDecryptMobileKey3B, SM4Mode.B, SboxMode.Mode37),
            0x0400033C => (_uassetDecryptMobileKey3C, SM4Mode.MobileD, SboxMode.Mode39Mobile),
            _ => throw new ParserException($"FilePackageSummary magic is different 0x{magic:X} (encryption is not supported)")
        };

        var unencryptedLength = encryptedLength + UassetMagicLength;
        var output = new byte[bytes.Length];
        Buffer.BlockCopy(_uassetMagic, 0, output, 0, UassetMagicLength);
        Buffer.BlockCopy(bytes, unencryptedLength, output, unencryptedLength, bytes.Length - unencryptedLength);

        var encryptedBlock = new byte[encryptedLength];
        Buffer.BlockCopy(bytes, UassetMagicLength, encryptedBlock, 0, encryptedLength);

        Sm4Helper.Decrypt(ref encryptedBlock, currentKey, mode, sboxMode);

        Buffer.BlockCopy(encryptedBlock, 0, output, UassetMagicLength, encryptedLength);
        return output;
    }

    public static byte[] AbiDecryptIni(byte[] bytes, EGame game)
    {
        if (bytes.Length < 8)
            throw new ArgumentException("ini file must be at least 8 bytes", nameof(bytes));
        if (bytes is not [0x1b, _, 0x55, ..])
            return bytes;

        var encryptionVersion = bytes[3];
        (byte[] key, SM4Mode mode) = encryptionVersion switch
        {
            0x41 when game is GAME_ArenaBreakoutInfinite => (_iniDecryptKey, SM4Mode.A),

            0x45 when game is GAME_ArenaBreakoutMobile => (_iniDecryptMobileKey45, SM4Mode.None),
            0x46 when game is GAME_ArenaBreakoutMobile => (_iniDecryptMobileKey46, SM4Mode.MobileF),
            _ => throw new ParserException($"Unknown ABI SM4 mode: 0x{encryptionVersion:X2}")
        };

        var iniLength = BitConverter.ToInt32(bytes, 4);
        var length = iniLength.Align(16);

        var output = new byte[length];
        Buffer.BlockCopy(bytes, 8, output, 0, length);
        Sm4Helper.Decrypt(ref output, key, mode, SboxMode.None);

        return iniLength != length ? output.SubByteArray(iniLength) : output;
    }

    public static byte[] AbiDecryptLua(byte[] bytes, EGame game)
    {
        if (bytes.Length < 12)
            throw new ArgumentException("Lua file must be at least 12 bytes", nameof(bytes));

        var magic = BitConverter.ToUInt32(bytes);
        if (magic != 0x4d41551b)
            return bytes;

        return ABILuaReader.DecryptLuaBytecode(bytes, game is GAME_ArenaBreakoutMobile);
    }

    public static void DecryptAbiMobilePakInfo(byte[] data, uint tag)
    {
        var (key, sbox) = tag switch
        {
            0x87 => (_pakInfoMobileKey87, SboxMode.None),
            0x88 => (_pakInfoMobileKey88, SboxMode.None),
            0x89 => (_pakInfoMobileKey89, SboxMode.None),
            0x8A => (_pakInfoMobileKey8A, SboxMode.Mode3AMobile),
            _ => throw new ParserException($"Unknown Arena Breakout Mobile pak tag: 0x{tag:X}. Encryption is not supported.")
        };

        Sm4Helper.Decrypt(ref data, key, SM4Mode.B, sbox);
    }

    public static long DecodeIndexInfo(ulong encoded, ulong finalXor)
        => (long) (BitOperations.RotateRight(encoded ^ 0xD72CAC4E59907DA0UL, 23) ^ finalXor);

    public static FSHAHash DecodeIndexHash(Span<byte> hash)
    {
        var key = 0xC360A0B3AC0A1368UL;
        for (var index = 0; index < hash.Length; index++)
        {
            hash[index] ^= (byte) (key >> ((index & 7) * 8));
            key = BitOperations.RotateLeft(key, 7);
        }

        return new FSHAHash(hash);
    }
}
