using System.IO.Compression;
using CUE4Parse.Compression;
using CUE4Parse.GameTypes.CinderCity.Vfs;
using CUE4Parse.UE4.Assets.Objects;
using CUE4Parse.UE4.Readers;
using CUE4Parse.UE4.VirtualFileSystem;

namespace CUE4Parse.GameTypes.CinderCity.FileProvider.Objects;

public sealed class FCinderCityZipEntry(CinderCityZipReader reader, string alias, ZipArchiveEntry entry) : VfsEntry(reader, alias[1..], entry.Length)
{
    public readonly ZipArchiveEntry Entry = entry;
    public override bool IsEncrypted => true;
    public override CompressionMethod CompressionMethod => Entry.CompressedLength == Size ? CompressionMethod.None : CompressionMethod.Custom;
    public override byte[] Read(FByteBulkDataHeader? header = null) => Vfs.Extract(this, header);
    public override FArchive CreateReader(FByteBulkDataHeader? header = null) => new FByteArchive(Path, Read(header), Vfs.Versions);
}
