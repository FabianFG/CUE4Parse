using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using CUE4Parse.FileProvider.Objects;
using CUE4Parse.FileProvider.Vfs;
using CUE4Parse.GameTypes.RL.Encryption.Aes;
using CUE4Parse.MappingsProvider;
using CUE4Parse.UE4.Assets;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Assets.Exports.Internationalization;
using CUE4Parse.UE4.Assets.Objects;
using CUE4Parse.UE4.IO;
using CUE4Parse.UE4.IO.Objects;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Objects.Engine;
using CUE4Parse.UE4.Pak.Objects;
using CUE4Parse.UE4.Plugins;
using CUE4Parse.UE4.Readers;
using CUE4Parse.UE4.Versions;
using CUE4Parse.UE4.VirtualFileSystem;
using CUE4Parse.Utils;
using Newtonsoft.Json;
using UE4Config.Parsing;

namespace CUE4Parse.FileProvider
{
    public class CustomConfigIni : ConfigIni
    {
        /// <summary>
        /// guid of the archive that owns this config
        /// </summary>
        public FGuid? EncryptionKeyGuid { get; set; }

        public CustomConfigIni(string name) : base(name) { }
    }

    public abstract class AbstractFileProvider : IFileProvider
    {
        public VersionContainer Versions { get; }
        public StringComparer PathComparer { get; }
        public StringComparison StringComparison { get; }

        public IoStoreOnDemandOptions? OnDemandOptions { get; set; }
        public FileProviderDictionary Files { get; }
        public InternationalizationDictionary Internationalization { get; }
        public IDictionary<string, string> VirtualPaths { get; }
        public IDictionary<string, string> TextureCachePaths { get; }
        public CustomConfigIni DefaultGame { get; }
        public CustomConfigIni DefaultEngine { get; }

        public ELightUnits DefaultLightUnit { get; set; } = ELightUnits.Unitless;

        public ITypeMappingsProvider? MappingsContainer { get; set; }
        public bool ReadScriptData { get; set; }
        public bool ReadShaderMaps { get; set; }
        public bool ReadNaniteData { get; set; }
        public bool SkipReferencedTextures { get; set; }
        public bool UseLazyPackageSerialization { get; set; } = true;

        public TypeMappings? MappingsForGame => MappingsContainer?.MappingsForGame;

        protected AbstractFileProvider(VersionContainer? versions = null, StringComparer? pathComparer = null)
        {
            Versions = versions ?? VersionContainer.DEFAULT_VERSION_CONTAINER;
            PathComparer = pathComparer ?? StringComparer.Ordinal;
            StringComparison = PathComparer.ToComparison();

            Files = new FileProviderDictionary();
            Internationalization = new InternationalizationDictionary(PathComparer);
            VirtualPaths = new ConcurrentDictionary<string, string>(PathComparer);
            TextureCachePaths = new ConcurrentDictionary<string, string>(PathComparer);
            DefaultGame = new CustomConfigIni(nameof(DefaultGame));
            DefaultEngine = new CustomConfigIni(nameof(DefaultEngine));
        }

        public string? GameDisplayName
        {
            get
            {
                if (string.IsNullOrEmpty(field))
                {
                    var inst = new List<InstructionToken>();
                    // account for android projects that may not set the display title
                    DefaultEngine.FindPropertyInstructions("/Script/AndroidRuntimeSettings.AndroidRuntimeSettings", "ApplicationDisplayName", inst);
                    if (inst.Count > 0 && !string.IsNullOrWhiteSpace(inst[0].Value))
                    {
                        field = inst[0].Value;
                    }

                    if (string.IsNullOrEmpty(field))
                    {
                        DefaultGame.FindPropertyInstructions("/Script/EngineSettings.GeneralProjectSettings", "ProjectDisplayedTitle", inst);
                        if (inst.Count > 0)
                        {
                            var projectMatch = Regex.Match(inst[0].Value, "^(?:NSLOCTEXT\\(\".*\", \".*\", \"(?'target'.*)\"\\)|(?:INVTEXT\\(\"(?'target'.*)\"\\))|(?'target'.*))$", RegexOptions.Singleline);
                            if (projectMatch.Groups.TryGetValue("target", out var g))
                            {
                                if (g.Value.StartsWith("LOCTABLE(\"/Game/"))
                                {
                                    var stringTablePath = g.Value.SubstringAfter("LOCTABLE(\"").SubstringBeforeLast("\",");

                                    if (UStringTable.TryGet(this, stringTablePath, out var stringTable) && stringTable.StringTable != null)
                                    {
                                        var keyName = g.Value.SubstringAfterLast(", \"").SubstringBeforeLast("\")"); // LOCTABLE("/Game/Narrative/LocalisedStrings/UI_Strings.UI_Strings", "23138_ui_pc_game_name_titlebar")
                                        var stringTableEntry = stringTable.StringTable.KeysToEntries;
                                        if (stringTableEntry.TryGetValue(keyName, out var value))
                                        {
                                            field = value;
                                        }
                                    }
                                }
                                else if (!string.IsNullOrWhiteSpace(g.Value) && g.Value != "{GameName}")
                                {
                                    field = g.Value;
                                }
                                else
                                {
                                    inst.Clear();
                                    DefaultGame.FindPropertyInstructions("/Script/EngineSettings.GeneralProjectSettings", "ProjectName", inst);
                                    if (inst.Count > 0) field = inst[0].Value;
                                }
                            }
                        }
                        else
                        {
                            DefaultGame.FindPropertyInstructions("/Script/EngineSettings.GeneralProjectSettings", "ProjectName", inst);
                            if (inst.Count > 0) field = inst[0].Value;
                        }
                    }
                }

                if (Versions.Game is GAME_Back4Blood)
                    field = "Back 4 Blood"; // They left is as LDTEXT("TEXT_UI_GameTitle")

                return field;
            }
        }

