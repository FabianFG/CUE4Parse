using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using CUE4Parse.GameTypes.DFHO.Assets.Objects;
using CUE4Parse.FileProvider.Vfs;
using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Assets.Utils;
using CUE4Parse.UE4.Exceptions;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Readers;
using Newtonsoft.Json;
using static CUE4Parse.UE4.Assets.Objects.EBulkDataFlags;

namespace CUE4Parse.UE4.Assets.Objects;

[JsonConverter(typeof(TBulkDataConverter))]
public abstract class TBulkData<T> where T: struct
{

    public FByteBulkDataHeader Header { get; init; }
    public EBulkDataFlags BulkDataFlags => Header.BulkDataFlags;

    public T[]? Data => Volatile.Read(ref _data)?.Value;
    protected Lazy<T[]?>? _data;

    /// <summary>Rebuilds the lazy data after <see cref="ReleaseData"/>; null when the payload was handed in
    /// as an array/lazy and cannot be re-read.</summary>
    private Func<T[]?>? _dataFactory;

    protected FAssetArchive? _savedAr { get; init; }
    protected string? _savedTfc { get; init; }
    protected long _dataPosition { get; init; }

    protected TBulkData() { }

    protected TBulkData(T[] data)
    {
        _data = new Lazy<T[]?>(data);
    }

    protected TBulkData(Lazy<T[]?> data)
    {
        _data = data;
    }

    protected TBulkData(FAssetArchive ar, string tfc)
        : this(ar)
    {
        _savedAr = ar;
        _savedTfc = tfc;
    }

    protected TBulkData(FAssetArchive Ar)
    {
        Header = new FByteBulkDataHeader(Ar);
        if (Header.SizeOnDisk == 0 || BulkDataFlags.HasFlag(BULKDATA_Unused))
        {
            _dataFactory = () => [];
            _data = new Lazy<T[]?>(_dataFactory);
            return;
        }

        _dataPosition = Ar.Position;
        _savedAr = Ar;

        if (Ar.Game >= GAME_UE4_0 && (BulkDataFlags.HasFlag(BULKDATA_ForceInlinePayload) || BulkDataFlags is BULKDATA_LazyLoadable or BULKDATA_None))
        {
            Ar.Position += Header.SizeOnDisk;
        }

        _dataFactory = () => ReadBulkDataInto(out var data) ? data : null;
        _data = new Lazy<T[]?>(_dataFactory);
    }

    /// <summary>
    /// Drops the materialised payload; the next <see cref="Data"/> access re-reads it from the archive.
    /// No-op when the payload has no re-readable source (array or caller-supplied lazy).
    /// </summary>
    public void ReleaseData()
    {
        var factory = _dataFactory;
        if (factory is null) return;
        Interlocked.Exchange(ref _data, new Lazy<T[]?>(factory));
    }

    /// <summary>Installs a re-readable payload (derived types that build their own lazy data).</summary>
    protected void SetData(Func<T[]?> factory)
    {
        _dataFactory = factory;
        _data = new Lazy<T[]?>(factory);
    }

    /// <summary>
    /// Returns the size of the bulk data in bytes.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public virtual int GetDataSize() => Header.ElementCount * Unsafe.SizeOf<T>();

    /// <summary>
    /// Reads bulk data once without storing it in this instance.
    /// If data is already cached, optionally returns a copy of a cached data.
    /// </summary>
    public T[]? ReadDataOnce(bool returnCachedData = true)
    {
        var lazy = Volatile.Read(ref _data);
        if (lazy is { IsValueCreated: true })
        {
            var cached = lazy.Value;
            if (cached is null) return null;

            return returnCachedData ? cached : (T[]) cached.Clone();
        }

        return ReadBulkDataInto(out var data) ? data : null;
    }

