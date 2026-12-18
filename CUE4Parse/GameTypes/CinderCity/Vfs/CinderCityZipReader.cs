using System.IO.Compression;
using CUE4Parse.Compression;
using CUE4Parse.FileProvider.Objects;
using CUE4Parse.GameTypes.CinderCity.FileProvider.Objects;
using CUE4Parse.GameTypes.CinderCity.Readers;
using CUE4Parse.UE4.Assets.Objects;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.VirtualFileSystem;
using CUE4Parse.Utils;

namespace CUE4Parse.GameTypes.CinderCity.Vfs;

public sealed class CinderCityZipReader : AbstractAesVfsReader
{
    private readonly ZipArchive _archive;
    private StringComparer? _mountedComparer;

    public override long Length { get; set; }
    public override string MountPoint { get; protected set; }
    public override bool HasDirectoryIndex => true;
    public override FGuid EncryptionKeyGuid => default;
    public override bool IsEncrypted => false;

    public CinderCityZipReader(FCinderCityArchive Ar) : base(Ar.Name, Ar.Versions)
    {
        Length = Ar.Length + FCinderCityArchive.HeaderSize;
        var name = System.IO.Path.GetFileNameWithoutExtension(Name);
        MountPoint = name switch
        {
            // These need special handling but for the rest name is enough (if we want to be accurate to the game)
            "WorldMapMeta" => "/Data/WorldMapMeta/",
            "ConfigDataValheim" => "/DataValheim/Config/",
            _ => $"/{name}/"
        };
        CompressionMethods = [CompressionMethod.None, CompressionMethod.Custom];
        _archive = new ZipArchive(new BufferedStream(Ar, 65536), ZipArchiveMode.Read);
    }

    public override void Mount(StringComparer pathComparer)
    {
        if (_mountedComparer == pathComparer)
            return;

        var files = new Dictionary<string, GameFile>(_archive.Entries.Count, AliasComparer(pathComparer.ToComparison()));
        foreach (var entry in _archive.Entries)
        {
            var path = entry.FullName.Replace('\\', '/');
            if (path.Length == 0 || path.EndsWith('/') || path.StartsWith('/') || path.Contains(':'))
                continue;
            if (path.Contains("..") && path.Split('/').Contains(".."))
                continue;

            var alias = MountPoint + path;
            files[alias] = new FCinderCityZipEntry(this, alias, entry);
        }

        Files = files;
        EncryptedFileCount = files.Count;
        bDecrypted = true;
        _mountedComparer = pathComparer;
    }

    // VFS aliases start with '/', while FModel uses relative paths.
    private static EqualityComparer<string> AliasComparer(StringComparison comparison) =>
        EqualityComparer<string>.Create(
            (x, y) => x.AsSpan().TrimStart('/').Equals(y.AsSpan().TrimStart('/'), comparison),
            path => string.GetHashCode(path.AsSpan().TrimStart('/'), comparison));

    public override byte[] Extract(VfsEntry entry, FByteBulkDataHeader? header = null)
    {
        if (entry is not FCinderCityZipEntry zipEntry || entry.Vfs != this)
            throw new ArgumentException("Invalid CinderCity ZIP entry", nameof(entry));

        var data = new byte[entry.Size];
        lock (_archive)
        {
            using var stream = zipEntry.Entry.Open();
            stream.ReadExactly(data);
        }

        var crc = new CRC32();
        crc.SlurpBlock(data, 0, data.Length);
        // Casting isn't here for no reason, don't remove it
        if ((uint) crc.Crc32Result != zipEntry.Entry.Crc32)
            throw new InvalidDataException($"Invalid CRC for {entry.Path}");

        return data;
    }

    public override byte[] MountPointCheckBytes() => [];
    protected override byte[] ReadAndDecrypt(int length) => throw new NotSupportedException();
    public override void Dispose() => _archive.Dispose();
}
