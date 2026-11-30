using CUE4Parse.UE4.Assets.Objects;
using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Readers;
using CUE4Parse.UE4.Versions;
using Newtonsoft.Json;

namespace CUE4Parse.UE4.Assets.Exports.Rig;

public class UDNAAsset : UObject
{
    public DNAVersion Version;
    public DNAVersion LayerVersion;
    public Dictionary<string, IRawBase> Sections;
    public Dictionary<string, IRawBase> Layers;
    public Lazy<byte[]>? DNAData;
    public string? DnaFileName;

    private readonly byte[] _signature = "DNA"u8.ToArray();
    private readonly byte[] _eof = "AND"u8.ToArray();
    private long dnaStartPos;

    public override void Deserialize(FAssetArchive Ar, long validPos)
    {
        base.Deserialize(Ar, validPos);
        DnaFileName = GetOrDefault<string>(nameof(DnaFileName));

        if (FDNAAssetCustomVersion.Get(Ar) < FDNAAssetCustomVersion.Type.BeforeCustomVersionWasAdded)
            return;

        // UE6 optimized cooking (bUseOptimizedCooking, on by default): an IsValid flag, then either the minimum
        // runtime DNA inline followed by the RigLogic dump, or (FortniteMain RigLogicStreamableRuntimeDump) both
        // stored in FByteBulkData.
        if (Ar.Game >= GAME_UE6_0 && (Ar.IsLoadingFromCookedPackage || Ar.Owner is IoPackage) && GetOrDefault("bUseOptimizedCooking", true))
        {
            if (!Ar.ReadBoolean())
                return;

            var signature = Ar.ReadBytes(3);
            Ar.Position -= 3;
            if (!signature.SequenceEqual(_signature))
            {
                var minRuntimeDNA = new FByteBulkData(Ar);
                _ = new FByteBulkData(Ar); // RigLogic runtime dump
                if (minRuntimeDNA.Data is not { Length: > 0 } dnaBytes)
                    return;

                ReadDNA(new FByteArchive("MinRuntimeDNA", dnaBytes, Ar.Versions), dnaBytes.Length);
                return;
            }
        }

        ReadDNA(Ar, validPos);
    }

    private void ReadDNA(FArchive Ar, long validPos)
    {
        {
            dnaStartPos = Ar.Position;
            DNAData = new Lazy<byte[]>(() =>
            {
                Ar.Position = dnaStartPos;
                return Ar.ReadBytes((int) (validPos - dnaStartPos));
            });

            Ar.Position = dnaStartPos;
            var startPos = Ar.Position;
            var endianAr = new FArchiveBigEndian(Ar);

            var signature = endianAr.ReadBytes(3);
            if (!signature.SequenceEqual(_signature))
                throw new InvalidDataException("Invalid file start signature");

            Version = new DNAVersion(endianAr);
#if DEBUG
            Log.Debug("DNAAsset Version {0}", Version.FileVersion.ToString());
#endif
            if (Version.FileVersion < FileVersion.v23)
            {
                var sectionLookupTable = new SectionLookupTable(endianAr);
                var indexTable = new IndexTable(sectionLookupTable, Version);
                if (!ReadLayers(endianAr, Version.FileVersion, indexTable, startPos, out Sections, false))
                    return;

                var eof = endianAr.ReadBytes(3);
                if (!eof.SequenceEqual(_eof))
                    throw new InvalidDataException("Invalid end of file signature");

                if (Ar.Game is GAME_ArenaBreakoutInfinite or GAME_ArenaBreakoutMobile)
                    return;
                if (Ar.Game is GAME_AliensFireteamElite2)
                {
                    startPos = endianAr.Position;

                    signature = endianAr.ReadBytes(3);
                    if (!signature.SequenceEqual(_signature))
                        throw new InvalidDataException("Invalid layer start signature");

                    LayerVersion = new DNAVersion(endianAr);
                    sectionLookupTable = new SectionLookupTable(endianAr);
                    indexTable = new IndexTable(sectionLookupTable, Version);
                    ReadLayers(endianAr, LayerVersion.FileVersion, indexTable, startPos, out Layers, false);
                    eof = endianAr.ReadBytes(3);
                    if (!eof.SequenceEqual(_eof))
                        throw new InvalidDataException("Invalid end of file signature");
                    return;
                }
            }
            else if (Version.FileVersion >= FileVersion.v26)
            {
                var indexTable = new IndexTable(endianAr);
                ReadLayers(endianAr, Version.FileVersion, indexTable, startPos, out Sections);
                return;
            }
            else
            {
                var indexTable = new IndexTable(endianAr);
                if (!ReadLayers(endianAr, Version.FileVersion, indexTable, startPos, out Sections))
                    return;
            }

            startPos = endianAr.Position;

            signature = endianAr.ReadBytes(3);
            if (!signature.SequenceEqual(_signature))
                throw new InvalidDataException("Invalid layer start signature");

            LayerVersion = new DNAVersion(endianAr);
            var layersIndexTable = new IndexTable(endianAr);
            ReadLayers(endianAr, LayerVersion.FileVersion, layersIndexTable, startPos, out Layers);
        }
    }

