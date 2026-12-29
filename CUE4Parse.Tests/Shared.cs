using CUE4Parse.Compression;
using CUE4Parse.FileProvider;
using CUE4Parse.FileProvider.Objects;
using CUE4Parse.UE4.Assets.Objects;
using CUE4Parse.UE4.Readers;

namespace CUE4Parse.Tests;

public class DummyGameFile(string path) : GameFile(path, 0)
{
    public override bool IsEncrypted => false;
    public override CompressionMethod CompressionMethod => CompressionMethod.None;

    public override byte[] Read(FByteBulkDataHeader? header = null) => throw new NotImplementedException();
    public override FArchive CreateReader(FByteBulkDataHeader? header = null) => throw new NotImplementedException();
}

public class DummyFileProvider : AbstractFileProvider
{
    public DummyFileProvider()
    {
        var files = new GameFileSet(PathComparer);
        files.Set(new DummyGameFile("ProjectName/ProjectName.uproject"));
        Files.AddFiles(files);
    }
}
