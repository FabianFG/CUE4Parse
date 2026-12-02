using CUE4Parse.UE4.Exceptions;
using CUE4Parse.UE4.Lua.Archives;
using CUE4Parse.UE4.Lua.Readers;
using CUE4Parse.UE4.Lua.Writers;

namespace CUE4Parse.GameTypes.DFHO.Mobile.Lua;

public static class DeltaForceMobileLua
{
    private static readonly FDeltaForceMobileLuaReader _luaReader = new();

    private static readonly Dictionary<byte, byte> _opcodeMapping = new byte[] { 0, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40, 41, 42, 43, 44, 45, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 46 }.ToOpcodeMapping();

    public static byte[] RestoreLuaBytecode(string name, byte[] data)
    {
        if (data.AsSpan() is not [0x1B, 0x4C, 0x75, 0x61, 0x53, 0 or 1, ..])
            return data;

        using var Ar = new FLua53Archive(name, data);
        var bytecode = data[5] == 1 ? _luaReader.ReadChunk(Ar, _opcodeMapping) : FLua53Reader.ReadLuaBytecode(Ar, _opcodeMapping);

        if (Ar.Position != Ar.Length)
            throw new ParserException(Ar, "Unexpected bytes after the Lua chunk");

        var header = bytecode.Header;
        header.Format = FLuaReader.LUAC_FORMAT;
        header.SizeTSize = 4;
        bytecode.Header = header;
        return new FLuaWriter53(bytecode).GetBuffer();
    }

    private sealed class FDeltaForceMobileLuaReader : FLua53Reader
    {
        protected override void ReadInstructions(FLua53Archive Ar, LuaFunction func, Dictionary<byte, byte>? opcodeMapping)
        {
            Ar.Read<int>();
            base.ReadInstructions(Ar, func, opcodeMapping);
        }
    }
}
