using CUE4Parse.FileProvider.Objects;
using CUE4Parse.UE4.Exceptions;
using CUE4Parse.UE4.Pak.Objects;
using CUE4Parse.UE4.Readers;
using GenericReader;

namespace CUE4Parse.UE4.Pak;

public partial class PakFileReader
{
    private void TheDivisionResurgenceReadIndexUpdated(StringComparer pathComparer)
    {
        Ar.Position = Info.IndexOffset;
        using var primaryIndex = new FByteArchive($"{Name} - Index", ReadAndDecryptIndex((int) Info.IndexSize), Versions);

        string mountPoint;
        try
        {
            mountPoint = primaryIndex.ReadFString();
        }
        catch (Exception e)
        {
            throw new InvalidAesKeyException($"Given aes key '{AesKey?.KeyString}' is not working with '{Name}'", e);
        }

        ValidateMountPoint(ref mountPoint);
        MountPoint = mountPoint;

        var fileCount = primaryIndex.Read<int>();
        primaryIndex.Position += 8; // PathHashSeed

        if (!primaryIndex.ReadBoolean())
            throw new ParserException(primaryIndex, "No path hash index");

        primaryIndex.Position += 36; // PathHashIndexOffset (long) + PathHashIndexSize (long) + PathHashIndexHash (20 bytes)

        if (!primaryIndex.ReadBoolean())
            throw new ParserException(primaryIndex, "No directory index");

        var directoryIndexOffset = primaryIndex.Read<long>();
        var directoryIndexSize = primaryIndex.Read<long>();
        primaryIndex.Position += 20; // Directory Index hash

        // The Division Resurgence can store filenames in a second directory index
        long fallbackOffset = 0, fallbackSize = 0;
        if (primaryIndex.ReadBoolean())
        {
            fallbackOffset = primaryIndex.Read<long>();
            fallbackSize = primaryIndex.Read<long>();
            primaryIndex.Position += 20; // Directory Index hash
        }

        using var encodedPakEntries = new GenericBufferReader(primaryIndex.ReadBytes(primaryIndex.Read<int>()));
        var nonEncodedEntries = primaryIndex.ReadArray(() => new FPakEntry(this, "", primaryIndex));

        Ar.Position = directoryIndexOffset;
        var data = ReadAndDecryptIndex((int) directoryIndexSize, Info.FullDirectoryIndexIv, directoryIndexOffset);

        EncryptedFileCount = 0;
        var files = new Dictionary<string, GameFile>(fileCount, pathComparer);
        ReadDirectoryIndex(data, files, encodedPakEntries, nonEncodedEntries);
        if (files.Count == 0 && fallbackSize > 0)
        {
            Ar.Position = fallbackOffset;
            ReadDirectoryIndex(ReadAndDecryptIndex((int) fallbackSize, Info.FullDirectoryIndexIv, fallbackOffset),  files, encodedPakEntries, nonEncodedEntries);
        }

        Files = files;
    }
}
