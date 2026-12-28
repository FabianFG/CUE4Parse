using System.Collections;
using System.Diagnostics.CodeAnalysis;

namespace CUE4Parse.FileProvider.Objects;

/// <summary>
/// The files of one archive, found by path without storing the paths: the set is keyed by each file's
/// folder and name (see <see cref="GameFilePathComparer"/>), a lookup only reads the given path.
/// </summary>
public sealed class GameFileSet : IReadOnlyDictionary<string, GameFile>
{
    private readonly HashSet<GameFile> _files;
    private readonly HashSet<GameFile>.AlternateLookup<ReadOnlySpan<char>> _lookup;
    private readonly bool _foldersAlreadyShared;

    public GameFileSet(int capacity, IEqualityComparer<string> pathComparer, bool foldersAlreadyShared = false)
    {
        _files = new HashSet<GameFile>(capacity, GameFilePathComparer.From(pathComparer));
        _lookup = _files.GetAlternateLookup<ReadOnlySpan<char>>();
        _foldersAlreadyShared = foldersAlreadyShared;
    }

    public GameFileSet(IEqualityComparer<string> pathComparer) : this(0, pathComparer) { }

    /// <summary>Adds the file, replacing the one already at its path like <c>dictionary[path] = file</c>.</summary>
    public void Set(GameFile file)
    {
        if (_files.Add(file)) return;

        _files.Remove(file);
        _files.Add(file);
    }

    /// <summary>Makes the files of a folder share one folder string, for files named from their full path.</summary>
    public void ShareFolders()
    {
        if (_foldersAlreadyShared)
            return;

        var folders = new HashSet<string>(StringComparer.Ordinal);
        string? previous = null;
        foreach (var file in _files)
        {
            if (ReferenceEquals(file.Folder, previous)) continue; // the files of a folder usually come in a row

            if (folders.TryGetValue(file.Folder, out var folder))
                file.Folder = folder; // same text, the file keeps its place in a set
            else
                folders.Add(file.Folder);
            previous = file.Folder;
        }
    }

    public int Count => _files.Count;
    public GameFile this[string key] => TryGetValue(key, out var file) ? file : throw new KeyNotFoundException(key);
    public bool ContainsKey(string key) => _lookup.Contains(key);
    public bool TryGetValue(string key, [MaybeNullWhen(false)] out GameFile value) => _lookup.TryGetValue(key, out value);
    public bool TryGetValue(ReadOnlySpan<char> key, [MaybeNullWhen(false)] out GameFile value) => _lookup.TryGetValue(key, out value);
    public bool TryGetValue(GameFile file, [MaybeNullWhen(false)] out GameFile value) => _files.TryGetValue(file, out value);

    internal const string PathsBuiltMessage = "Builds the path of every file, files don't store it. Use Values and filter on Name or Folder first.";

    [Obsolete(PathsBuiltMessage)]
    public IEnumerable<string> Keys => _files.Select(file => file.Path);
    public IEnumerable<GameFile> Values => _files;

    [Obsolete(PathsBuiltMessage)]
    public IEnumerator<KeyValuePair<string, GameFile>> GetEnumerator() => _files.Select(file => KeyValuePair.Create(file.Path, file)).GetEnumerator();
    [Obsolete(PathsBuiltMessage)]
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>
/// Compares files by folder and name, and a path against a file without building the file's path.
/// A leading '/' is ignored like <c>FixPath</c> does: some archives (CinderCity) name their files from the root.
/// </summary>
public sealed class GameFilePathComparer : IEqualityComparer<GameFile>, IAlternateEqualityComparer<ReadOnlySpan<char>, GameFile>
{
    public static readonly GameFilePathComparer Ordinal = new(StringComparison.Ordinal);
    public static readonly GameFilePathComparer OrdinalIgnoreCase = new(StringComparison.OrdinalIgnoreCase);

    private readonly StringComparison _comparison;

    private GameFilePathComparer(StringComparison comparison)
    {
        _comparison = comparison;
    }

    public static GameFilePathComparer From(IEqualityComparer<string> pathComparer) => pathComparer.Equals("a", "A") ? OrdinalIgnoreCase : Ordinal;

    public bool Equals(GameFile? x, GameFile? y)
    {
        if (ReferenceEquals(x, y)) return true;
        if (x is null || y is null) return false;
        return string.Equals(x.Name, y.Name, _comparison) && FolderOf(x).Equals(FolderOf(y), _comparison);
    }

    public bool Equals(ReadOnlySpan<char> path, GameFile file)
    {
        path = path.TrimStart('/');
        var folder = FolderOf(file);
        var name = file.Name;
        return path.Length == folder.Length + name.Length
               && path[folder.Length..].Equals(name, _comparison)
               && path[..folder.Length].Equals(folder, _comparison);
    }

    public int GetHashCode(GameFile file) => GetHashCode(FolderOf(file), file.Name);

    public int GetHashCode(ReadOnlySpan<char> path)
    {
        path = path.TrimStart('/');
        var split = path.LastIndexOf('/') + 1;
        return GetHashCode(path[..split], path[split..]);
    }

    private static ReadOnlySpan<char> FolderOf(GameFile file) => file.Folder.AsSpan().TrimStart('/');

    private int GetHashCode(ReadOnlySpan<char> folder, ReadOnlySpan<char> name)
        => HashCode.Combine(string.GetHashCode(folder, _comparison), string.GetHashCode(name, _comparison));

    public GameFile Create(ReadOnlySpan<char> path) => throw new NotSupportedException("A file cannot be created from its path");
}