    private bool ReadLayers(FArchiveBigEndian endianAr, FileVersion fileVersion, IndexTable indexTable, long startPos, out Dictionary<string, IRawBase> layers, bool validateSizes = true)
    {
        bool result = true;
        layers = new Dictionary<string, IRawBase>(indexTable.Entries.Length);
        foreach (var entry in indexTable.Entries)
        {
            endianAr.Position = startPos + entry.Offset;
            var layerStartPos = endianAr.Position;
            try
            {
                layers[entry.Id] = entry.Id switch
                {
                    "desc" => new RawDescriptor(endianAr),
                    "defn" => new RawDefinition(endianAr),
                    "dsce" => new RawDescriptorExt(endianAr, fileVersion), // v27
                    "bhvr" => new RawBehavior(endianAr),
                    "geom" => new RawGeometry(endianAr),
                    "mlbe" => new RawMachineLearnedBehaviorExt(endianAr), // v26
                    "mlbh" => new RawMachineLearnedBehavior(endianAr), // v23
                    "rbfb" => new RawRBFBehavior(endianAr), // v24
                    "rbfe" => new RawRBFBehaviorExt(endianAr), // v25
                    "jbmd" => new RawJointBehaviorMetadata(endianAr),  // v24
                    "twsw" => new RawTwistSwingBehavior(endianAr), // v24
                    _ => throw new NotSupportedException($"Type '{entry.Id}' is currently not supported")
                };
            }
            catch (Exception e)
            {
                result = false;
                Log.Error(e, "Failed to read DNA layer '{0}' correctly.", entry.Id);
            }
            finally
            {
                if (validateSizes)
                {
                    var readSize = endianAr.Position - layerStartPos;
                    var remaining = entry.Size - readSize;
                    endianAr.Position = layerStartPos + entry.Size;

                    switch (remaining)
                    {
                        case > 0:
                            Log.Debug("Did not read layer '{0}' correctly. {1} bytes remaining", entry.Id, remaining);
                            break;
                        case < 0:
                            Log.Debug("Did not read layer '{0}' correctly. Read {1} extra bytes", entry.Id, Math.Abs(remaining));
                            break;
                    }
                }
            }
        }

        return result;
    }

    protected internal override void WriteJson(JsonWriter writer, JsonSerializer serializer)
    {
        base.WriteJson(writer, serializer);

        writer.WritePropertyName(nameof(Version));
        serializer.Serialize(writer, Version);

        if (Sections is not null && Sections.TryGetValue("desc", out var descriptor))
        {
            writer.WritePropertyName("Descriptor");
            serializer.Serialize(writer, descriptor);
        }

        //writer.WritePropertyName("Definition");
        //serializer.Serialize(writer, Definition);

        //writer.WritePropertyName("Behavior");
        //serializer.Serialize(writer, Behavior);

        //writer.WritePropertyName("Geometry");
        //serializer.Serialize(writer, Geometry);

        //writer.WritePropertyName("LayerVersion");
        //serializer.Serialize(writer, LayerVersion);

        //writer.WritePropertyName("IndexTable");
        //serializer.Serialize(writer, IndexTable);

        //writer.WritePropertyName("Layers");
        //serializer.Serialize(writer, Layers);
    }
}
