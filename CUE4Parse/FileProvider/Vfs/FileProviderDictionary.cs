using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.CompilerServices;
using CUE4Parse.FileProvider.Objects;
using CUE4Parse.UE4.IO.Objects;
using CUE4Parse.UE4.VirtualFileSystem;
using CUE4Parse.Utils;

namespace CUE4Parse.FileProvider.Vfs;

public class FileProviderDictionary : IReadOnlyDictionary<string, GameFile>
{
    private readonly struct FFileIndex(long readOrder, IReadOnlyDictionary<string, GameFile> files, ulong[]? pathFilter)
    {
        public readonly long ReadOrder = readOrder;
        public readonly IReadOnlyDictionary<string, GameFile> Files = files;
        private readonly ulong[]? _pathFilter = pathFilter;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool MayContain(int hash) => _pathFilter is null || (_pathFilter[hash & (_pathFilter.Length - 1)] & PathMask(hash)) != 0;
    }

    private readonly ConcurrentBag<FFileIndex> _indicesBag = [];
    private volatile FFileIndex[]? _orderedIndices;

    private ConcurrentDictionary<FPackageId, GameFile>? _byId;
    private ConcurrentDictionary<FPackageId, GameFile>? _optionalById;
    private int _count;
    public IReadOnlyDictionary<FPackageId, GameFile> ById => GetPackageIndex();
    public IReadOnlyDictionary<FPackageId, GameFile> OptionalById => GetOptionalSegmentPackageIndex();

    private readonly KeyEnumerable _keys;
    public IEnumerable<string> Keys => _keys;

    private readonly ValueEnumerable _values;
    public IEnumerable<GameFile> Values => _values;

    public FileProviderDictionary()
    {
        _keys = new KeyEnumerable(this);
        _values = new ValueEnumerable(this);
    }

    private FFileIndex[] GetOrderedIndices()
    {
        var indices = _orderedIndices;
        if (indices is not null)
            return indices;

        lock (_indicesBag)
        {
            return _orderedIndices ??= _indicesBag.OrderByDescending(index => index.ReadOrder).ToArray();
        }
    }

    internal void PreallocatePackageIndex(int capacity)
    {
        if (capacity <= 0 || Volatile.Read(ref _byId) is not null)
            return;

        var packageIndex = new ConcurrentDictionary<FPackageId, GameFile>(Environment.ProcessorCount, capacity);
        Interlocked.CompareExchange(ref _byId, packageIndex, null);
    }

    private ConcurrentDictionary<FPackageId, GameFile> GetPackageIndex()
    {
        var packageIndex = Volatile.Read(ref _byId);
        if (packageIndex is not null)
            return packageIndex;

        var newPackageIndex = new ConcurrentDictionary<FPackageId, GameFile>();
        return Interlocked.CompareExchange(ref _byId, newPackageIndex, null) ?? newPackageIndex;
    }

    private ConcurrentDictionary<FPackageId, GameFile> GetOptionalSegmentPackageIndex()
    {
        var packageIndex = Volatile.Read(ref _optionalById);
        if (packageIndex is not null)
            return packageIndex;

        var newPackageIndex = new ConcurrentDictionary<FPackageId, GameFile>();
        return Interlocked.CompareExchange(ref _optionalById, newPackageIndex, null) ?? newPackageIndex;
    }

    /// <summary>
    /// Tries to find the optional segment package ("Foo.o.uasset") cooked for the package
    /// with the given id. Unreal Engine loads and merges it together with the package.
    /// </summary>
    public bool TryGetOptionalSegmentPackage(FPackageId packageId, [MaybeNullWhen(false)] out GameFile file)
    {
        var packageIndex = Volatile.Read(ref _optionalById);
        if (packageIndex is not null && packageIndex.TryGetValue(packageId, out file))
            return true;

        file = null;
        return false;
    }

