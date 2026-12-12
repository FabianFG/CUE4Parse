using System.Security.Cryptography;
using System.Text;
using CUE4Parse.UE4.Pak;
using CUE4Parse.UE4.Pak.Objects;
using CUE4Parse.UE4.Readers;
using CUE4Parse.UE4.Versions;

namespace CUE4Parse.Tests;

public class ResurgencePakTests
{
    private static readonly byte[] Payload = "sample payload"u8.ToArray();

    [Theory]
    [InlineData(EGame.GAME_TheDivisionResurgence, null, "fallback.txt", "fallback.txt")]
    [InlineData(EGame.GAME_TheDivisionResurgence, "first.txt", "other.txt", "first.txt")]
    [InlineData(EGame.GAME_TheDivisionResurgence, "first.txt", null, "first.txt")]
    [InlineData(EGame.GAME_UE4_27, "standard.txt", null, "standard.txt")]
    [InlineData(EGame.GAME_UE5_7, "standard.txt", null, "standard.txt")]
    public void MountAndExtractUsesFirstPopulatedDirectory(
        EGame game, string? primary, string? secondary, string expected)
    {
        var bytes = BuildPak(game, primary, secondary);
        using var reader = new PakFileReader(new FByteArchive("sample.pak", bytes, new VersionContainer(game)));
        reader.Mount(StringComparer.Ordinal);

        var file = Assert.Single(reader.Files);
        Assert.Equal($"Content/{expected}", file.Key);
        Assert.Equal(Payload, reader.Extract(Assert.IsType<FPakEntry>(file.Value)));
    }

    private static void WriteString(BinaryWriter writer, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        writer.Write(bytes.Length + 1);
        writer.Write(bytes);
        writer.Write((byte) 0);
    }

    private static byte[] DirectoryIndex(string? name)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(name == null ? 0 : 1);
        if (name != null)
        {
            WriteString(writer, "Content/");
            writer.Write(1);
            WriteString(writer, name);
            writer.Write(0); // first encoded entry
        }
        return stream.ToArray();
    }

    // One uncompressed file, with independently addressable directory indexes.
    private static byte[] BuildPak(EGame game, string? primary, string? secondary)
    {
        using var stream = new MemoryStream();
        using var pak = new BinaryWriter(stream);
        pak.Write(0L);
        pak.Write((long) Payload.Length);
        pak.Write((long) Payload.Length);
        pak.Write(0); // uncompressed
        pak.Write(SHA1.HashData(Payload));
        pak.Write(new byte[5]); // flags and block size
        pak.Write(Payload);

        using var buffer = new MemoryStream();
        using var index = new BinaryWriter(buffer);
        void WriteDescriptor(byte[] data)
        {
            index.Write(1);
            index.Write(stream.Position);
            index.Write(data.LongLength);
            index.Write(SHA1.HashData(data));
            pak.Write(data);
        }

        WriteString(index, "../../../");
        index.Write(1);
        index.Write(0L); // path hash seed
        WriteDescriptor(new byte[4]); // empty path hash table
        WriteDescriptor(DirectoryIndex(primary));
        if (game == EGame.GAME_TheDivisionResurgence)
        {
            if (secondary != null)
                WriteDescriptor(DirectoryIndex(secondary));
            else
                index.Write(0); // explicitly absent
        }
        index.Write(12); // encoded entry length
        index.Write(0xC0000000u); // 32-bit offset and size
        index.Write(0);
        index.Write(Payload.Length);
        index.Write(0); // no non-encoded entries

        var offset = stream.Position;
        var data = buffer.ToArray();
        pak.Write(data);
        pak.Write(new byte[17]); // key GUID and encryption flag
        pak.Write(0x5A6F12E1u);
        pak.Write(game == EGame.GAME_UE4_27 ? 11 : 12);
        pak.Write(offset);
        pak.Write(data.LongLength);
        pak.Write(SHA1.HashData(data));
        pak.Write(new byte[160]); // compression names
        return stream.ToArray();
    }
}
