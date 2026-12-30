using System.Collections.Concurrent;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using CUE4Parse.GameTypes.Nascar.Assets.Exports;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Assets.Exports.Actor;
using CUE4Parse.UE4.Assets.Exports.Animation;
using CUE4Parse.UE4.Assets.Exports.Component.Landscape;
using CUE4Parse.UE4.Assets.Exports.Component.SplineMesh;
using CUE4Parse.UE4.Assets.Exports.Engine;
using CUE4Parse.UE4.Assets.Exports.GeometryCollection;
using CUE4Parse.UE4.Assets.Exports.HairStrands;
using CUE4Parse.UE4.Assets.Exports.Houdini;
using CUE4Parse.UE4.Assets.Exports.Material;
using CUE4Parse.UE4.Assets.Exports.Paper2D;
using CUE4Parse.UE4.Assets.Exports.Rig;
using CUE4Parse.UE4.Assets.Exports.StaticMesh;
using CUE4Parse.UE4.Assets.Exports.Texture;
using CUE4Parse.UE4.Objects.Engine;
using CUE4Parse.UE4.Objects.Engine.Animation;
using CUE4Parse_Conversion.Dto.Common;
using CUE4Parse_Conversion.Dto.Materials;
using CUE4Parse_Conversion.Exporters;
using CUE4Parse_Conversion.Exporters.Paper2D;
using CUE4Parse_Conversion.Exporters.Custom;
using CUE4Parse.UE4.Versions;
using CUE4Parse_Conversion.Options;

namespace CUE4Parse_Conversion;

public interface IExportSession
{
    ExportOptions Options { get; }
    ExportSessionCache Cache { get; }
    bool AttachMaterials { get; }
    DirectoryInfo BaseDirectory { get; }
    Action<StreamingLevelFilterArgs, CancellationToken>? StreamingLevelFilter { get; }
    SemaphoreSlim StreamingLevelFilterLock { get; }
    PbrMaterialDto ResolveMaterial(UMaterialInterface material, EMaterialDepth? depth = null);
    IExportSession Add(UObject export);
    IExportSession Add(ExporterBase exporter);
    [Obsolete("Use ResolveOutputPath(exporter, savePath, ext, nameSuffix) instead. This will be removed in the future.")]
    string ResolveOutputPath(string savePath, string ext, string? nameSuffix = null);
#pragma warning disable CS0618 // Fall back to the original overload for existing IExportSession implementations
    string ResolveOutputPath(IExporter exporter, string savePath, string ext, string? nameSuffix = null) => ResolveOutputPath(savePath, ext, nameSuffix);
#pragma warning restore CS0618
}

public sealed class ExportSession(Action<StreamingLevelFilterArgs, CancellationToken>? streamingLevelFilter = null) : IExportSession, INotifyPropertyChanged
{
    private ExportSessionCache? _cache;
    public ExportSessionCache Cache => _cache ?? throw new InvalidOperationException("Session is not currently running.");

    internal ExportSession(ExportOptions options) : this((Action<StreamingLevelFilterArgs, CancellationToken>?) null)
    {
        _options = options;
        _cache = new ExportSessionCache();
    }

    public Action<StreamingLevelFilterArgs, CancellationToken>? StreamingLevelFilter { get; } = streamingLevelFilter;
    public SemaphoreSlim StreamingLevelFilterLock { get; } = new(1, 1);

    public int MaxDegreeOfParallelism { get; init; } = Environment.ProcessorCount;

    private DirectoryInfo? _baseDirectory;
    public DirectoryInfo BaseDirectory => _baseDirectory ?? throw new InvalidOperationException("Session is not currently running.");

    private ExportOptions? _options;
    public ExportOptions Options => _options ?? throw new InvalidOperationException("Session is not currently running.");

    string IExportSession.ResolveOutputPath(string savePath, string ext, string? nameSuffix) => ResolveOutputPath(savePath, ext, nameSuffix);

    string IExportSession.ResolveOutputPath(IExporter exporter, string savePath, string ext, string? nameSuffix)
    {
        var directory = exporter switch
        {
            RawDataExporter or EmbeddedFilesExporter => Options.Directories.RawDataDirectory,
            JsonPropertiesExporter => Options.Directories.PropertiesDirectory,
            TextureExporter or SpriteExporter or FlipbookExporter => Options.Directories.TextureDirectory,
            _ => Options.Directories.ModelDirectory
        };

        return ResolveOutputPath(savePath, ext, nameSuffix, directory);
    }

