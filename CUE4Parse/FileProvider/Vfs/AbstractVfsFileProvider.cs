using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using CUE4Parse.Encryption.Aes;
using CUE4Parse.FileProvider.Objects;
using CUE4Parse.GameTypes.ABI.Encryption.SM4;
using CUE4Parse.GameTypes.ApexMobile.Encryption.Aes;
using CUE4Parse.GameTypes.BB3.Encryption.Aes;
using CUE4Parse.GameTypes.ChasingKaleidoRIDER.Encryption;
using CUE4Parse.GameTypes.DBD.Encryption.Aes;
using CUE4Parse.GameTypes.DFHO.Encryption.Aes;
using CUE4Parse.GameTypes.DFHO.Mobile.Encryption.Aes;
using CUE4Parse.GameTypes.DragonSword.Encryption.Aes;
using CUE4Parse.GameTypes.DreamStar.Encryption.Aes;
using CUE4Parse.GameTypes.Embark.Encryption.Aes;
using CUE4Parse.GameTypes.INikki.Encryption.Aes;
using CUE4Parse.GameTypes.MindsEye.Encryption.Aes;
using CUE4Parse.GameTypes.MisaOnline.Encryption.Aes;
using CUE4Parse.GameTypes.MisaOnline.Vfs;
using CUE4Parse.GameTypes.MonsterHunterOutlanders.Encryption.Aes;
using CUE4Parse.GameTypes.NetEase.MAR.Encryption.Aes;
using CUE4Parse.GameTypes.NFS.Mobile.Encryption.Aes;
using CUE4Parse.GameTypes.NMZ.Encryption.Aes;
using CUE4Parse.GameTypes.OPA.Encryption.Aes;
using CUE4Parse.GameTypes.PMA.Encryption.Aes;
using CUE4Parse.GameTypes.ProSpi.Encryption.Aes;
using CUE4Parse.GameTypes.Rennsport.Encryption.Aes;
using CUE4Parse.GameTypes.SD.Encryption.Aes;
using CUE4Parse.GameTypes.SilverPalace.Encryption;
using CUE4Parse.GameTypes.Snowbreak.Encryption.Aes;
using CUE4Parse.GameTypes.Tencent.GangstarMirageCity.Encryption;
using CUE4Parse.GameTypes.Tencent.PUBGMobile.Encryption.Aes;
using CUE4Parse.GameTypes.Tencent.RocoKingdomWorld.Encryption.Aes;
using CUE4Parse.GameTypes.Tencent.ValorantSource.Encryption.Aes;
using CUE4Parse.GameTypes.THPS.Encryption.Aes;
using CUE4Parse.GameTypes.UDWN.Encryption.Aes;
using CUE4Parse.GameTypes.UWO.Encryption.Aes;
using CUE4Parse.UE4.Assets;
using CUE4Parse.UE4.Exceptions;
using CUE4Parse.UE4.IO;
using CUE4Parse.UE4.IO.Objects;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Pak;
using CUE4Parse.UE4.Readers;
using CUE4Parse.UE4.Versions;
using CUE4Parse.UE4.VirtualFileSystem;
using CUE4Parse.Utils;
using OffiUtils;

namespace CUE4Parse.FileProvider.Vfs
{
    public abstract class AbstractVfsFileProvider : AbstractFileProvider, IVfsFileProvider
    {
        protected readonly ConcurrentDictionary<IAesVfsReader, object?> _unloadedVfs = new();
        public IReadOnlyCollection<IAesVfsReader> UnloadedVfs => (IReadOnlyCollection<IAesVfsReader>) _unloadedVfs.Keys;

        private readonly ConcurrentDictionary<IAesVfsReader, object?> _mountedVfs = new();
        public IReadOnlyCollection<IAesVfsReader> MountedVfs => (IReadOnlyCollection<IAesVfsReader>) _mountedVfs.Keys;

        private readonly ConcurrentDictionary<FGuid, FAesKey> _keys = new();
        public IReadOnlyDictionary<FGuid, FAesKey> Keys => _keys;

        protected readonly ConcurrentDictionary<FGuid, object?> _requiredKeys = new();
        public IReadOnlyCollection<FGuid> RequiredKeys => (IReadOnlyCollection<FGuid>) _requiredKeys.Keys;

        public IoGlobalData? GlobalData { get; private set; }

        public IReadOnlyDictionary<FPackageId, GameFile> FilesById => Files.ById;

