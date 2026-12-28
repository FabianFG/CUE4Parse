using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.RegularExpressions;
using CUE4Parse.FileProvider;
using CUE4Parse.FileProvider.Objects;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Assets.Exports.FMod;
using CUE4Parse.UE4.FMod.Objects;
using CUE4Parse.UE4.FMod.Utils;
using CUE4Parse.Utils;
using Fmod5Sharp.FmodTypes;
using UE4Config.Parsing;

namespace CUE4Parse.UE4.FMod;

public class FModExtractedSound
{
    public required string Name { get; init; }
    public required string Extension { get; init; }
    public required byte[] Data { get; init; }

    public override string ToString() => Name + "." + Extension.ToLowerInvariant();
}

public class FModProvider
{
    
    private Dictionary<FModGuid, List<FmodSample>> _resolvedEventsCache = [];
    private readonly Dictionary<FModGuid, bool> _eventResolutionStatus = [];
    private readonly Dictionary<FModGuid, FModGuid> _eventToReaderMap = [];
    private readonly Dictionary<FModGuid, FModReader> _mergedReaders = [];
    private static byte[]? _encryptionKey;

    public FModProvider(IFileProvider provider, string gameDirectory)
    {
        LoadFModSettings(provider);
        LoadBanks(EnumerateBanks(provider, gameDirectory));
        UpdateEventCache();
    }

    private static IEnumerable<GameFile> EnumerateBanks(IFileProvider provider, string gameDirectory)
    {
        var loosePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in provider.Files.Values)
        {
            if (!file.Extension.Equals("bank", StringComparison.OrdinalIgnoreCase))
                continue;
            if (file is OsGameFile loose && !loosePaths.Add(loose.ActualFile.FullName))
                continue;

            yield return file;
        }

        var dir = new DirectoryInfo(gameDirectory);
        if (!dir.Name.Equals("Paks", StringComparison.OrdinalIgnoreCase) || dir.Parent is not { } content)
            yield break;

