using CUE4Parse.FileProvider;
using CUE4Parse.GameTypes.CinderCity.Readers;
using CUE4Parse.GameTypes.CinderCity.Vfs;
using CUE4Parse.UE4.Readers;
using CUE4Parse.UE4.Versions;

namespace CUE4Parse.GameTypes.CinderCity.FileProvider;

public class CinderCityFileProvider(string directory, SearchOption searchOption = SearchOption.TopDirectoryOnly, VersionContainer? versions = null, StringComparer? pathComparer = null) : DefaultFileProvider(directory, searchOption, versions, pathComparer)
{
    private const string ZipExtension = ".zip";

    public override void Initialize()
    {
        base.Initialize();
        RegisterZipArchives(_workingDirectory);

        if (!_workingDirectory.Name.Equals("Paks", StringComparison.OrdinalIgnoreCase) || _workingDirectory.Parent is not { } content)
            return;

        var zipped = new DirectoryInfo(Path.Combine(content.FullName, "zipped"));
        if (zipped.Exists)
            RegisterZipArchives(zipped);
    }

    private void RegisterZipArchives(DirectoryInfo directory)
    {
        foreach (var file in directory.EnumerateFiles("*" + ZipExtension, _searchOption))
        {
            RegisterVfs(file);
        }
    }

    public override void RegisterVfs(string file)
    {
        if (!Path.GetExtension(file).Equals(ZipExtension, StringComparison.OrdinalIgnoreCase))
        {
            base.RegisterVfs(file);
            return;
        }

        var archive = new FRandomAccessFileStreamArchive(file, Versions);
        try
        {
            Span<byte> header = stackalloc byte[FCinderCityArchive.HeaderSize];
            if (archive.ReadAtLeast(header, header.Length, false) != header.Length || !header.StartsWith(FCinderCityArchive.Magic))
            {
                archive.Dispose();
                return;
            }

            PostLoadReader(new CinderCityZipReader(new FCinderCityArchive(archive, header)));
        }
        catch (InvalidDataException e)
        {
            archive.Dispose();
            Log.Warning(e, "Failed to open CinderCity archive {Path}", file);
        }
        catch
        {
            archive.Dispose();
            throw;
        }
    }
}