        public int LooseFileCount { get; protected set; }

        public IAesVfsReader.CustomEncryptionDelegate? CustomEncryption { get; set; }
        public event EventHandler<int>? VfsRegistered;
        public event EventHandler<int>? VfsMounted;
        public event EventHandler<int>? VfsUnmounted;

        protected AbstractVfsFileProvider(VersionContainer? versions = null, StringComparer? pathComparer = null) : base(versions, pathComparer)
        {
            CustomEncryption = versions?.Game switch
            {
                GAME_PaxDei or GAME_3on3FreeStyleRebound or GAME_FunkoFusion
                    or GAME_Splitgate2 or GAME_Empulse => CustomAesKeyExpansion.DecryptWithRoundKeys,

                GAME_ApexLegendsMobile => ApexLegendsMobileAes.DecryptApexMobile,
                GAME_Snowbreak => SnowbreakAes.SnowbreakDecrypt,
                GAME_MarvelRivals or GAME_TamasShadowveil => NetEaseAes.NetEaseDecrypt,
                GAME_Undawn => ToaaAes.ToaaDecrypt,
                GAME_DeadByDaylight or GAME_DeadByDaylight_Old => DBDAes.DbDDecrypt,
                GAME_DreamStar => DreamStarAes.DreamStarDecrypt,
                GAME_DeltaForce => DeltaForceAes.DeltaForceDecrypt,
                GAME_DeltaForceMobile => DeltaForceMobileAes.DeltaForceMobileDecrypt,
                GAME_PromiseMascotAgency => PMAAes.PMADecrypt,
                GAME_Rennsport => RennsportAes.RennsportDecrypt,
                GAME_TonyHawkProSkater12 or GAME_TonyHawkProSkater34 => THPS12Aes.THPS12Decrypt,
                GAME_InfinityNikki => InfinityNikkiAes.InfinityNikkiDecrypt,
                GAME_Spectre => SpectreDivideAes.SpectreDecrypt,
                GAME_MindsEye => MindsEyeAes.MindsEyeDecrypt,
                GAME_NeedForSpeedMobile => NFSMobileAes.NFSMobileDecrypt,
                GAME_OnePieceAmbition => OnePieceAmbitionEncryption.OnePieceAmbitionDecrypt,
                GAME_UnchartedWatersOrigin => UnchartedWatersOriginAes.UnchartedWatersOriginDecrypt,
                GAME_ArenaBreakoutInfinite or GAME_ArenaBreakoutMobile => ABIDecryption.ABIDecrypt,
                GAME_BloodBowl3 => BloodBowl3Aes.BloodBowl3Decrypt,
                GAME_AssaultFireFuture => AssaultFireFutureAes.AssaultFireFutureDecrypt,
                GAME_ArcRaiders or GAME_TheFinals or GAME_TheFinalsTencent => EmbarkAes.EmbarkDecrypt,
                GAME_RocoKingdomWorld => RocoKingdomWorldAes.RocoKingdomWorldDecrypt,
                GAME_DragonSwordAwakening => DragonSwordAes.DragonSwordDecrypt,
                GAME_eBaseballProSpirit => ProSpiEncryption.ProSpiDecrypt,
                GAME_SilverPalace => SilverPalaceAes.SilverPalaceDecrypt,
                GAME_ValorantSource => ValorantSourceAes.ValorantSourceDecrypt,
                GAME_PUBGMobile or GAME_PUBGLite => PUBGMobileAes.PUBGMobileDecrypt,
                GAME_GangstarMirageCity => GangstarMirageCityAes.GangstarMirageCityDecrypt,
                GAME_ChasingKaleidoRIDER => CKREncryption.CKRDecrypt,
                GAME_MonsterHunterOutlanders => MonsterHunterOutlandersAes.MonsterHunterOutlandersDecrypt,
                GAME_MisaOnline => MisaOnlineAes.MisaOnlineDecrypt,
                _ => null
            };
        }

        public abstract void Initialize();

        public virtual void RegisterVfs(FileInfo file) => RegisterVfs(file.FullName);
        public virtual void RegisterVfs(string file) => RegisterRandomAccessVfs(new FRandomAccessFileStreamArchive(file, Versions), null, openPath => new FRandomAccessFileStreamArchive(openPath, Versions));

