using System.Buffers.Binary;
using CUE4Parse.UE4.Exceptions;
using CUE4Parse.UE4.IO;
using CUE4Parse.UE4.IO.Objects;
using CUE4Parse.UE4.Readers;
using CUE4Parse.UE4.Versions;

namespace CUE4Parse.Tests;

public class IoStoreTocVersionTests
{
    [Theory]
    [InlineData(EGame.GAME_UE5_LATEST)]
    [InlineData(EGame.GAME_UE6_0)]
    public void ReadsStoredIvCountFromTocRegardlessOfGame(EGame game)
    {
        using var archive = CreateToc(game, 514);
        var toc = new FIoStoreTocResource(archive);

        Assert.Equal(514, toc.EncryptionIVs.Length);
        Assert.Equal(2, toc.TocSectionsIVs.Length);
    }

    [Fact]
    public void RejectsMissingBlockIvs()
    {
        using var archive = CreateToc(EGame.GAME_UE6_0, 0);
        Assert.Throws<ParserException>(() => new FIoStoreTocResource(archive));
    }

    private static FByteArchive CreateToc(EGame game, uint ivCount)
    {
        const int blocks = 514;
        const int blockEntrySize = 12;
        var bytes = new byte[FIoStoreTocHeader.SIZE + blocks * blockEntrySize + (blocks + 2) * FIoStoreEncryptionIV.Size];
        FIoStoreTocHeader.TOC_MAGIC.CopyTo(bytes, 0);
        bytes[16] = (byte) EIoStoreTocVersion.EncryptedTocSections;
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(20), FIoStoreTocHeader.SIZE);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(28), blocks);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(32), blockEntrySize);
        bytes[80] = (byte) EIoContainerFlags.Encrypted;
        bytes[81] = (byte) EIoEncryptionMethod.AES_CTR;
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(104), ivCount);
        return new FByteArchive("version.utoc", bytes, new VersionContainer(game));
    }
}