        public string ProjectName
        {
            get
            {
                if (string.IsNullOrEmpty(field))
                {
                    if (Files.Values.FirstOrDefault(it => it.Name.EndsWith(".uproject", StringComparison.OrdinalIgnoreCase))?.Path is not { } t)
                    {
                        t = Files.Values.FirstOrDefault(
                            it => it.Folder is { Length: > 0 } folder && folder[0] != '/' &&
                                  !folder.SubstringBefore('/').EndsWith("Engine", StringComparison.OrdinalIgnoreCase))?.Folder ?? string.Empty;
                    }

                    field = t.SubstringBefore('/');
                    if (PathComparer.Equals(field, "MidnightSuns"))
                        field = "CodaGame";
                }
                return field;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        protected bool TryGetGameFile(string path, IReadOnlyDictionary<string, GameFile> collection, [MaybeNullWhen(false)] out GameFile file)
        {
            var fixedPath = FixPath(path);
            if (!collection.TryGetValue(fixedPath, out file) && // any extension
                !collection.TryGetValue(fixedPath.SubstringBeforeWithLast('.') + GameFile.UePackageExtensions[1], out file) && // umap
                !collection.TryGetValue(path, out file)) // in case FixPath broke something
            {
                if (Versions.Game >= GAME_UE4_0)
                {
                    file = null;
                }
                else
                {
                    // If game is UE3 just find file that matches name
                    var nameOnly = Path.GetFileNameWithoutExtension(fixedPath);
                    file = collection.Values.FirstOrDefault(x => x.NameWithoutExtension.Equals(nameOnly, StringComparison.OrdinalIgnoreCase));
                }
            }

            return file != null;
        }

        public GameFile this[string path]
            => TryGetGameFile(path, Files, out var file)
                ? file
                : throw new KeyNotFoundException($"There is no game file with the path \"{path}\"");

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryGetGameFile(string path, [MaybeNullWhen(false)] out GameFile file) =>
            TryGetGameFile(path, Files, out file);

        public int LoadLocalization(ELanguage language = ELanguage.English, CancellationToken ct = default)
        {
            ChangeCulture(GetLanguageCode(language));
            return Internationalization.Count;
        }

        [Obsolete("use Provider.ChangeCulture instead")]
        public int LoadLocalization(string culture, CancellationToken ct = default)
        {
            ChangeCulture(culture);
            return Internationalization.Count;
        }

        public void ChangeCulture(string culture) => Internationalization.ChangeCulture(culture, Files);

        public bool TryChangeCulture(string culture)
        {
            try
            {
                ChangeCulture(culture);
                return true;
            }
            catch
            {
                return false;
            }
        }

        [Obsolete("use Internationalization.SafeGet instead")]
        public string GetLocalizedString(string @namespace, string key, string? defaultValue)
            => Internationalization.SafeGet(@namespace, key, defaultValue);

        /// <summary>
        /// TODO: get rid of this
        /// either read the culture from .locmeta files or from inis
        /// </summary>
        public string GetLanguageCode(ELanguage language)
        {
            return ProjectName.ToLowerInvariant() switch
            {
                "fortnitegame" => language switch
                {
                    ELanguage.English => "en",
                    ELanguage.French => "fr",
                    ELanguage.German => "de",
                    ELanguage.Italian => "it",
                    ELanguage.Spanish => "es",
                    ELanguage.SpanishLatin => "es-419",
                    ELanguage.Arabic => "ar",
                    ELanguage.Japanese => "ja",
                    ELanguage.Korean => "ko",
                    ELanguage.Polish => "pl",
                    ELanguage.PortugueseBrazil => "pt-BR",
                    ELanguage.Russian => "ru",
                    ELanguage.Turkish => "tr",
                    ELanguage.Chinese => "zh-CN",
                    ELanguage.TraditionalChinese => "zh-Hant",
                    _ => "en"
                },
                "worldexplorers" => language switch
                {
                    ELanguage.English => "en",
                    ELanguage.French => "fr",
                    ELanguage.German => "de",
                    ELanguage.Italian => "it",
                    ELanguage.Spanish => "es",
                    ELanguage.Japanese => "ja",
                    ELanguage.Korean => "ko",
                    ELanguage.PortugueseBrazil => "pt-BR",
                    ELanguage.Russian => "ru",
                    ELanguage.Chinese => "zh-Hans",
                    _ => "en"
                },
                "shootergame" => language switch
                {
                    ELanguage.English => "en-US",
                    ELanguage.French => "fr-FR",
                    ELanguage.German => "de-DE",
                    ELanguage.Italian => "it-IT",
                    ELanguage.Spanish => "es-ES",
                    ELanguage.SpanishMexico => "es-MX",
                    ELanguage.Arabic => "ar-AE",
                    ELanguage.Japanese => "ja-JP",
                    ELanguage.Korean => "ko-KR",
                    ELanguage.Polish => "pl-PL",
                    ELanguage.PortugueseBrazil => "pt-BR",
                    ELanguage.Russian => "ru-RU",
                    ELanguage.Turkish => "tr-TR",
                    ELanguage.Chinese => "zh-CN",
                    ELanguage.TraditionalChinese => "zh-TW",
                    ELanguage.Indonesian => "id-ID",
                    ELanguage.Thai => "th-TH",
                    ELanguage.VietnameseVietnam => "vi-VN",
                    _ => "en-US"
                },
                "stateofdecay2" => language switch
                {
                    ELanguage.English => "en-US",
                    ELanguage.AustralianEnglish => "en-AU",
                    ELanguage.French => "fr-FR",
                    ELanguage.German => "de-DE",
                    ELanguage.Italian => "it-IT",
                    ELanguage.SpanishMexico => "es-MX",
                    ELanguage.PortugueseBrazil => "pt-BR",
                    ELanguage.Russian => "ru-RU",
                    ELanguage.Chinese => "zh-CN",
                    _ => "en-US"
                },
                "oakgame" => language switch
                {
                    ELanguage.English => "en",
                    ELanguage.French => "fr",
                    ELanguage.German => "de",
                    ELanguage.Italian => "it",
                    ELanguage.Spanish => "es",
                    ELanguage.Japanese => "ja",
                    ELanguage.Korean => "ko",
                    ELanguage.PortugueseBrazil => "pt-BR",
                    ELanguage.Russian => "ru",
                    ELanguage.Chinese => "zh-Hans-CN",
                    ELanguage.TraditionalChinese => "zh-Hant-TW",
                    _ => "en"
                },
                "multiversus" => language switch
                {
                    ELanguage.English => "en",
                    ELanguage.French => "fr",
                    ELanguage.German => "de",
                    ELanguage.Italian => "it",
                    ELanguage.Spanish => "es",
                    ELanguage.SpanishLatin => "es-419",
                    ELanguage.Polish => "pl",
                    ELanguage.PortugueseBrazil => "pt-BR",
                    ELanguage.Russian => "ru",
                    ELanguage.Chinese => "zh-Hans",
                    _ => "en"
                },
                "aion2" => language switch
                {
                    ELanguage.English => "en-US",
                    ELanguage.Korean => "ko-KR",
                    ELanguage.Japanese => "ja-JP",
                    ELanguage.TraditionalChinese => "zh-TW",
                    ELanguage.Chinese => "zh-CN",
                    ELanguage.German => "de-DE",
                    ELanguage.French => "fr-FR",
                    ELanguage.Spanish => "es-ES",
                    ELanguage.PortugueseBrazil => "pt-BR",
                    ELanguage.Russian => "ru-RU",
                    _ => "en-US"
                },
                _ => language switch // https://www.alchemysoftware.com/livedocs/ezscript/Topics/Catalyst/Language.htm
                {
                    ELanguage.English => "en",
                    ELanguage.AustralianEnglish => "en-AU",
                    ELanguage.BritishEnglish => "en-GB",
                    ELanguage.French => "fr",
                    ELanguage.German => "de",
                    ELanguage.Italian => "it",
                    ELanguage.Spanish => "es",
                    ELanguage.SpanishLatin => "es-419",
                    ELanguage.SpanishMexico => "es-MX",
                    ELanguage.Arabic => "ar",
                    ELanguage.Japanese => "ja",
                    ELanguage.Korean => "ko",
                    ELanguage.Polish => "pl",
                    ELanguage.Portuguese => "pt",
                    ELanguage.PortugueseBrazil => "pt-BR",
                    ELanguage.Russian => "ru",
                    ELanguage.Turkish => "tr",
                    ELanguage.Chinese => "zh",
                    ELanguage.TraditionalChinese => "zh-Hant",
                    ELanguage.Swedish => "sv",
                    ELanguage.Thai => "th",
                    ELanguage.Indonesian => "id",
                    ELanguage.VietnameseVietnam => "vi-VN",
                    ELanguage.Zulu => "zu",
                    _ => "en"
                }
            };
        }

        private static readonly string[] _pluginExtensions = [".uplugin", ".upluginmanifest", "AssetRegistry.bin"];

        public int LoadVirtualPaths() => LoadVirtualPaths(Versions.Ver);
        public virtual int LoadVirtualPaths(FPackageFileVersion version, CancellationToken ct = default)
        {
            var pluginsRoot = $"{ProjectName}/Plugins/";
            var regex = new Regex($"^{Regex.Escape(pluginsRoot)}.+.upluginmanifest$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
            VirtualPaths.Clear();
            ct.ThrowIfCancellationRequested();
            var matchingPlugins = new Stack<GameFile>();
            foreach (var file in Files.Values)
            {
                ct.ThrowIfCancellationRequested();
                foreach (var suffix in _pluginExtensions)
                {
                    if (file.Name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    {
                        matchingPlugins.Push(file);
                        break;
                    }
                }
            }

            foreach (var gameFile in matchingPlugins)
            {
                ct.ThrowIfCancellationRequested();

                switch (gameFile.Extension)
                {
                    case "upluginmanifest":
                    {
                        if (!regex.IsMatch(gameFile.Path) || gameFile.SafeCreateReader() is not { } stream)
                            continue;
                        using var reader = new StreamReader(stream);
                        var manifest = JsonConvert.DeserializeObject<UPluginManifest>(reader.ReadToEnd());

                        foreach (var content in manifest?.Contents ?? [])
                        {
                            ct.ThrowIfCancellationRequested();

                            if (content.Descriptor?.CanContainContent != true || content.File is null)
                                continue;

                            var virtPath = content.File.SubstringAfterLast('/').SubstringBeforeLast('.');
                            var path = content.File.Replace("../../../", string.Empty).SubstringBeforeLast('/');
                            VirtualPaths[virtPath] = path;
                        }
                        break;
                    }
                    case "uplugin":
                    {
                        if (VirtualPaths.ContainsKey(gameFile.NameWithoutExtension) || gameFile.SafeCreateReader() is not { } stream)
                            continue;
                        using var reader = new StreamReader(stream);
                        var pluginFile = JsonConvert.DeserializeObject<UPluginDescriptor>(reader.ReadToEnd());
                        if (!pluginFile!.CanContainContent)
                            continue;

                        VirtualPaths[gameFile.NameWithoutExtension] = gameFile.Directory;
                        break;
                    }
                    default:
                        if (gameFile.Directory.StartsWith(pluginsRoot, StringComparison.OrdinalIgnoreCase))
                        {
                            VirtualPaths.TryAdd(gameFile.Directory.SubstringAfterLast('/'), gameFile.Directory);
                        }
                        break;
                }
            }

            return VirtualPaths.Count;
        }

        protected bool LoadIniConfigs()
        {
            if (TryGetGameFile("/Game/Config/DefaultGame.ini", out var defaultGame))
            {
                if (defaultGame is VfsEntry { Vfs: IAesVfsReader aesVfsReader }) DefaultGame.EncryptionKeyGuid = aesVfsReader.EncryptionKeyGuid;
                if (defaultGame.TryCreateReader(out var gameAr))
                {
                    DefaultGame.Sections.Clear();
                    DefaultGame.Read(new StreamReader(gameAr));
                }
                gameAr?.Dispose();

                Internationalization.InitFromIni(DefaultGame, this);
            }
            if (TryGetGameFile("/Game/Config/DefaultEngine.ini", out var defaultEngine))
            {
                if (defaultEngine is VfsEntry { Vfs: IAesVfsReader aesVfsReader }) DefaultEngine.EncryptionKeyGuid = aesVfsReader.EncryptionKeyGuid;
                if (defaultEngine.TryCreateReader(out var engineAr))
                {
                    DefaultEngine.Sections.Clear();
                    DefaultEngine.Read(new StreamReader(engineAr));
                }
                engineAr?.Dispose();

                foreach (var token in DefaultEngine.Sections.FirstOrDefault(s => s.Name == "ConsoleVariables")?.Tokens ?? [])
                {
                    if (token is not InstructionToken { InstructionType: InstructionType.Set } it) continue;
                    var boolValue = it.Value.Equals("1");

                    switch (it.Key)
                    {
                        case "a.StripAdditiveRefPose":
                        case "r.StaticMesh.KeepMobileMinLODSettingOnDesktop":
                        case "r.SkeletalMesh.KeepMobileMinLODSettingOnDesktop":
                            Versions[it.Key[2..]] = boolValue;
                            continue;
                    }
                }

                foreach (ConfigIniSection section in DefaultEngine.Sections)
                {
                    if (section.Name != "/Script/Engine.RendererSettings") continue;

                    if (section.Tokens.FirstOrDefault(tk => tk is InstructionToken it && it.Key == "r.DefaultFeature.LightUnits") is InstructionToken lightUnits && int.TryParse(lightUnits.Value, out int unit))
                    {
                        DefaultLightUnit = (ELightUnits)unit;
                    }
                }
            }
            return DefaultGame.Sections.Any(x => x.Name == "/Script/EngineSettings.GeneralProjectSettings");
        }

        public string FixPath(string path)
        {
            path = path.Replace('\\', '/');
            if (path[0] == '/') path = path[1..]; // remove leading slash

            var lastPart = path.AsSpan().SubstringAfterLast('/');
            var dotIndex = lastPart.IndexOf('.');
            // This part is only for FSoftObjectPaths and not really needed anymore internally, but it's still in here for user input
            if (dotIndex >= 0 && lastPart[..dotIndex].SequenceEqual(lastPart[(dotIndex + 1)..]))
            {
                path = string.Concat(path.SubstringBeforeWithLast('/'), lastPart[..dotIndex]);
                dotIndex = -1;
            }

            if (path[^1] != '/' && dotIndex < 0 && Versions.Game >= GAME_UE4_0)
                path += "." + GameFile.UePackageExtensions[0]; // uasset

            var ret = path;
            var slashIndex = path.IndexOf('/');
            var root = slashIndex < 0 ? path : path[..slashIndex];
            var tree = path.AsSpan(slashIndex + 1);
            if (PathComparer.Equals(root, "Game") || PathComparer.Equals(root, "Engine"))
            {
                var projectName = PathComparer.Equals(root, "Engine") ? "Engine" : ProjectName;
                var root2 = tree.SubstringBefore('/').ToString();
                if (PathComparer.Equals(root2, "Config") ||
                    PathComparer.Equals(root2, "Content") ||
                    PathComparer.Equals(root2, "Plugins"))
                {
                    ret = string.Concat(projectName, "/", tree);
                }
                else
                {
                    ret = string.Concat(projectName, "/Content/", tree);
                }
            }
            else if (PathComparer.Equals(root, ProjectName))
            {
                // everything should be good
            }
            // Check IoStore by package ID first because a loose .uplugin can point to the wrong folder
            else if (this is IVfsFileProvider vfs &&
                     (path.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".umap", StringComparison.OrdinalIgnoreCase)) &&
                     vfs.FilesById.TryGetValue(FPackageId.FromName("/" + path.SubstringBeforeLast('.')), out var package))
            {
                ret = package.Path;
            }
            else if (VirtualPaths.TryGetValue(root, out var use))
            {
                ret = string.Concat(use, "/Content/", tree);
            }
            else if (PathComparer.Equals(ProjectName, "FortniteGame"))
            {
                ret = string.Concat(ProjectName, $"/Plugins/GameFeatures/{root}/Content/", tree);
            }

            return ret;
        }

        #region SaveAsset Methods
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public byte[] SaveAsset(string path) => SaveAsset(this[path]);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public byte[] SaveAsset(GameFile file) => file.Read();

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Task<byte[]> SaveAssetAsync(string path) => SaveAssetAsync(this[path]);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public async Task<byte[]> SaveAssetAsync(GameFile file) => await file.ReadAsync().ConfigureAwait(false);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TrySaveAsset(string path, [MaybeNullWhen(false)] out byte[] data)
        {
            if (TryGetGameFile(path, out var file))
            {
                return TrySaveAsset(file, out data);
            }

            data = null;
            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TrySaveAsset(GameFile file, [MaybeNullWhen(false)] out byte[] data)
        {
            data = file.SafeRead();
            return data != null;
        }
        #endregion

        #region CreateReader Methods
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public FArchive CreateReader(string path) => this[path].CreateReader();

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Task<FArchive> CreateReaderAsync(string path) => this[path].CreateReaderAsync();

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryCreateReader(string path, [MaybeNullWhen(false)] out FArchive reader)
        {
            reader = null;
            if (TryGetGameFile(path, out var file))
            {
                reader = file.SafeCreateReader();
            }

            return reader != null;
        }
        #endregion

        #region LoadPackage Methods
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IPackage LoadPackage(string path) => LoadPackage(this[path]);

        /// <summary>
        /// Wraps the first payload of each kind into the deferred readers the package constructors
        /// take. Payloads are resolved when bulk data is actually read, not when the package loads.
        /// </summary>
        private static (Func<FByteBulkDataHeader?, FArchive?>? Ubulk, Func<FByteBulkDataHeader?, FArchive?>? Uptnl) GetPayloadReaders(
            IReadOnlyList<GameFile> ubulks, IReadOnlyList<GameFile> uptnls)
        {
            var ubulk = ubulks.Count > 0 ? new Func<FByteBulkDataHeader?, FArchive?>(header => ubulks[0].SafeCreateReader(header)) : null;
            var uptnl = uptnls.Count > 0 ? new Func<FByteBulkDataHeader?, FArchive?>(header => uptnls[0].SafeCreateReader(header)) : null;
            return (ubulk, uptnl);
        }

        public virtual IPackage LoadPackage(GameFile file)
        {
            if (!file.IsUePackage) throw new ArgumentException("cannot load non-UE package", nameof(file));
            Files.FindPayloads(file, out var uexp, out var ubulks, out var uptnls);

            var archiveName = (file as VfsEntry)?.Vfs.Name;
            var uasset = file.CreateReader();
            var (lazyUbulk, lazyUptnl) = GetPayloadReaders(ubulks, uptnls);

            return file switch
            {
                FPakEntry or VersionedGameFile => new Package(uasset, uexp?.CreateReader(), lazyUbulk, lazyUptnl, this, UseLazyPackageSerialization, archiveName),
                FIoStoreEntry ioStoreEntry when this is IVfsFileProvider vfsFileProvider => new IoPackage(uasset, ioStoreEntry.IoStoreReader.ContainerHeader, lazyUbulk, lazyUptnl, vfsFileProvider, FindOptionalSegment(ioStoreEntry), archiveName),
                _ => throw new NotImplementedException($"type {file.GetType()} is not supported")
            };
        }

        /// <summary>
        /// Resolves the cooked optional segment of an IoStore package. Unreal Engine
        /// requests and loads it together with the package and merges both into a single package, so
        /// we hand it over to <see cref="IoPackage"/> which does the same.
        /// </summary>
        private IoOptionalSegment? FindOptionalSegment(FIoStoreEntry entry)
        {
            if (entry.IsOptionalSegmentPackage || !entry.IsPackageData) return null;
            if (!Files.TryGetOptionalSegmentPackage(entry.ChunkId.AsPackageId(), out var file)) return null;
            if (file is not FIoStoreEntry optionalEntry || ReferenceEquals(optionalEntry, entry) || !optionalEntry.IsUePackage) return null;

            try
            {
                Files.FindPayloads(optionalEntry, out _, out var ubulks, out var uptnls);
                var (lazyUbulk, lazyUptnl) = GetPayloadReaders(ubulks, uptnls);

                return new IoOptionalSegment(optionalEntry.CreateReader(), lazyUbulk, lazyUptnl, optionalEntry.IoStoreReader.ContainerHeader);
            }
            catch (Exception e)
            {
                Log.Warning(e, "Failed to load the optional segment {Path} of {Package}", optionalEntry.Path, entry.Path);
                return null;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Task<IPackage> LoadPackageAsync(string path) => LoadPackageAsync(this[path]);
        public virtual async Task<IPackage> LoadPackageAsync(GameFile file)
        {
            if (!file.IsUePackage) throw new ArgumentException("cannot load non-UE package", nameof(file));
            Files.FindPayloads(file, out var uexp, out var ubulks, out var uptnls);

            var archiveName = (file as VfsEntry)?.Vfs.Name;
            var uasset = await file.CreateReaderAsync().ConfigureAwait(false);
            var (lazyUbulk, lazyUptnl) = GetPayloadReaders(ubulks, uptnls);

            switch (file)
            {
                case FPakEntry or VersionedGameFile:
                    var uexpAr = uexp != null ? await uexp.CreateReaderAsync().ConfigureAwait(false) : null;
                    return new Package(uasset, uexpAr, lazyUbulk, lazyUptnl, this, UseLazyPackageSerialization, archiveName);
                case FIoStoreEntry ioStoreEntry when this is IVfsFileProvider vfsFileProvider:
                    return new IoPackage(uasset, ioStoreEntry.IoStoreReader.ContainerHeader, lazyUbulk, lazyUptnl, vfsFileProvider, FindOptionalSegment(ioStoreEntry), archiveName);
                default:
                    throw new NotImplementedException($"type {file.GetType()} is not supported");
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryLoadPackage(string path, [MaybeNullWhen(false)] out IPackage package)
        {
            if (TryGetGameFile(path, out var file))
            {
                return TryLoadPackage(file, out package);
            }

            package = null;
            return false;
        }

        public bool TryLoadPackages(string path, out List<IPackage> packages)
        {
            packages = [];
            if (Files.TryGetValues(FixPath(path), out var files))
            {
                foreach (var file in files)
                {
                    if (TryLoadPackage(file, out var package) && package is not null)
                    {
                        packages.Add(package);
                    }
                }
            }

            return packages.Count > 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryLoadPackage(GameFile file, [MaybeNullWhen(false)] out IPackage package)
        {
            try
            {
                package = LoadPackage(file);
            }
            catch
            {
                package = null;
            }
            return package != null;
        }
        #endregion

        #region SavePackage Methods
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IReadOnlyDictionary<string, byte[]> SavePackage(string path) => SavePackage(this[path]);
        public IReadOnlyDictionary<string, byte[]> SavePackage(GameFile file)
        {
            // decompress or decrypt the package before returning bytes
            if (Versions.Game < GAME_UE4_0)
            {
                if (file.IsUePackage)
                {
                    using var upkAr = file.CreateReader();
                    var dictdecrypted = new Dictionary<string, byte[]> { { file.Path, Package.GetDecryptedData(upkAr) } };
                    return dictdecrypted;
                }

                if (file.Extension == "ewem")
                {
                    using var upkAr = file.CreateReader();
                    var data = SaveAsset(file);
                    RocketLeagueAes.Decrypt(data, 0, 0, false, out byte[] decryptedData);
                    var dictdecrypted = new Dictionary<string, byte[]> { { file.Path, decryptedData } };
                    return dictdecrypted;
                }
            }

            Files.FindPayloads(file, out var uexp, out var ubulks, out var uptnls, true);

            var dict = new Dictionary<string, byte[]>();
            AddFileWithPayloads(dict, file, uexp, ubulks, uptnls);
            AddOptionalSegmentFiles(file, dict);

            return dict;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public async Task<IReadOnlyDictionary<string, byte[]>> SavePackageAsync(string path) => await SavePackageAsync(this[path]).ConfigureAwait(false);
        public async Task<IReadOnlyDictionary<string, byte[]>> SavePackageAsync(GameFile file)
        {
            Files.FindPayloads(file, out var uexp, out var ubulks, out var uptnls, true);

            var dict = new Dictionary<string, byte[]>();
            await AddFileWithPayloadsAsync(dict, file, uexp, ubulks, uptnls).ConfigureAwait(false);
            AddOptionalSegmentFiles(file, dict);

            return dict;
        }

        /// <summary>
        /// Reads a file and every payload that belongs to it into <paramref name="dict"/>, keyed by path.
        /// </summary>
        private static void AddFileWithPayloads(Dictionary<string, byte[]> dict, GameFile file,
            GameFile? uexp, IReadOnlyList<GameFile> ubulks, IReadOnlyList<GameFile> uptnls)
        {
            dict[file.Path] = file.Read();
            if (uexp != null) dict[uexp.Path] = uexp.Read();
            foreach (var ubulk in ubulks) dict[ubulk.Path] = ubulk.Read();
            foreach (var uptnl in uptnls) dict[uptnl.Path] = uptnl.Read();
        }

        /// <inheritdoc cref="AddFileWithPayloads"/>
        private static async Task AddFileWithPayloadsAsync(Dictionary<string, byte[]> dict, GameFile file,
            GameFile? uexp, IReadOnlyList<GameFile> ubulks, IReadOnlyList<GameFile> uptnls)
        {
            dict[file.Path] = await file.ReadAsync().ConfigureAwait(false);
            if (uexp != null) dict[uexp.Path] = await uexp.ReadAsync().ConfigureAwait(false);
            foreach (var ubulk in ubulks) dict[ubulk.Path] = await ubulk.ReadAsync().ConfigureAwait(false);
            foreach (var uptnl in uptnls) dict[uptnl.Path] = await uptnl.ReadAsync().ConfigureAwait(false);
        }

        private void AddOptionalSegmentFiles(GameFile file, Dictionary<string, byte[]> dict)
        {
            if (file is not FIoStoreEntry ioEntry || ioEntry.IsOptionalSegmentPackage) return;
            if (!Files.TryGetOptionalSegmentPackage(ioEntry.ChunkId.AsPackageId(), out var optionalFile)) return;
            if (optionalFile is not FIoStoreEntry optionalEntry) return;

            Files.FindPayloads(optionalEntry, out var optionalUexp, out var optionalUbulks, out var optionalUptnls, true);
            AddFileWithPayloads(dict, optionalEntry, optionalUexp, optionalUbulks, optionalUptnls);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TrySavePackage(string path, [MaybeNullWhen(false)] out IReadOnlyDictionary<string, byte[]> data)
        {
            if (TryGetGameFile(path, out var file))
            {
                return TrySavePackage(file, out data);
            }

            data = null;
            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TrySavePackage(GameFile file, [MaybeNullWhen(false)] out IReadOnlyDictionary<string, byte[]> data)
        {
            try
            {
                data = SavePackage(file);
            }
            catch
            {
                data = null;
            }
            return data != null;
        }
        #endregion

        #region LoadObject Methods
        private ValueTuple<string, string> GetPathName(string path)
        {
            var index = path.LastIndexOf('.');
            string objectName;
            if (index == -1)
            {
                objectName = path.SubstringAfterLast('/');
            }
            else
            {
                objectName = path[(index + 1)..];
                path = path[..index];
            }
            return (path, objectName);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public UObject LoadPackageObject(string path) => LoadPackageObject<UObject>(path);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T LoadPackageObject<T>(string path) where T : UObject => LoadPackageObject<T>(GetPathName(path));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public UObject LoadPackageObject(string path, string objectName) => LoadPackageObject<UObject>(path, objectName);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T LoadPackageObject<T>(string path, string objectName) where T : UObject => LoadPackageObject<T>((path, objectName));

        private T LoadPackageObject<T>(ValueTuple<string, string> pathName) where T : UObject
        {
            ArgumentException.ThrowIfNullOrEmpty("path", pathName.Item1);
            ArgumentException.ThrowIfNullOrEmpty("objectName", pathName.Item2);

            var package = LoadPackage(pathName.Item1);
            return package.GetExport<T>(pathName.Item2, StringComparison);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public async Task<UObject> LoadPackageObjectAsync(string path) => await LoadPackageObjectAsync<UObject>(path).ConfigureAwait(false);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public async Task<T> LoadPackageObjectAsync<T>(string path) where T : UObject => await LoadPackageObjectAsync<T>(GetPathName(path)).ConfigureAwait(false);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public async Task<UObject> LoadPackageObjectAsync(string path, string objectName) => await LoadPackageObjectAsync<UObject>(path, objectName).ConfigureAwait(false);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public async Task<T> LoadPackageObjectAsync<T>(string path, string objectName) where T : UObject => await LoadPackageObjectAsync<T>((path, objectName)).ConfigureAwait(false);

        private async Task<T> LoadPackageObjectAsync<T>(ValueTuple<string, string> pathName) where T : UObject
        {
            ArgumentException.ThrowIfNullOrEmpty("path", pathName.Item1);
            ArgumentException.ThrowIfNullOrEmpty("objectName", pathName.Item2);

            var package = await LoadPackageAsync(pathName.Item1).ConfigureAwait(false);
            return package.GetExport<T>(pathName.Item2, StringComparison);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public UObject? SafeLoadPackageObject(string path) => SafeLoadPackageObject<UObject>(path);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T? SafeLoadPackageObject<T>(string path) where T : UObject => SafeLoadPackageObject<T>(GetPathName(path));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public UObject? SafeLoadPackageObject(string path, string objectName) => SafeLoadPackageObject<UObject>(path, objectName);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T? SafeLoadPackageObject<T>(string path, string objectName) where T : UObject => SafeLoadPackageObject<T>((path, objectName));

        private T? SafeLoadPackageObject<T>(ValueTuple<string, string> pathName) where T : UObject
        {
            try
            {
                if (!TryGetGameFile(pathName.Item1, out var file)) return null;
                return LoadPackage(file).GetExport<T>(pathName.Item2, StringComparison);
            }
            catch
            {
                return null;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public async Task<UObject?> SafeLoadPackageObjectAsync(string path) => await SafeLoadPackageObjectAsync<UObject>(path).ConfigureAwait(false);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public async Task<T?> SafeLoadPackageObjectAsync<T>(string path) where T : UObject => await SafeLoadPackageObjectAsync<T>(GetPathName(path)).ConfigureAwait(false);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public async Task<UObject?> SafeLoadPackageObjectAsync(string path, string objectName) => await SafeLoadPackageObjectAsync<UObject>(path, objectName).ConfigureAwait(false);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public async Task<T?> SafeLoadPackageObjectAsync<T>(string path, string objectName) where T : UObject => await SafeLoadPackageObjectAsync<T>((path, objectName)).ConfigureAwait(false);

        protected async Task<T?> SafeLoadPackageObjectAsync<T>(ValueTuple<string, string> pathName) where T : UObject
        {
            try
            {
                if (!TryGetGameFile(pathName.Item1, out var file)) return null;
                var package = await LoadPackageAsync(file).ConfigureAwait(false);
                return package.GetExport<T>(pathName.Item2, StringComparison);
            }
            catch
            {
                return null;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryLoadPackageObject(string path, [MaybeNullWhen(false)] out UObject export) => TryLoadPackageObject<UObject>(path, out export);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryLoadPackageObject<T>(string path, [MaybeNullWhen(false)] out T export) where T : UObject
        {
            export = SafeLoadPackageObject<T>(path);
            return export != null;
        }

        [Obsolete("use LoadPackage().GetExports() instead")]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IEnumerable<UObject> LoadPackageObjects(string path)
        {
            var package = LoadPackage(path);
            return package.GetExports();
        }

        [Obsolete("use LoadPackageAsync().GetExports() instead")]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public async Task<IEnumerable<UObject>> LoadPackageObjectsAsync(string path)
        {
            var package = await LoadPackageAsync(path).ConfigureAwait(false);
            return package.GetExports();
        }
        #endregion

        public virtual void Dispose()
        {
            Files.Clear();
            VirtualPaths.Clear();
            Internationalization.Clear();
        }
    }
}
