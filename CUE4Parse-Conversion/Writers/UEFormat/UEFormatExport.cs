using System;
using System.IO;
using System.IO.Compression;
using CUE4Parse.Compression;
using CUE4Parse.UE4.Writers;
using CUE4Parse_Conversion.Options;
using CUE4Parse_Conversion.Writers.UEFormat.Enums;
using CUE4Parse_Conversion.Writers.UEFormat.Structs;

namespace CUE4Parse_Conversion.Writers.UEFormat;

public abstract class UEFormatExport(string objectName, string objectPath, ExportOptions options)
{
    protected abstract string Identifier { get; }

    protected readonly FArchiveWriter Ar = new();
    protected readonly EFileCompressionFormat CompressionFormat = options.CompressionFormat;
    private readonly string _objectName = objectName;
    private readonly string _objectPath = objectPath;

    private const int ZSTD_LEVEL = 6;

    protected void WriteRoot(Action<FDataAttributeSet> build)
    {
        var root = new FDataAttributeSet();
        build(root);
        root.Serialize(Ar);
    }

    public void Save(FArchiveWriter archive)
    {
        var header = new FUEFormatHeader(Identifier, _objectName, _objectPath, CompressionFormat);
        var data = Ar.GetBufferAsSpan();
        header.UncompressedSize = data.Length;

        if (header.CompressionFormat == EFileCompressionFormat.ZSTD)
        {
            ZstdHelper.Compress(data, ZSTD_LEVEL, compressed => WritePayload(archive, header, compressed));
            return;
        }

        if (header.CompressionFormat == EFileCompressionFormat.GZIP)
        {
            WritePayload(archive, header, GzipCompress(data));
            return;
        }

        WritePayload(archive, header, data);
    }

    private static void WritePayload(FArchiveWriter archive, FUEFormatHeader header, ReadOnlySpan<byte> payload)
    {
        header.CompressedSize = payload.Length;
        header.Serialize(archive);
        archive.Write(payload);
    }

    private static byte[] GzipCompress(ReadOnlySpan<byte> src)
    {
        using var outStream = new MemoryStream();
        using (var gzipStream = new GZipStream(outStream, CompressionMode.Compress, leaveOpen: true))
        {
            gzipStream.Write(src);
        }

        return outStream.ToArray();
    }
}