    public bool AttachMaterials { get; private set; }

    public PbrMaterialDto ResolveMaterial(UMaterialInterface material, EMaterialDepth? depth = null)
        => Cache.ResolveMaterial(material, depth ?? Options.MaterialDepth);

    private int _totalQueued;
    public int TotalQueued => Volatile.Read(ref _totalQueued);
    public bool HasQueuedItems => TotalQueued > 0;

    private int _running;
    public bool IsRunning => Volatile.Read(ref _running) == 1;

    private readonly ConcurrentQueue<ExporterBase> _roots = new();
    private readonly ConcurrentDictionary<string, byte> _paths = new(StringComparer.OrdinalIgnoreCase);

    public IExportSession Add(UObject export)
    {
        return export switch
        {
            UTexture texture => Add(new TextureExporter(texture)),
            UPaperFlipbook flipbook => Add(new FlipbookExporter(flipbook)),
            UPaperSprite sprite => Add(new SpriteExporter(sprite)),
            UMaterialInterface material => Add(new MaterialExporter(material)),
            USkinnedAsset skinnedAsset => Add(new SkinnedAssetExporter(skinnedAsset)),
            UStaticMesh staticMesh => Add(new StaticMeshExporter(staticMesh)),
            UHoudiniStaticMesh houdiniMesh => Add(new HoudiniStaticMeshExporter(houdiniMesh)),
            UIRMesh irMesh => Add(new IRMeshExporter(irMesh)),
            UGeometryCollection geometryCollection => Add(new GeometryCollectionExporter(geometryCollection)),
            UGroomAsset groom => Add(new GroomExporter(groom)),
            // UGroomBindingAsset groomBinding => Add(new GroomBindingExporter(groomBinding)),
            USkeleton skeleton => Add(new SkeletonExporter(skeleton)),
            UPoseAsset poseAsset => Add(new PoseAssetExporter(poseAsset)),
            UAnimationAsset animation => Add(new AnimationExporter(animation)),
            UDNAAsset dna => Add(new DnaExporter(dna)),
            UWorld world => Add(new WorldExporter(world)),
            UBlueprintGeneratedClass blueprint => Add(new BlueprintExporter(blueprint)),
            UPaperTileMap map when map.Game is EGame.GAME_DeadByDaylight => Add(new DeadByDaylightMapExporter(map)),
            ALandscapeProxy landscape => Add(new LandscapeMeshExporter(landscape)),
            ULandscapeComponent landscape => Add(new LandscapeMeshExporter2(landscape)),
            USplineMeshComponent spline => Add(new SplineMeshExporter(spline)),
            _ when EmbeddedFilesDto.Supports(export) => Add(new EmbeddedFilesExporter(export)),
            _ => throw new NotSupportedException($"Could not create exporter for export of type '{export.GetType().Name}'.")
        };
    }

    public IExportSession Add(ExporterBase exporter)
    {
        // TODO: this prevents 2 exporters messing with the same file from being enqueued in the same run (e.g. MeshExporter / RawDataExporter)
        if (!_paths.TryAdd(exporter.ObjectPath, 0)) return this;

        exporter.Attach(this);
        Interlocked.Increment(ref _totalQueued);
        _roots.Enqueue(exporter);
        OnPropertyChanged(nameof(TotalQueued));
        OnPropertyChanged(nameof(HasQueuedItems));
        exporter.Log.Debug("Queued for export");
        return this;
    }

    public bool Remove(string objectPath)
    {
        // the exporter stays in _roots but we won't process it, it's fine because nothing actually relies on _roots.Count
        if (IsRunning || !_paths.TryRemove(objectPath, out _))
            return false;

        Interlocked.Decrement(ref _totalQueued);
        OnPropertyChanged(nameof(TotalQueued));
        OnPropertyChanged(nameof(HasQueuedItems));
        return true;
    }

    public void Clear()
    {
        _roots.Clear();
        _paths.Clear();
        Interlocked.Exchange(ref _totalQueued, 0);
        OnPropertyChanged(nameof(TotalQueued));
        OnPropertyChanged(nameof(HasQueuedItems));
    }