        public void RegisterVfs(FRandomAccessFileStreamArchive[] stream, Func<string, FArchive>? openContainerStreamFunc = null)
            => RegisterRandomAccessVfs(stream[0], stream.Length > 1 ? stream[1] : null, openContainerStreamFunc);
        public void RegisterVfs(FRandomAccessStreamArchive[] stream, Func<string, FArchive>? openContainerStreamFunc = null)
            => RegisterRandomAccessVfs(stream[0], stream.Length > 1 ? stream[1] : null, openContainerStreamFunc);
        public void RegisterVfs(string file, RandomAccessStream[] stream, Func<string, FArchive>? openContainerStreamFunc = null)
            => RegisterRandomAccessVfs(new FRandomAccessStreamArchive(file, stream[0], Versions), stream.Length > 1 ? stream[1] : null, openContainerStreamFunc);

        public void RegisterVfs(string file, Stream[] stream, Func<string, FArchive>? openContainerStreamFunc = null)
            => RegisterVfs(new FStreamArchive(file, stream[0], Versions), stream.Length > 1 ? stream[1] : null, openContainerStreamFunc);

        public void RegisterVfs(string[] filePaths)
            => RegisterRandomAccessVfs(
                new FRandomAccessFileStreamArchive(filePaths[0], Versions),
                filePaths.Length > 1 ? new FRandomAccessFileStreamArchive(filePaths[1], Versions) : null,
                openPath => new FRandomAccessFileStreamArchive(openPath, Versions));

        public void RegisterVfs(FileInfo[] fileInfos)
            => RegisterRandomAccessVfs(
                new FRandomAccessFileStreamArchive(fileInfos[0], Versions),
                fileInfos.Length > 1 ? new FRandomAccessFileStreamArchive(fileInfos[1], Versions) : null,
                openPath => new FRandomAccessFileStreamArchive(openPath, Versions));

        public void RegisterVfs(FArchive archive, Stream? stream, Func<string, FArchive>? openContainerStreamFunc = null)
        {
            try
            {
                AbstractAesVfsReader reader;
                switch (archive.Name.SubstringAfterLast('.').ToUpper())
                {
                    case "PAK":
                    case "UPAK" when archive.Game is GAME_LordOfMysteries:
                        reader = new PakFileReader(archive);
                        break;
                    case "UTOC":
                        openContainerStreamFunc ??= it => new FStreamArchive(it, stream!, Versions);
                        reader = archive.Game is GAME_MisaOnline
                            ? new MisaOnlineIoStoreReader(archive, openContainerStreamFunc)
                            : new IoStoreReader(archive, openContainerStreamFunc);
                        break;
                    case "UONDEMANDTOC":
                        if (OnDemandOptions is null)
                            return;
                        var chunkToc = new IoChunkToc(archive);
                        RegisterVfs(chunkToc);
                        return;
                    default:
                        return;
                }
                PostLoadReader(reader);
            }
            catch (Exception e)
            {
                Log.Warning(e.ToString());
            }
        }
        public void RegisterRandomAccessVfs(FArchive pakOrUtocArchive, FArchive? utocArchive, Func<string, FArchive>? openContainerStreamFunc = null)
        {
            try
            {
                pakOrUtocArchive.Versions = Versions;
                utocArchive?.Versions = Versions;

                AbstractAesVfsReader reader;
                switch (pakOrUtocArchive.Name.SubstringAfterLast('.').ToUpper())
                {
                    case "PAK":
                    case "UPAK" when pakOrUtocArchive.Game is GAME_LordOfMysteries:
                        reader = new PakFileReader(pakOrUtocArchive);
                        break;
                    case "UTOC":
                        openContainerStreamFunc ??= _ => utocArchive!;
                        reader = pakOrUtocArchive.Game is GAME_MisaOnline
                            ? new MisaOnlineIoStoreReader(pakOrUtocArchive, openContainerStreamFunc)
                            : new IoStoreReader(pakOrUtocArchive, openContainerStreamFunc);
                        break;
                    case "UONDEMANDTOC":
                        if (OnDemandOptions is null)
                            return;
                        var chunkToc = new IoChunkToc(pakOrUtocArchive);
                        RegisterVfs(chunkToc);
                        return;
                    default:
                        return;
                }
                PostLoadReader(reader, false);
            }
            catch (Exception e)
            {
                Log.Warning(e.ToString());
            }
        }
        public void RegisterRandomAccessVfs(FArchive pakOrUtocArchive, RandomAccessStream? utocStream, Func<string, FArchive>? openContainerStreamFunc = null)
        {
            try
            {
                pakOrUtocArchive.Versions = Versions;

                AbstractAesVfsReader reader;
                switch (pakOrUtocArchive.Name.SubstringAfterLast('.').ToUpper())
                {
                    case "PAK":
                    case "UPAK" when pakOrUtocArchive.Game is GAME_LordOfMysteries:
                        reader = new PakFileReader(pakOrUtocArchive);
                        break;
                    case "UTOC":
                        openContainerStreamFunc ??= it => new FRandomAccessStreamArchive(it, utocStream!, Versions);
                        reader = pakOrUtocArchive.Game is GAME_MisaOnline
                            ? new MisaOnlineIoStoreReader(pakOrUtocArchive, openContainerStreamFunc)
                            : new IoStoreReader(pakOrUtocArchive, openContainerStreamFunc);
                        break;
                    case "UONDEMANDTOC":
                        if (OnDemandOptions is null)
                            return;
                        var chunkToc = new IoChunkToc(pakOrUtocArchive);
                        RegisterVfs(chunkToc);
                        return;
                    default:
                        return;
                }
                PostLoadReader(reader, false);
            }
            catch (Exception e)
            {
                Log.Warning(e.ToString());
            }
        }

