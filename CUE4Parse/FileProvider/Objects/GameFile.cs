using System.Collections.Frozen;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using CUE4Parse.Compression;
using CUE4Parse.UE4.Assets.Objects;
using CUE4Parse.UE4.Readers;
using CUE4Parse.Utils;

namespace CUE4Parse.FileProvider.Objects;

public abstract class GameFile
{
    public static readonly string[] LegacyUePackageExtensions = ["upk", "xxx", "XXX", "udk", "u", "mbamap", "sword", "rbd", "aa3", "ut3", "ut2", "utx", "unr", "umx", "uax", "usx", "ukx", "map", "lm", "s8m", "ccpk", "mo"];
    public static readonly string[] UePackageExtensions = ["uasset", "umap", ..LegacyUePackageExtensions];
    public static readonly string[] UePackagePayloadExtensions = ["uexp", "ubulk", "uptnl", "tfc"];
    public static readonly string[] CustomUePackagePayloadExtensions = ["uhd"]; // GAME_DeltaForce
    public static readonly string[] UeKnownExtensions =
    [
        ..UePackageExtensions, ..UePackagePayloadExtensions, ..CustomUePackagePayloadExtensions,
        "bin", "ini", "uplugin", "upluginmanifest", "locres", "locmeta",
        "wem", "ewem", "bnk", "pck", "bank", "awb", "acb"
    ];

    // Immutable lookup tables optimized once during startup.
    public static readonly FrozenSet<string> UePackageExtensionsSet = UePackageExtensions.ToFrozenSet(StringComparer.OrdinalIgnoreCase);
    public static readonly FrozenSet<string> UePackagePayloadExtensionsSet = UePackagePayloadExtensions.Concat(CustomUePackagePayloadExtensions).ToFrozenSet(StringComparer.OrdinalIgnoreCase);
    public static readonly FrozenSet<string> UeKnownExtensionsSet = UeKnownExtensions.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    // Avoid retaining duplicate extension and directory strings for every file.
    private static readonly ConcurrentDictionary<string, string> _internedExtensions = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, string> _internedDirectories = new(StringComparer.Ordinal);

    private string? _directory;
    private string? _name;
    private string? _nameWithoutExtension;
    private string? _extension;

    protected GameFile() { }
    protected GameFile(string path, long size)
    {
        Path = path;
        Size = size;
    }

    public abstract bool IsEncrypted { get; }
    public abstract CompressionMethod CompressionMethod { get; }

    public string Path
    {
        get;
        protected internal set
        {
            field = value;

            _directory = null;
            _name = null;
            _nameWithoutExtension = null;
            _extension = null;
        }
    }

    public long Size { get; protected init; }

    private ReadOnlySpan<char> NameSpan => Path.AsSpan().SubstringAfterLast('/');

    public string Directory => _directory ??= Intern(_internedDirectories, Path.AsSpan().SubstringBeforeLast('/'));
    public string PathWithoutExtension => Path.SubstringBeforeLast('.');
    public string Name => _name ??= Path.SubstringAfterLast('/');
    public string NameWithoutExtension
    {
        get
        {
            if (_nameWithoutExtension is not null) return _nameWithoutExtension;

            var name = NameSpan;
            var nameWithoutExtension = name.SubstringBeforeLast('.');
            return _nameWithoutExtension = nameWithoutExtension.Length == name.Length ? Name : nameWithoutExtension.ToString();
        }
    }
    public string Extension => _extension ??= Intern(_internedExtensions, NameSpan.SubstringAfterLast('.'));

    public bool IsUePackage => UePackageExtensionsSet.Contains(Extension);
    public bool IsUePackagePayload => UePackagePayloadExtensionsSet.Contains(Extension);

    /// <summary>
    /// Whether this file is cooked as part of another file rather than being a package of its own,
    /// and must therefore not be listed on its own.
    /// </summary>
    public virtual bool IsHidden => false;

    public abstract byte[] Read(FByteBulkDataHeader? header = null);
    public abstract FArchive CreateReader(FByteBulkDataHeader? header = null);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryRead([MaybeNullWhen(false)] out byte[] data, FByteBulkDataHeader? header = null)
    {
        try
        {
            data = Read(header);
        }
        catch (Exception e)
        {
            Log.Error(e, "Could not read GameFile {GameFile}", this);
            data = null;
        }
        return data != null;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryCreateReader([MaybeNullWhen(false)] out FArchive reader, FByteBulkDataHeader? header = null)
    {
        try
        {
            reader = CreateReader(header);
        }
        catch (Exception e)
        {
            Log.Error(e, "Could not create reader for GameFile {GameFile}", this);
            reader = null;
        }
        return reader != null;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public byte[]? SafeRead(FByteBulkDataHeader? header = null)
    {
        TryRead(out var data, header);
        return data;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public FArchive? SafeCreateReader(FByteBulkDataHeader? header = null)
    {
        TryCreateReader(out var reader, header);
        return reader;
    }

    // No ConfigureAwait(false) here since the context is needed handling exceptions

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public async Task<byte[]> ReadAsync() => await Task.Run(() => Read());

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public async Task<FArchive> CreateReaderAsync() => await Task.Run(() => CreateReader());

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public async Task<byte[]?> SafeReadAsync() => await Task.Run(() => SafeRead());

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public async Task<FArchive?> SafeCreateReaderAsync() => await Task.Run(() => SafeCreateReader());

    public override string ToString() => Path;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string Intern(ConcurrentDictionary<string, string> pool, ReadOnlySpan<char> value) =>
        pool.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(value, out var existing) ? existing : pool.GetOrAdd(value.ToString(), static candidate => candidate);
}