    protected virtual bool ReadBulkDataInto(out T[] data)
    {
        data = [];
        if (_savedAr is null)
            return false;

        if (!GetBulkArchive(out var archive, out var position))
        {
            return false;
        }

        var bulkData = ArrayPool<byte>.Shared.Rent((int) Header.SizeOnDisk);
        Array.Clear(bulkData, 0, (int) Header.SizeOnDisk);
        var read = archive.ReadAt(position, bulkData, 0, (int) Header.SizeOnDisk);
        if (read != Header.SizeOnDisk)
        {
            Log.Warning("Read {read} bytes, expected {sizeOnDisk}", read, Header.SizeOnDisk);
        }

        using var dataAr = new FByteArchive("", bulkData, Header.SizeOnDisk, _savedAr.Versions);
        if (BulkDataFlags.HasFlag(BULKDATA_SerializeCompressedZLIB))
        {
            data = new T[Header.ElementCount];
            var dest = MemoryMarshal.AsBytes(data.AsSpan());
            dataAr.SerializeCompressedNew(dest, GetDataSize(), "Zlib", ECompressionFlags.COMPRESS_NoFlags, false, out _);
        }
        else if (BulkDataFlags.HasFlag(BULKDATA_CompressedLZO))
        {
            data = new T[Header.ElementCount];
            var dest = MemoryMarshal.AsBytes(data.AsSpan());
            dataAr.SerializeCompressedNew(dest, GetDataSize(), "LZO", ECompressionFlags.COMPRESS_NoFlags, false, out _);
        }
        else
        {
            data = dataAr.ReadArray<T>(Header.ElementCount);
        }

        ArrayPool<byte>.Shared.Return(bulkData);
        return true;
    }