        public void RegisterVfs(IoChunkToc chunkToc) => RegisterVfsAsync(chunkToc).GetAwaiter().GetResult();
        public async Task RegisterVfsAsync(IoChunkToc chunkToc)
        {
            if (OnDemandOptions is null)
                return;

            var downloader = new IoStoreOnDemandDownloader(OnDemandOptions);
            foreach (var container in chunkToc.OnDemandToc.Containers)
            {
                try
                {
                    var url = $"{chunkToc.OnDemandToc.ChunksDirectory}/{container.UTocHash.ToString().ToLower()}.utoc";
                    var data = await downloader.Download(url).ConfigureAwait(false);
                    // added _OnDemand suffix to prevent conflicts with regular IoStore UTOCs
                    PostLoadReader(new IoStoreOnDemandReader(new FStreamArchive($"{container.ContainerName}_OnDemand.utoc", data, Versions), chunkToc, container, downloader));
                }
                catch (Exception e)
                {
                    Log.Error(e, "Failed to load on-demand UTOC for container {ContainerContainerName}", container.ContainerName);
                }
            }
        }

        public void RegisterTextureCache(FileInfo file)
        {
            TextureCachePaths[Path.GetFileNameWithoutExtension(file.Name)] = file.FullName;
        }

        protected void PostLoadReader(AbstractAesVfsReader reader, bool isConcurrent = true)
        {
            if (reader.IsEncrypted)
                _requiredKeys.TryAdd(reader.EncryptionKeyGuid, null);

            _unloadedVfs[reader] = null;
            reader.IsConcurrent = isConcurrent;
            if (!(reader.Game == GAME_MarvelRivals && reader is IoStoreReader)) // no custom encryption for MR IoStore
            {
                reader.CustomEncryption = CustomEncryption;
            }

            VfsRegistered?.Invoke(reader, _unloadedVfs.Count);
        }

        private void TryMountReader(IAesVfsReader reader, ref int countNewMounts)
        {
            if ((reader.IsEncrypted && CustomEncryption == null) || !reader.HasDirectoryIndex)
                return;

            try
            {
                reader.MountTo(Files, PathComparer, VfsMounted);
                _unloadedVfs.TryRemove(reader, out _);
                _mountedVfs[reader] = null;
                Interlocked.Increment(ref countNewMounts);
            }
            catch (InvalidAesKeyException)
            {
                // Ignore this
            }
            catch (Exception e)
            {
                Log.Warning(e, "Uncaught exception while loading file {FileName}", reader.Path.SubstringAfterLast('/'));
            }
        }

        public int Mount()
        {
            var countNewMounts = 0;
            var readers = _unloadedVfs.Keys.ToArray();
            Files.PreallocatePackageIndex(EstimatePackageIndexCapacity(readers.Where(reader =>
                (!reader.IsEncrypted || CustomEncryption != null) && reader.HasDirectoryIndex)));

            foreach (var reader in readers)
            {
                VerifyGlobalData(reader);
                TryMountReader(reader, ref countNewMounts);
            }

            return countNewMounts;
        }

