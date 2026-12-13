using CUE4Parse.UE4.Lua.Archives;
using CUE4Parse.UE4.Lua.Readers;
using CUE4Parse.UE4.Lua.Writers;
using CUE4Parse.UE4.Versions;

namespace CUE4Parse.GameTypes.ABI.UE4.Lua;

public class FABILua54Archive(string name, byte[] data, bool isMobile, VersionContainer? versions = null) : FLua54Archive(name, data, versions)
{
    private ReadOnlySpan<byte> Key => isMobile ? "opente"u8 : "hotbeaf\0"u8;

    public override T Read<T>()
    {
        if (typeof(T) == typeof(byte))
        {
            return (T) (object) (byte) (base.Read<byte>() ^ Key[0]);
        }

        return base.Read<T>();
    }

    public override byte[] ReadBytes(int length)
    {
        var data = base.ReadBytes(length);
        var key = Key;
        var prev = key[0];
        for (var i = 0; i < data.Length; i++)
        {
            data[i] ^= (byte) (key[i % key.Length] | prev);
            prev = data[i];
        }

        return data;
    }

    public override ulong ReadLuaInt()
    {
        ulong v = 0;
        while (true)
        {
            var b = base.Read<byte>(); // Not encrypted

            v = (v << 7) | (uint) (b & 0x7F);

            if ((b & 0x80) != 0)
                break;
        }

        return v;
    }
}

public static class ABILuaReader
{
    private const byte LuaVersion = 0x54;

    private static readonly byte[] _opcodeTable =
    [
        8, 3, 13, 74, 81, 76, 12, 67, 5, 7, 0, 1, 9, 14, 68, 20,
        18, 69, 15, 17, 75, 80, 79, 56, 57, 58, 59, 60, 61, 62, 63, 64,
        65, 34, 35, 36, 37, 38, 39, 40, 41, 42, 43, 44, 45, 46, 47, 48,
        49, 50, 51, 52, 53, 54, 55, 21, 22, 23, 24, 25, 26, 27, 28, 29,
        30, 31, 32, 33, 16, 6, 11, 66, 2, 10, 73, 19, 70, 4, 77, 72,
        71, 78, 82
    ];

    private static readonly byte[] _mobileOpcodeTable =
    [
        1, 4, 56, 58, 57, 59, 60, 62, 63, 61, 64, 65, 70, 75, 5, 2,
        16, 77, 8, 78, 69, 12, 20, 68, 14, 6, 9, 66, 81, 15, 74, 72,
        18, 19, 80, 76, 10, 73, 13, 71, 7, 79, 21, 22, 23, 24, 25, 26,
        27, 28, 29, 30, 31, 32, 33, 67, 34, 35, 36, 37, 38, 39, 40, 41,
        42, 43, 44, 45, 46, 47, 48, 49, 50, 51, 52, 53, 54, 55, 11, 0,
        3, 17, 82
    ];

    public static byte[] DecryptLuaBytecode(byte[] bytes, bool isMobile)
    {
        using var Ar = new FABILua54Archive("ABILua", bytes, isMobile);
        var bytecode = new LuaBytecode
        {
            Header = ReadHeader(Ar),
            MainFunc = FLua54Reader.ReadFunction(Ar)
        };
        MapOpcodes(bytecode.MainFunc, isMobile);
        return new FLuaWriter54(bytecode).GetBuffer();
    }

    private static void MapOpcodes(LuaFunction function, bool isMobile)
    {
        var table = isMobile ? _mobileOpcodeTable : _opcodeTable;
        var code = function.Code;
        for (var i = 0; i < code.Length; i += 4)
        {
            var opcode = table[code[i] & 0x7F];
            code[i] = (byte) ((code[i] & 0x80) | opcode);

            // Mobile MMBIN, MMBINI and MMBINK use event IDs starting at 9 instead of 6
            if (isMobile && opcode is 46 or 47 or 48)
                code[i + 3] -= 3;
        }

        foreach (var proto in function.Protos)
        {
            MapOpcodes(proto, isMobile);
        }
    }

    private static LuaHeader ReadHeader(FABILua54Archive Ar)
    {
        Ar.ReadBytes(4); // Custom magic
        Ar.Read<byte>(); // Custom version
        var format = Ar.Read<byte>();
        Ar.ReadBytes(6); // Obfuscated luacData
        var instructionSize = Ar.Read<byte>();
        var integerSize = Ar.Read<byte>();
        var numberSize = Ar.Read<byte>();
        Ar.ReadBytes(8); // Obfuscated luacInt
        Ar.ReadBytes(8); // Obfuscated luacNum
        var closure = Ar.Read<byte>();

        return new LuaHeader
        {
            Signature = FLuaReader.LUA_SIGNATURE,
            Version = LuaVersion,
            Format = format,
            LuacData = FLuaReader.LUAC_DATA,
            InstructionSize = instructionSize,
            IntegerSize = integerSize,
            NumberSize = numberSize,
            LuacInt = FLuaReader.LUAC_INT,
            LuacNum = FLuaReader.LUAC_NUM,
            Closure = closure
        };
    }
}
