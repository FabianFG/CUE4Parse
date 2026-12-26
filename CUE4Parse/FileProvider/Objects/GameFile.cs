using System.Collections.Frozen;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using CUE4Parse.Compression;
using CUE4Parse.UE4.Assets.Objects;
using CUE4Parse.UE4.Readers;
using CUE4Parse.Utils;
using ExtensionSet = System.Collections.Frozen.FrozenSet<string>.AlternateLookup<System.ReadOnlySpan<char>>;
using ExtensionPool = System.Collections.Concurrent.ConcurrentDictionary<string, string>.AlternateLookup<System.ReadOnlySpan<char>>;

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

    protected GameFile() { }
    protected GameFile(string path, long size)
    {
        Path = path;
        Size = size;
    }

    protected GameFile(string folder, string name, long size)
    {
        SetPath(folder, name);
        Size = size;
    }

    public abstract bool IsEncrypted { get; }
    public abstract CompressionMethod CompressionMethod { get; }

    private string _name = string.Empty;
    public string Name => _name;

    private void ThrowIfNamed(string newPath)
    {
        if (_name.Length > 0)
            throw new InvalidOperationException($"'{Path}' already has a path and can't be renamed to '{newPath}'");
    }

    /// <summary>Built on every call, use <see cref="Name"/> or <see cref="Directory"/> when they are enough.</summary>
    public string Path
    {
        get => _folder.Length == 0 ? _name : string.Concat(_folder, _name);
        protected internal set
        {
            ThrowIfNamed(value);
            var split = value.LastIndexOf('/') + 1;
            _folder = value[..split];
            _name = value[split..];
        }
    }

    protected internal void SetPath(string folder, string name)
    {
        if ((folder.Length > 0 && folder[^1] != '/') || name.Contains('/'))
        {
            Path = string.Concat(folder, name);
            return;
        }

        ThrowIfNamed(name);
        _folder = folder;
        _name = name;
    }

    private string _folder = string.Empty; // "Dir/Sub/" with its trailing slash, empty at the root
    public string Folder
    {
        get => _folder;
        internal set => _folder = value;
    }

    public long Size { get; protected init; }

    public string Directory => _folder.Length == 0 ? string.Empty : _folder[..^1];
    public string PathWithoutExtension => string.Concat(_folder, _name.AsSpan().SubstringBeforeLast('.'));
    public string NameWithoutExtension
    {
        get
        {
            var extensionStart = _name.LastIndexOf('.');
            return extensionStart < 0 ? _name : _name[..extensionStart];
        }
    }

    private ReadOnlySpan<char> ExtensionSpan
    {
        get
        {
            var dot = _name.LastIndexOf('.');
            return dot < 0 ? [] : _name.AsSpan(dot + 1);
        }
    }
    public string Extension => Intern(ExtensionSpan);
    public bool IsUePackage => _uePackageExtensions.Contains(ExtensionSpan);
    public bool IsUePackagePayload => _uePackagePayloadExtensions.Contains(ExtensionSpan);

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

    // Avoid retaining duplicate extension strings for every file.
    private static readonly ExtensionSet _uePackageExtensions = UePackageExtensionsSet.GetAlternateLookup<ReadOnlySpan<char>>();
    private static readonly ExtensionSet _uePackagePayloadExtensions = UePackagePayloadExtensionsSet.GetAlternateLookup<ReadOnlySpan<char>>();
    private static readonly ExtensionPool _internedExtensions = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase).GetAlternateLookup<ReadOnlySpan<char>>();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string Intern(ReadOnlySpan<char> value) =>
        _internedExtensions.TryGetValue(value, out var existing) ? existing : _internedExtensions.Dictionary.GetOrAdd(value.ToString(), static candidate => candidate);
}