        public async Task<int> MountAsync()
        {
            var countNewMounts = 0;
            var tasks = new LinkedList<Task>();
            var readers = _unloadedVfs.Keys.ToArray();
            Files.PreallocatePackageIndex(EstimatePackageIndexCapacity(readers.Where(reader =>
                (!reader.IsEncrypted || CustomEncryption != null) && reader.HasDirectoryIndex)));

            foreach (var reader in readers)
            {
                VerifyGlobalData(reader);
                tasks.AddLast(Task.Run(() => TryMountReader(reader, ref countNewMounts)));
            }

            await Task.WhenAll(tasks).ConfigureAwait(false);
            return countNewMounts;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int SubmitKey(FGuid guid, FAesKey key) => SubmitKeys(new Dictionary<FGuid, FAesKey> { { guid, key } });
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int SubmitKeys(IEnumerable<KeyValuePair<FGuid, FAesKey>> keys) => SubmitKeysAsync(keys).Result;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public async Task<int> SubmitKeyAsync(FGuid guid, FAesKey key) => await SubmitKeysAsync(new Dictionary<FGuid, FAesKey> { { guid, key } }).ConfigureAwait(false);
        public async Task<int> SubmitKeysAsync(IEnumerable<KeyValuePair<FGuid, FAesKey>> keys)
        {
            var countNewMounts = 0;
            var tasks = new LinkedList<Task<IAesVfsReader?>>();
            var submittedKeys = keys as IReadOnlyCollection<KeyValuePair<FGuid, FAesKey>> ?? keys.ToArray();
            var submittedKeyGuids = submittedKeys.Select(x => x.Key).ToHashSet();
            var readers = _unloadedVfs.Keys.Where(reader => submittedKeyGuids.Contains(reader.EncryptionKeyGuid)).ToArray();
            Files.PreallocatePackageIndex(EstimatePackageIndexCapacity(readers.Where(reader => reader.HasDirectoryIndex)));

            foreach (var (guid, key) in submittedKeys)
            {
                foreach (var reader in readers.Where(it => it.EncryptionKeyGuid == guid))
                {
                    if (reader.Game == GAME_FragPunk && reader.Name.Contains("global")) reader.AesKey = key;
                    VerifyGlobalData(reader);

                    if (!reader.HasDirectoryIndex)
                        continue;

                    tasks.AddLast(Task.Run(() =>
                    {
                        try
                        {
                            reader.MountTo(Files, PathComparer, key, VfsMounted);
                            _unloadedVfs.TryRemove(reader, out _);
                            _mountedVfs[reader] = null;
                            Interlocked.Increment(ref countNewMounts);
                            return reader;
                        }
                        catch (InvalidAesKeyException)
                        {
                            // Ignore this
                        }
                        catch (Exception e)
                        {
                            Log.Warning(e, "Uncaught exception while loading pak file {FileName}", reader.Path.SubstringAfterLast('/'));
                        }

                        return null;
                    }));
                }
            }

            var completed = await Task.WhenAll(tasks).ConfigureAwait(false);
            foreach (var it in completed)
            {
                var key = it?.AesKey;
                if (it == null || key == null) continue;
                _requiredKeys.TryRemove(it.EncryptionKeyGuid, out _);
                _keys.TryAdd(it.EncryptionKeyGuid, key);
            }

            return countNewMounts;
        }

        private static int EstimatePackageIndexCapacity(IEnumerable<IAesVfsReader> readers)
        {
            long capacity = 0;
            foreach (var reader in readers)
            {
                if (reader is IoStoreReader ioStoreReader)
                    capacity += ioStoreReader.GetPackageDataChunkCount();
            }

            return (int) Math.Min(capacity, int.MaxValue);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IAesVfsReader GetArchive(string archiveName, StringComparison comparison = StringComparison.Ordinal)
            => GetArchiveOrNull(archiveName, comparison) ?? throw new KeyNotFoundException($"There is no archive file with the name \"{archiveName}\"");


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IAesVfsReader? GetArchiveOrNull(string archiveName, StringComparison comparison = StringComparison.Ordinal)
        {
            return MountedVfs.FirstOrDefault(Predicate) ?? UnloadedVfs.FirstOrDefault(Predicate);
            bool Predicate(IAesVfsReader x) => x.Name.Equals(archiveName, comparison);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryGetArchive(string archiveName, [MaybeNullWhen(false)] out IAesVfsReader archive, StringComparison comparison = StringComparison.Ordinal)
        {
            archive = GetArchiveOrNull(archiveName, comparison);
            return archive is not null;
        }

        public GameFile this[string path, string archiveName, StringComparison comparison = StringComparison.Ordinal] => this[path, GetArchive(archiveName, comparison)];
        public GameFile this[string path, IAesVfsReader archive]
            => TryGetGameFile(path, archive.Files, out var file)
                ? file
                : throw new KeyNotFoundException($"There is no game file with the path \"{path}\" in \"{archive.Name}\"");

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryGetGameFile(string path, string archiveName, [MaybeNullWhen(false)] out GameFile file, StringComparison comparison = StringComparison.Ordinal)
        {
            file = null;
            return TryGetArchive(archiveName, out var archive, comparison) && TryGetGameFile(path, archive.Files, out file);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public byte[] SaveAsset(string path, string archiveName, StringComparison comparison = StringComparison.Ordinal)
            => SaveAsset(path, GetArchive(archiveName, comparison));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public byte[] SaveAsset(string path, IAesVfsReader archive) => SaveAsset(this[path, archive]);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public FArchive CreateReader(string path, string archiveName, StringComparison comparison = StringComparison.Ordinal)
            => CreateReader(path, GetArchive(archiveName, comparison));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public FArchive CreateReader(string path, IAesVfsReader archive) => this[path, archive].CreateReader();

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IoPackage LoadPackage(FPackageId id) => (IoPackage) LoadPackage(FilesById[id]);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryLoadPackage(FPackageId id, [MaybeNullWhen(false)] out IoPackage ioPackage)
        {
            if (FilesById.TryGetValue(id, out var file) && TryLoadPackage(file, out var package))
            {
                ioPackage = (IoPackage) package;
                return true;
            }

            ioPackage = null;
            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IPackage LoadPackage(string path, string archiveName, StringComparison comparison = StringComparison.Ordinal)
            => LoadPackage(path, GetArchive(archiveName, comparison));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IPackage LoadPackage(string path, IAesVfsReader archive) => LoadPackage(this[path, archive]);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IReadOnlyDictionary<string, byte[]> SavePackage(string path, string archiveName, StringComparison comparison = StringComparison.Ordinal)
            => SavePackage(path, GetArchive(archiveName, comparison));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IReadOnlyDictionary<string, byte[]> SavePackage(string path, IAesVfsReader archive)
            => SavePackage(this[path, archive]);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TrySavePackage(string path, string archiveName, [MaybeNullWhen(false)] out IReadOnlyDictionary<string, byte[]> data, StringComparison comparison = StringComparison.Ordinal)
        {
            if (TryGetGameFile(path, archiveName, out var file, comparison))
            {
                return TrySavePackage(file, out data);
            }

            data = null;
            return false;
        }

        public void PostMount()
        {
            if (Versions.Game is GAME_MisaOnline)
                MountMisaOnlineIoStores();

            var workingAes = LoadIniConfigs();
            if (workingAes || DefaultGame.EncryptionKeyGuid is null) return;

            var vfsToVerify = _mountedVfs.Keys
                .Where(it => it is { IsEncrypted: false, EncryptedFileCount: > 0 })
                .GroupBy(it => it.EncryptionKeyGuid);

            foreach (var group in vfsToVerify)
            {
                if (group.Key != DefaultGame.EncryptionKeyGuid) continue;
                foreach (var reader in group)
                {
                    _mountedVfs.TryRemove(reader, out _);
                    _unloadedVfs[reader] = null;
                    VfsUnmounted?.Invoke(reader, _unloadedVfs.Count);
                }
                _keys.TryRemove(group.Key, out _);
                _requiredKeys[group.Key] = null;
            }
        }

        private void MountMisaOnlineIoStores()
        {
            var readers = _unloadedVfs.Keys.OfType<MisaOnlineIoStoreReader>()
                .Where(reader => reader.TocResource.DirectoryIndexBufferOffset == -1).ToArray();
            if (readers.Length == 0 || !Files.TryGetValue($"{ProjectName}/AssetRegistry.bin", out var registryFile))
                return;

            Dictionary<FPackageId, string> packagePaths;
            try
            {
                LoadVirtualPaths();
                using var registryArchive = registryFile.CreateReader();
                packagePaths = MisaOnlinePackagePaths.Read(registryArchive, FixPath);
            }
            catch (Exception e)
            {
                Log.Warning(e, "Failed to recover Misa Online IoStore paths from AssetRegistry.bin");
                return;
            }

            Files.PreallocatePackageIndex(packagePaths.Count);
            var countNewMounts = 0;
            foreach (var reader in readers)
            {
                FAesKey? key = null;
                if (reader.IsEncrypted && !_keys.TryGetValue(reader.EncryptionKeyGuid, out key))
                    continue;

                reader.SetPackagePaths(packagePaths);
                reader.AesKey = key;
                TryMountReader(reader, ref countNewMounts);
            }
        }

        private void VerifyGlobalData(IAesVfsReader reader)
        {
            if (GlobalData != null || reader is not IoStoreReader ioStoreReader) return;

            if (ioStoreReader.Name.Equals("global.utoc", StringComparison.OrdinalIgnoreCase) ||
                ioStoreReader.Name.Equals("global_console_win.utoc", StringComparison.OrdinalIgnoreCase))
            {
                GlobalData = new IoGlobalData(ioStoreReader);
            }
        }

        public void UnloadAllVfs()
        {
            Files.Clear();
            foreach (var reader in _mountedVfs.Keys)
            {
                _keys.TryRemove(reader.EncryptionKeyGuid, out _);
                _requiredKeys[reader.EncryptionKeyGuid] = null;
                _mountedVfs.TryRemove(reader, out _);
                _unloadedVfs[reader] = null;
                VfsUnmounted?.Invoke(reader, _unloadedVfs.Count);
            }
        }
        public void UnloadNonStreamedVfs()
        {
            var onDemandFiles = new Dictionary<string, GameFile>(PathComparer);
            foreach (var (path, vfs) in Files)
                if (vfs is StreamedGameFile or OsGameFile)
                    onDemandFiles[path] = vfs;

            UnloadAllVfs();
            Files.AddFiles(onDemandFiles);
        }

        public List<GameFile> ScanForPackageRefs(GameFile asset)
        {
            if (asset is not FIoStoreEntry { IsUePackage: true })
                return [];

            var package = LoadPackage(asset);
            var id = FPackageId.FromName(package.Name);
            var refList = new List<GameFile>();
            foreach (var reader in MountedVfs)
            {
                if (reader is not IoStoreReader { ContainerHeader: { StoreEntries.Length: > 0 } header } ioReader)
                    continue;
                for (var i = 0; i < header.StoreEntries.Length; i++)
                {
                    if (header.StoreEntries[i].ImportedPackages.Contains(id) && ioReader.PackageIdIndex.TryGetValue(header.PackageIds[i], out var file))
                    {
                        refList.Add(file);
                    }
                }
            }
            return refList;
        }

        public FFilePackageStoreEntry? TryFindStoreEntry(FPackageId packageId)
        {
            FFilePackageStoreEntry? storeEntry = null;
            foreach (var reader in MountedVfs)
            {
                if (reader is not IoStoreReader { ContainerHeader: { StoreEntries.Length: > 0 } header })
                    continue;

                var idx = Array.IndexOf(header.PackageIds, packageId);
                if (idx != -1)
                {
                    storeEntry = header.StoreEntries[idx];
                    break;
                }
            }
            return storeEntry;
        }

        /// <summary>
        /// Finds the store entry of the optional segment of a package, which lives
        /// in the dedicated optional segment arrays of a container header.
        /// </summary>
        public FFilePackageStoreEntry? TryFindOptionalSegmentStoreEntry(FPackageId packageId)
        {
            FFilePackageStoreEntry? storeEntry = null;
            foreach (var reader in MountedVfs)
            {
                if (reader is not IoStoreReader { ContainerHeader: { OptionalSegmentStoreEntries.Length: > 0 } header })
                    continue;

                var idx = Array.IndexOf(header.OptionalSegmentPackageIds, packageId);
                if (idx != -1)
                {
                    storeEntry = header.OptionalSegmentStoreEntries[idx];
                    break;
                }
            }

            return storeEntry;
        }

        public override void Dispose()
        {
            base.Dispose();

            foreach (var reader in UnloadedVfs) reader.Dispose();
            _unloadedVfs.Clear();
            foreach (var reader in MountedVfs) reader.Dispose();
            _mountedVfs.Clear();
            _keys.Clear();
            _requiredKeys.Clear();
            GlobalData = null;
        }
    }
}