    public void FindPayloads(GameFile file, out GameFile? uexp, out IReadOnlyList<GameFile> ubulks, out IReadOnlyList<GameFile> uptnls, bool cookedIndexLookup = false)
    {
        uexp = null;
        ubulks = uptnls = new List<GameFile>().AsReadOnly();
        if (!file.IsUePackage) return;

        var ubulkList = new List<GameFile>();
        var uptnlList = new List<GameFile>();

        var path = file.Path.AsSpan().SubstringBeforeLast('.');
        var uexpPath = string.Concat(path, ".uexp");
        string? ubulkPath = null;
        if (cookedIndexLookup && file is FIoStoreEntry { IsUePackage: true } entry)
        {
            // dedicated to FBulkDataCookedIndex payloads but should work fine for anything coming from IoStore
            // hitting IoStore Files like that is quite slow, but it's the only way to get the correct payloads
            // payloads of the package and of its optional segment share the package id, so the multi
            // output index is what tells the two save realms apart (see FIoChunkId)
            foreach (var payload in entry.IoStoreReader.Files.Values.Where(x => x.IsUePackagePayload
                                                                                && x is FIoStoreEntry y
                                                                                && y.ChunkId.ChunkId == entry.ChunkId.ChunkId
                                                                                && y.ChunkId._chunkIndex == entry.ChunkId._chunkIndex))
            {
                switch (payload.Extension)
                {
                    case "ubulk":
                        ubulkList.Add(payload);
                        break;
                    case "uptnl":
                        uptnlList.Add(payload);
                        break;
                }
            }
        }
        else if (file is VfsEntry { Vfs: AbstractVfsReader vfs })
        {
            // file comes from a specific archive
            // this ensure that its payloads are also from the same archive
            // this is useful with patched archives
            ubulkPath = string.Concat(path, ".ubulk");
            vfs.Files.TryGetValue(uexpPath, out uexp);
            if (vfs.Files.TryGetValue(ubulkPath, out var ubulkVfs))
                ubulkList.Add(ubulkVfs);
        }

        if (uexp == null) TryGetValue(uexpPath, out uexp);
        if (ubulkList.Count < 1 && TryGetValue(ubulkPath ?? string.Concat(path, ".ubulk"), out var ubulk))
            ubulkList.Add(ubulk);
        if (uptnlList.Count < 1 && TryGetValue(string.Concat(path, ".uptnl"), out var uptnl))
            uptnlList.Add(uptnl);

        ubulks = ubulkList.AsReadOnly();
        uptnls = uptnlList.AsReadOnly();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AddFiles(IReadOnlyDictionary<string, GameFile> newFiles, long readOrder = 0,
        IReadOnlyDictionary<FPackageId, GameFile>? packageFiles = null,
        IReadOnlyDictionary<FPackageId, GameFile>? optionalSegmentPackageFiles = null)
        => AddFiles(new FFileIndex(readOrder, newFiles, null), packageFiles, optionalSegmentPackageFiles);

    public void AddMountedFiles(IReadOnlyDictionary<string, GameFile> files, long readOrder,
        IReadOnlyDictionary<FPackageId, GameFile>? packageFiles,
        IReadOnlyDictionary<FPackageId, GameFile>? optionalSegmentPackageFiles)
        => AddFiles(new FFileIndex(readOrder, files, CreatePathFilter(files)), packageFiles, optionalSegmentPackageFiles);

    private void AddFiles(FFileIndex index, IReadOnlyDictionary<FPackageId, GameFile>? packageFiles, IReadOnlyDictionary<FPackageId, GameFile>? optionalSegmentPackageFiles)
    {
        var readOrder = index.ReadOrder;
        var newFiles = index.Files;
        if (packageFiles is null)
        {
            ConcurrentDictionary<FPackageId, GameFile>? packageIndex = null;
            foreach (var file in newFiles.Values)
            {
                // packages, their optional variant and their respective payloads share the same id
                // only load the normal package in this dict for later use by IoPackage.ImportedPackages
                if (file is FIoStoreEntry { IsPackageData: true, IsOptionalPackage: false } ioEntry)
                {
                    AddPackage(packageIndex ??= GetPackageIndex(), ioEntry.ChunkId.AsPackageId(), file, readOrder);
                }
            }
        }
        else
        {
            var packageIndex = GetPackageIndex();
            foreach (var (packageId, file) in packageFiles)
                AddPackage(packageIndex, packageId, file, readOrder);
        }

        lock (_indicesBag)
        {
            _indicesBag.Add(index);
            _orderedIndices = null;
        }
        Interlocked.Add(ref _count, CountVisible(newFiles));

        if (optionalSegmentPackageFiles is { Count: > 0 })
        {
            var optionalSegmentIndex = GetOptionalSegmentPackageIndex();
            foreach (var (packageId, file) in optionalSegmentPackageFiles)
                AddPackage(optionalSegmentIndex, packageId, file, readOrder);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong PathMask(int hash) => 1UL << (hash >>> 26);

    private static ulong[]? CreatePathFilter(IReadOnlyDictionary<string, GameFile> files)
    {
        if (files is not Dictionary<string, GameFile> index || index.Count == 0)
            return null;
        if (index.Comparer != StringComparer.Ordinal && index.Comparer != StringComparer.OrdinalIgnoreCase)
            return null;

        // Each path sets one bit, clear bit lets us skip this archive
        var filter = new ulong[BitOperations.RoundUpToPowerOf2(((uint) index.Count + 7) / 8)];
        foreach (var path in index.Keys)
        {
            var hash = StringComparer.OrdinalIgnoreCase.GetHashCode(path);
            filter[hash & (filter.Length - 1)] |= PathMask(hash);
        }

        return filter;
    }

    /// <summary>
    /// Indexes a package by id, keeping the one from the archive with the highest read order,
    /// the same archive a lookup by path picks, whatever order the archives are mounted in.
    /// </summary>
    private static void AddPackage(ConcurrentDictionary<FPackageId, GameFile> packageIndex, FPackageId packageId, GameFile file, long readOrder)
    {
        packageIndex.AddOrUpdate(packageId,
            static (_, arg) => arg.File,
            static (_, existing, arg) => existing is VfsEntry { Vfs.ReadOrder: var existingReadOrder } && existingReadOrder > arg.ReadOrder ? existing : arg.File,
            (File: file, ReadOrder: readOrder));
    }

    /// <summary>
    /// Number of files that are actually listed. Files cooked as part of another file (see
    /// <see cref="GameFile.IsHidden"/>) stay resolvable by path but are not enumerated.
    /// </summary>
    private static int CountVisible(IReadOnlyDictionary<string, GameFile> files)
    {
        return files.Values.Count(file => !file.IsHidden);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Clear()
    {
        lock (_indicesBag)
        {
            _indicesBag.Clear();
            _orderedIndices = null;
        }
        Volatile.Read(ref _byId)?.Clear();
        Volatile.Read(ref _optionalById)?.Clear();
        Interlocked.Exchange(ref _count, 0);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool ContainsKey(string key) => TryGetValue(key, out _);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryGetValue(string key, [MaybeNullWhen(false)] out GameFile value)
    {
        var hash = StringComparer.OrdinalIgnoreCase.GetHashCode(key);
        foreach (ref readonly var index in GetOrderedIndices().AsSpan())
        {
            if (index.MayContain(hash) && index.Files.TryGetValue(key, out value))
                return true;
        }

        value = null;
        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryGetValues(string key, out List<GameFile> values)
    {
        values = [];
        var hash = StringComparer.OrdinalIgnoreCase.GetHashCode(key);
        foreach (ref readonly var index in GetOrderedIndices().AsSpan())
        {
            if (index.MayContain(hash) && index.Files.TryGetValue(key, out var value))
            {
                values.Add(value);
            }
        }
        return values.Count > 0;
    }

    public GameFile this[string path] => TryGetValue(path, out var value) ? value : throw new KeyNotFoundException();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IEnumerator<KeyValuePair<string, GameFile>> GetEnumerator() => _indicesBag.OrderByDescending(index => index.ReadOrder).SelectMany(index => index.Files).Where(entry => !entry.Value.IsHidden).GetEnumerator();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public int Count => Volatile.Read(ref _count);

    private class KeyEnumerable : IEnumerable<string>
    {
        private readonly FileProviderDictionary _orig;

        internal KeyEnumerable(FileProviderDictionary orig)
        {
            _orig = orig;
        }

        public IEnumerator<string> GetEnumerator()
        {
            return _orig.Select(entry => entry.Key).GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private class ValueEnumerable : IEnumerable<GameFile>
    {
        private readonly FileProviderDictionary _orig;

        internal ValueEnumerable(FileProviderDictionary orig)
        {
            _orig = orig;
        }

        public IEnumerator<GameFile> GetEnumerator() => _orig._indicesBag.OrderByDescending(index => index.ReadOrder).SelectMany(index => index.Files.Values).Where(value => !value.IsHidden).GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