    protected bool GetBulkArchive([NotNullWhen(true)] out FAssetArchive? archive, out long position)
    {
        archive = _savedAr;
        position = _dataPosition;
        if (archive is null)
            return false;

        if (BulkDataFlags.HasFlag(BULKDATA_ForceInlinePayload))
        {
            if (archive.Game < GAME_UE4_0) position = Header.OffsetInFile;
        }
        else if (archive.Game is GAME_DeltaForce && FDeltaForceBulkData.IsUHD(Header))
        {
            return FDeltaForceBulkData.TryGetArchive(archive, Header, out archive, out position);
        }
        else if (BulkDataFlags.HasFlag(BULKDATA_OptionalPayload))
        {

            if (!TryGetBulkPayload(archive, PayloadType.UPTNL, out var uptnlAr))
            {
#if DEBUG
                Log.Debug("Failed to load bulk data in {CookedIndex}.uptnl file (Optional Payload) (flags={BulkDataFlags}, pos={HeaderOffsetInFile}, size={HeaderSizeOnDisk}))", Header.CookedIndex, BulkDataFlags, Header.OffsetInFile, Header.SizeOnDisk);
#endif
                return false;
            }

            archive = uptnlAr;
            position = uptnlAr.Length == Header.SizeOnDisk ? 0 : Header.OffsetInFile;
        }
        else if (BulkDataFlags.HasFlag(BULKDATA_PayloadInSeperateFile | BULKDATA_MemoryMappedPayload))
        {
            if (!TryGetBulkPayload(archive, PayloadType.MUBULK, out var mubulkAr))
            {
#if DEBUG
                Log.Debug("Failed to load bulk data in {CookedIndex}.m.ubulk file (Payload In Separate File) (flags={BulkDataFlags}, pos={HeaderOffsetInFile}, size={HeaderSizeOnDisk}))", Header.CookedIndex, BulkDataFlags, Header.OffsetInFile, Header.SizeOnDisk);
#endif
                return false;
            }

            archive = mubulkAr;
            position = mubulkAr.Length == Header.SizeOnDisk ? 0 : Header.OffsetInFile;
        }
        else if (BulkDataFlags.HasFlag(BULKDATA_PayloadInSeperateFile))
        {
            if (!TryGetBulkPayload(archive, PayloadType.UBULK, out var ubulkAr))
            {
#if DEBUG
                Log.Debug("Failed to load bulk data in {CookedIndex}.ubulk file (Payload In Separate File) (flags={BulkDataFlags}, pos={HeaderOffsetInFile}, size={HeaderSizeOnDisk}))", Header.CookedIndex, BulkDataFlags, Header.OffsetInFile, Header.SizeOnDisk);
#endif
                return false;
            }

            archive = ubulkAr;
            position = ubulkAr.Length == Header.SizeOnDisk ? 0 : Header.OffsetInFile;
        }
        else if (BulkDataFlags.HasFlag(BULKDATA_PayloadAtEndOfFile) && archive.Game < GAME_UE4_0) // basically a BULKDATA_PayloadInSeperateFile
        {
            if (_savedTfc is null)
            {
#if DEBUG
                Log.Debug("Failed unsupported, Can't find payload (Payload In Separate File) (flags={BulkDataFlags}, pos={HeaderOffsetInFile}, size={HeaderSizeOnDisk}))", BulkDataFlags, Header.OffsetInFile, Header.SizeOnDisk);
#endif
                return false; // This is some very stupid stuff. You need to get the outermost export, get its ObjectName, and then load that .upk
            }

            if (archive.Owner?.Provider is not { } provider || !provider.TextureCachePaths.TryGetValue(_savedTfc, out var tfcPath))
            {
#if DEBUG
                Log.Debug("Failed {TFC} is missing, Can't find payload (Payload In Separate File) (flags={BulkDataFlags}, pos={HeaderOffsetInFile}, size={HeaderSizeOnDisk}))", _savedTfc, BulkDataFlags, Header.OffsetInFile, Header.SizeOnDisk);
#endif
                return false;
            }

            // TFC files are huge so jump to the payload offset and create an archive of the payload.
            var bytes = new byte[Header.SizeOnDisk];
            using var fs = File.OpenRead(tfcPath);
            fs.Seek(Header.OffsetInFile, SeekOrigin.Begin);
            fs.ReadExactly(bytes);
            archive = new FAssetArchive(new FByteArchive("TFC Payload", bytes, archive.Versions), archive.Owner);
            position = 0;
        }
        else if (BulkDataFlags.HasFlag(BULKDATA_PayloadAtEndOfFile))
        {
            if (Header.OffsetInFile + Header.SizeOnDisk > archive.Length)
                throw new ParserException(archive, $"Failed to read PayloadAtEndOfFile, {Header.OffsetInFile} is out of range");

            // stored in same file, but at different position
            // save archive position
            position = Header.OffsetInFile;
        }
        else if (BulkDataFlags.HasFlag(BULKDATA_LazyLoadable) || BulkDataFlags.HasFlag(BULKDATA_None))
        {
            //
        }

        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool TryGetBulkPayload(FAssetArchive Ar, PayloadType type, [MaybeNullWhen(false)] out FAssetArchive payloadAr)
    {
        payloadAr = null;
        if (Header.CookedIndex.IsDefault)
        {
            if (type is PayloadType.MUBULK && Ar.Owner?.Provider is IVfsFileProvider vfsFileProvider)
            {
                var path = Path.ChangeExtension(Ar.Name, ".m.ubulk");
                if (vfsFileProvider.TryGetGameFile(path, out var file) && file.TryCreateReader(out var reader, Header))
                {
                    payloadAr = new FAssetArchive(reader, Ar.Owner);
                }
            }
            else
                Ar.TryGetPayload(type, out payloadAr, Header);
        }
        else if (Ar.Owner?.Provider is IVfsFileProvider vfsFileProvider)
        {
            var path = Path.ChangeExtension(Ar.Name, $"{Header.CookedIndex}.{type.ToString().ToLowerInvariant()}");
            if (vfsFileProvider.TryGetGameFile(path, out var file) && file.TryCreateReader(out var reader, Header))
            {
                payloadAr = new FAssetArchive(reader, Ar.Owner);
            }
        }
        return payloadAr != null;
    }
}