        foreach (var file in content.EnumerateFiles("*.bank", new EnumerationOptions { RecurseSubdirectories = true, MatchCasing = MatchCasing.CaseInsensitive }))
        {
            if (loosePaths.Add(file.FullName))
                yield return new OsGameFile(file, provider.Versions);
        }
    }

    private void LoadBanks(IEnumerable<GameFile> files)
    {
        var banks = files.GroupBy(x => (x.Directory, x.Name.SubstringBefore('.')));
        foreach (var group in banks)
        {
            FModReader? mergedBank = null;
            foreach (var file in group)
            {
                if (!TryOpenBank(file, out var stream))
                    continue;

                if (!TryLoadBank(stream, file.Name, out var fmodBank))
                {
                    Log.Error("Failed to serialize FMOD Bank file {bank}", file);
                    continue;
                }

                if (mergedBank == null)
                {
                    mergedBank = fmodBank;
                }
                else
                {
                    mergedBank.Merge(fmodBank);
                }
            }

            if (mergedBank == null)
                continue;

            var guid = mergedBank.GetBankGuid();
            if (_mergedReaders.TryGetValue(guid, out var existing))
            {
                existing.Merge(mergedBank);
            }
            else
            {
                _mergedReaders[guid] = mergedBank;
            }
        }
    }

    private static bool TryOpenBank(GameFile file, [NotNullWhen(true)] out Stream? stream)
    {
        try
        {
            stream = file is OsGameFile loose ? loose.ActualFile.OpenRead() : file.CreateReader();
            return true;
        }
        catch (Exception e)
        {
            Log.Error(e, "Can't open FMOD bank {Bank}", file.Path);
            stream = null;
            return false;
        }
    }

    private static void LoadFModSettings(IFileProvider provider)
    {
        var engineConfig = provider.DefaultEngine;
        if (engineConfig is null)
            return;

        var fmodSection = engineConfig.Sections
            .FirstOrDefault(s => s.Name == "/Script/FMODStudio.FMODSettings");

        var token = fmodSection?.Tokens
            .OfType<InstructionToken>()
            .FirstOrDefault(t => t.Key == "StudioBankKey");

        if (!string.IsNullOrEmpty(token?.Value))
        {
            _encryptionKey = Encoding.UTF8.GetBytes(Regex.Unescape(token.Value.Trim('"')));
            Log.Information("FMod encryption key found: {EncryptionKey}", token.Value);
        }
        else
        {
#if DEBUG
            Log.Debug("FMod encryption key not found in DefaultEngine.ini. Soundbanks might not be encrypted");
#endif
        }
    }

    public static bool TryLoadBank(Stream stream, string bankName, [NotNullWhen(true)]out FModReader? fmodReader)
    {
        fmodReader = null;
        try
        {
            using var reader = new BinaryReader(stream);
            fmodReader = new FModReader(reader, bankName, _encryptionKey);
            return true;
        }
        catch (Exception e)
        {
            Log.Error(e, "Can't load FMOD bank");
            return false;
        }
    }

    public void UpdateEventCache()
    {
        var eventSamples = new Dictionary<FModGuid, List<FmodSample>>();
        var references = new Dictionary<FModGuid, HashSet<FModGuid>>();

        foreach (var fmodReader in _mergedReaders.Values)
        {
            var resolvedEvents = EventNodesResolver.TryResolveAudioEvents(fmodReader, out bool isFullyResolved, references);

#if DEBUG
            EventNodesResolver.LogMissingSamples(fmodReader, resolvedEvents);
#endif

            foreach (var kvp in resolvedEvents)
            {
                _eventResolutionStatus.TryAdd(kvp.Key, isFullyResolved);
                _eventToReaderMap[kvp.Key] = fmodReader.GetBankGuid();

                if (kvp.Value.Count is 0)
                    continue;

                if (!eventSamples.TryGetValue(kvp.Key, out var sampleList))
                {
                    eventSamples[kvp.Key] = sampleList = [];
                }

                sampleList.AddRange(kvp.Value);
            }
        }

        foreach (var (root, targets) in references)
        {
            var visited = new HashSet<FModGuid> { root };
            var pending = new Stack<FModGuid>(targets);
            var samples = new HashSet<FmodSample>(eventSamples.GetValueOrDefault(root) ?? []);
            while (pending.TryPop(out var target))
            {
                if (!visited.Add(target))
                    continue;

                if (eventSamples.TryGetValue(target, out var direct))
                    samples.UnionWith(direct);

                if (references.TryGetValue(target, out var children))
                {
                    foreach (var child in children)
                    {
                        pending.Push(child);
                    }
                }
            }

            if (samples.Count > 0)
                eventSamples[root] = [.. samples];
        }

        _resolvedEventsCache = eventSamples;
    }

    public List<FModExtractedSound> ExtractEventSounds(UFMODEvent audioEvent)
    {
        // Snapshots change mixer properties and have no audio of their own
        if (audioEvent is UFMODSnapshot)
            return [];

        var eventGuid = new FModGuid(audioEvent.AssetGuid);
        if (eventGuid.IsEmpty)
            return [];

        if (!_resolvedEventsCache.TryGetValue(eventGuid, out var samples))
        {
            // The game can supply a different programmer sound key each time the event plays
            // Keys default to filenames without extensions, but developers can override them using "keys.txt"
            // Banks map keys to samples but don't record which keys an event uses. Even when keys
            // match filenames, we can't tell which samples to select from this or another bank
            //
            // Only fallback to the event bank's entire table when all waveforms were resolved
            // (this is just so user gets something and won't feel sad :<)
            if (_eventResolutionStatus.TryGetValue(eventGuid, out var isResolved) && isResolved)
            {
                Log.Debug("FMODEvent with guid {0} wasn't found in events cache, but all waveforms were resolved, using Sound Table instead", eventGuid);
                return ExtractBankSoundTable(_mergedReaders[_eventToReaderMap[eventGuid]]);
            }

            Log.Warning("Can't find FMODEvent with the guid {0}", eventGuid);
            return [];
        }

        return ExtractAudioSamples(samples, audioEvent.Name);
    }

    public List<FModExtractedSound> ExtractBankSounds(UFMODBank audioBank)
    {
        var bankGuid = new FModGuid(audioBank.AssetGuid);
        if (bankGuid.IsEmpty)
            return [];

        if (!_mergedReaders.TryGetValue(bankGuid, out var bank))
        {
            Log.Warning("Can't find FMODBank with the guid {0}", bankGuid);
            return [];
        }

        var samples = bank.ExtractTracks();

        return ExtractAudioSamples(samples, audioBank.Name);
    }

    public static List<FModExtractedSound> ExtractBankSoundTable(FModReader fmodReader) => ExtractAudioSamples(fmodReader.ExtractSoundTableTracks(), fmodReader.BankName);
    public static List<FModExtractedSound> ExtractBankSounds(FModReader fmodReader) => ExtractAudioSamples(fmodReader.ExtractTracks(), fmodReader.BankName);

    private static List<FModExtractedSound> ExtractAudioSamples(List<FmodSample> samples, string fallbackSampleName)
    {
        var extracted = new List<FModExtractedSound>(samples.Count);
        for (var i = 0; i < samples.Count; i++)
        {
            var sample = samples[i];
            if (!sample.RebuildAsStandardFileFormat(out var dataBytes, out var fileExtension))
                continue;

            extracted.Add(new FModExtractedSound
            {
                Name = sample.Name ?? $"{fallbackSampleName}_{i}",
                Extension = fileExtension,
                Data = dataBytes
            });
        }

        return extracted;
    }
}