    public async Task<IReadOnlyList<ExportResult>> RunAsync(string baseDirectory, ExportOptions options, IProgress<ExportProgress>? progress = null, CancellationToken ct = default)
    {
        if (Interlocked.Exchange(ref _running, 1) == 1)
            throw new InvalidOperationException("Session is already running.");

        var results = new ConcurrentQueue<ExportResult>();
        try
        {
            OnPropertyChanged(nameof(IsRunning));
            _baseDirectory = new DirectoryInfo(baseDirectory);
            _options = options;
            _cache = new ExportSessionCache();

            AttachMaterials = options.MeshFormat is EMeshFormat.Gltf2 or EMeshFormat.USD && options.ExportMaterials;

            var parallelOptions = new ParallelOptions { MaxDegreeOfParallelism = MaxDegreeOfParallelism, CancellationToken = ct };
            var current = new List<ExporterBase>();
            while (true)
            {
                current.Clear();
                DrainQueue(current, ct);
                if (current.Count == 0)
                    break;

                // Textures are processed first so embedded materials can reuse saved files
                if (AttachMaterials)
                {
                    CollectDependencies(current, parallelOptions);
                    await Parallel.ForEachAsync(current.OfType<TextureExporter>(), parallelOptions, Process).ConfigureAwait(false);
                    current.RemoveAll(exporter => exporter is TextureExporter);
                }

                await Parallel.ForEachAsync(current, parallelOptions, Process).ConfigureAwait(false);
            }
        }
        finally // just in case cancellation is requested, we still need to clear things up
        {
            var stillQueued = TotalQueued;
            var count = results.Count;

            _options = null;
            _baseDirectory = null;
            AttachMaterials = false;
            _cache?.Clear();
            _cache = null;
            Interlocked.Exchange(ref _running, 0);

            // Release session data before notifying callers, which may throw
            Clear();
            progress?.Report(new ExportProgress(count, count + stillQueued)); // this ensure the last progress reports the actual numbers
            OnPropertyChanged(nameof(IsRunning));
        }

        return [.. results];

        async ValueTask Process(ExporterBase exporter, CancellationToken token)
        {
            var result = await exporter.ExportAsync(token).ConfigureAwait(false);
            if (AttachMaterials && result.Success && exporter is TextureExporter texture)
            {
                texture.CacheTexturePath();
            }

            results.Enqueue(result);

            var stillQueued = Interlocked.Decrement(ref _totalQueued);
            var count = results.Count;
            OnPropertyChanged(nameof(TotalQueued));
            OnPropertyChanged(nameof(HasQueuedItems));

            progress?.Report(new ExportProgress(count, count + stillQueued, result));
        }
    }

    // Appended materials can add textures, visit them before processing batch
    private void CollectDependencies(List<ExporterBase> exporters, ParallelOptions options)
    {
        var start = 0;
        while (start < exporters.Count)
        {
            var end = exporters.Count;
            Parallel.For(start, end, options, i =>
            {
                var exporter = exporters[i];
                try
                {
                    foreach (var dependency in exporter.GetDependencies(options.CancellationToken))
                    {
                        Add(dependency);
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    exporter.Log.Warning(ex, "Could not collect export dependencies");
                }
            });

            start = end;
            DrainQueue(exporters, options.CancellationToken);
        }
    }

    private void DrainQueue(List<ExporterBase> exporters, CancellationToken ct)
    {
        while (_roots.TryDequeue(out var exporter))
        {
            ct.ThrowIfCancellationRequested();
            if (_paths.ContainsKey(exporter.ObjectPath)) // false = exporter was added but then manually removed
                exporters.Add(exporter);
        }
    }

    internal string ResolveOutputPath(string savePath, string ext, string? nameSuffix = null, string? directory = null)
    {
        var root = directory == null ? BaseDirectory.FullName : Path.GetFullPath(directory);
        var fullPath = Path.GetFullPath(Path.Combine(root, savePath) + nameSuffix + (string.IsNullOrEmpty(ext) ? "" : "." + ext.ToLowerInvariant()));
        var prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(prefix, StringComparison.Ordinal))
            throw new InvalidOperationException($"Export path escapes the output directory: {fullPath}");

        var dir = Path.GetDirectoryName(fullPath) ?? throw new InvalidOperationException($"Cannot determine directory for path: {fullPath}");
        Directory.CreateDirectory(dir);
        return fullPath.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
