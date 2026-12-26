using CUE4Parse.Compression;
using CUE4Parse.FileProvider.Objects;
using CUE4Parse.UE4.Assets.Objects;
using CUE4Parse.UE4.Readers;

namespace CUE4Parse.Tests;

public class GameFileSetTests
{
    private sealed class PathFile : GameFile
    {
        public PathFile(string path) : base(path, 0) { }
        public PathFile(string folder, string name) : base(folder, name, 0) { }
        public void Rename(string folder, string name) => SetPath(folder, name);

        public override bool IsEncrypted => false;
        public override CompressionMethod CompressionMethod => CompressionMethod.None;
        public override byte[] Read(FByteBulkDataHeader? header = null) => throw new NotSupportedException();
        public override FArchive CreateReader(FByteBulkDataHeader? header = null) => throw new NotSupportedException();
    }

    [Fact]
    public void ExtensionIsEmptyWithoutDot()
    {
        Assert.Equal("uasset", new PathFile("Game/Content/A.uasset").Extension);
        Assert.Equal("", new PathFile("Game/Content/NoExtension").Extension);
        Assert.False(new PathFile("Game/Content/uasset").IsUePackage);
    }

    [Fact]
    public void LeadingSlashIsIgnored()
    {
        var file = new PathFile("/Data/WorldMapMeta/A.json");
        var set = new GameFileSet(1, StringComparer.OrdinalIgnoreCase);
        set.Set(file);

        Assert.Same(file, set["Data/WorldMapMeta/A.json"]);
        Assert.Same(file, set["/data/worldmapmeta/a.json"]);
        Assert.Equal(GameFilePathComparer.OrdinalIgnoreCase.GetHashCode(file), GameFilePathComparer.OrdinalIgnoreCase.GetHashCode("Data/WorldMapMeta/A.json"));
    }

    [Fact]
    public void ShareFoldersMakesAFolderOneString()
    {
        var a = new PathFile("Game/Content/A.uasset");
        var b = new PathFile("Game/Content/B.uasset");
        var set = new GameFileSet(2, StringComparer.Ordinal);
        set.Set(a);
        set.Set(b);
        Assert.NotSame(a.Folder, b.Folder);

        set.ShareFolders();
        Assert.Same(a.Folder, b.Folder);
        Assert.Same(b, set["Game/Content/B.uasset"]);
    }

    [Fact]
    public void PathCanOnlyBeSetOnce()
    {
        var unnamed = new PathFile("");
        unnamed.Rename("Game/", "A.uasset");
        Assert.Equal("Game/A.uasset", unnamed.Path);
        Assert.Throws<InvalidOperationException>(() => unnamed.Rename("Game/", "B.uasset"));
        Assert.Throws<InvalidOperationException>(() => new PathFile("Game/A.uasset").Rename("", "B.uasset"));
    }

    [Fact]
    public void FindsFilesByPathWithoutStoringIt()
    {
        var folder = "Game/Content/Maps/";
        var map = new PathFile(folder, "Map.umap");
        var root = new PathFile("Root.ini");
        var set = new GameFileSet(2, StringComparer.OrdinalIgnoreCase);
        set.Set(map);
        set.Set(root);

        Assert.Equal("Game/Content/Maps/Map.umap", map.Path);
        Assert.Equal("Game/Content/Maps", map.Directory);
        Assert.Same(folder, map.Folder);
        Assert.Same(map, set["game/content/maps/MAP.umap"]);
        Assert.Same(root, set["root.ini"]);
        Assert.False(set.ContainsKey("Game/Content/Map.umap"));
        Assert.False(set.ContainsKey("Game/Content/Maps/Map.uasset"));

        // a name holding a folder is split like a path
        Assert.Equal("Game/Content/", new PathFile("Game/", "Content/Map.umap").Folder);

        // same path: the last file wins, like dictionary[path] = file
        var newer = new PathFile("Game/Content/Maps/map.umap");
        set.Set(newer);
        Assert.Equal(2, set.Count);
        Assert.Same(newer, set["Game/Content/Maps/Map.umap"]);
    }

    [Fact]
    public void CaseSensitiveComparerIsKept()
    {
        var set = new GameFileSet(1, StringComparer.Ordinal);
        set.Set(new PathFile("Game/Map.umap"));
        Assert.True(set.ContainsKey("Game/Map.umap"));
        Assert.False(set.ContainsKey("game/map.umap"));
    }
}
