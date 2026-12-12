using CUE4Parse.MappingsProvider;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Assets.Exports.Actor;
using CUE4Parse.UE4.Assets.Objects;
using CUE4Parse.UE4.Assets.Objects.Properties;
using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Objects.Engine;
using CUE4Parse.UE4.Objects.UObject;

namespace CUE4Parse.GameTypes.MisaOnline;

internal static class MisaOnlineBlueprintActor
{
    // The 42ab7891 native seed table omits these Blueprint classes. Match the complete
    // encoded property header for each verified set of overrides before reading values.
    private static readonly byte[] Corner = Convert.FromHexString("E36C921A");
    private static readonly byte[] Fog = Convert.FromHexString("61D1ED1E87F66512E354E072565D");
    private static readonly byte[] FogWithMaps = Convert.FromHexString("61D1825B2C29526CD49344DB835104E1CA31");
    private static readonly byte[] FogWithAtmosphere = Convert.FromHexString("61D1825B2C29526CD49344DB5E7608F1D02BF915");
    private static readonly byte[] FogWithTint = Convert.FromHexString("61D1ED1E87F66512E3540D780CFB9A9416DEF915");

    private static readonly byte[] CornerDefaults = Convert.FromHexString("AFD1");
    private static readonly byte[] FogDefaults = Convert.FromHexString("813915F0CA6FE5FB3D915C345E76F142C9317928782261496F8133EC56F5EE6228B4");

    public static bool TryRead(UObject obj, UStruct type, FAssetArchive Ar, long validPos)
    {
        if (type is not UBlueprintGeneratedClass bp ||
            bp.Name is not ("BP_MisaMapCornerPoint_C" or "BP_EasyFog_C") ||
            !Ar.Versions.Options.TryGetValue(MisaOnlineUnversionedHeaderCipher.OptionName, out var enabled) || !enabled ||
            !Ar.IsLoadingFromCookedPackage || Ar.Owner?.Mappings is not { } mappings ||
            MisaOnlineUnversionedHeaderCipher.HasSeed(bp.Name))
            return false;

        var defaults = obj.Flags.HasFlag(EObjectFlags.RF_ClassDefaultObject);
        if (!defaults && (obj is not AActor || obj.Outer?.Class?.Name.Text != "Level")) return false;

        var start = Ar.Position;
        var size = validPos - start;
        if (size < CornerDefaults.Length || validPos > Ar.Length) return false;

        var header = Ar.ReadSpan((int) Math.Min(size, FogDefaults.Length));
        Ar.Position = start;
        var schema = new SerializedStruct(mappings, bp);
        var fields = new List<FPropertyTag>();
        long propertiesEnd;

        if (bp.Name == "BP_MisaMapCornerPoint_C" && bp.SuperStruct.Name == "MisaMapTargetPoint" &&
            schema.PropertyCount == 0 && schema.TryGetValue(0, out var corner) &&
            corner.MappingType.EnumName == "EMisaMapCornerType")
        {
            var layout = defaults ? CornerDefaults : Corner;
            if (!header.StartsWith(layout)) return false;
            RequireSize(layout.Length + sizeof(int) + (defaults ? 0 : 1));
            Ar.Position += layout.Length;
            Read("RootComponent");
            if (!defaults) fields.Add(new FPropertyTag(Ar, corner, ReadType.NORMAL));
        }
        else if (bp.Name == "BP_EasyFog_C" && bp.SuperStruct.Name == "Actor" && schema.PropertyCount == 33)
        {
            // The other EasyFog Blueprint has 31 fields and a different schema.
            if (defaults)
            {
                if (!header.StartsWith(FogDefaults)) return false;
                RequireSize(FogDefaults.Length + 107);
                Ar.Position += FogDefaults.Length;
                ReadFogDefaults();
            }
            else
            {
                var layout = header.StartsWith(Fog) ? Fog :
                    header.StartsWith(FogWithMaps) ? FogWithMaps :
                    header.StartsWith(FogWithAtmosphere) ? FogWithAtmosphere :
                    header.StartsWith(FogWithTint) ? FogWithTint : null;
                if (layout == null) return false;

                var maps = layout == FogWithMaps || layout == FogWithAtmosphere;
                var tint = layout == FogWithTint;
                var atmosphere = tint || layout == FogWithAtmosphere;
                RequireSize(layout.Length + 48 + (maps ? 8 : 0) + (atmosphere ? 8 : 0) + (tint ? 20 : 0));
                Ar.Position += layout.Length;
                Read("DefaultSceneRoot");
                Read("Fog Density");
                if (maps) Read("Opacity Map");
                Read("Billboard");
                Read("FlowmapSpeed");
                if (Ar.Peek<int>() != 3) throw new InvalidDataException("Unexpected EasyFog component count");
                Read("BlueprintCreatedComponents");
                Read("FogCard");
                if (atmosphere) Read("Use Atmosphere Color");
                if (tint) Read("Geometry Fading Distance");
                Read("RootComponent");
                if (maps) Read("Normal Map");
                Read("Fog Material Instance");
                if (tint) Read("Base Color Tint");
            }
        }
        else return false;

        if (Ar.Position != propertiesEnd)
            throw new InvalidDataException($"Unexpected property size for {obj.Name}");
        if (!defaults || bp.Name == "BP_MisaMapCornerPoint_C")
        {
            var root = fields.Find(p => p.Name.Text == "RootComponent")?.Tag as ObjectProperty;
            if (root?.Value is not { IsExport: true } index || index.ResolvedObject?.Outer is not { } owner ||
                owner.Name.Text != obj.Name || !Equals(owner.Outer, obj.Outer))
                throw new InvalidDataException($"Invalid root component for {obj.Name}");
        }

        obj.Properties.Clear();
        obj.Properties.AddRange(fields);
        return true;

        // Class defaults end with the sparse data reference. Placed actors carry
        // ObjectGuid presence, cooked label and two GUIDs, read by UObject/AActor.
        void RequireSize(int bytes)
        {
            propertiesEnd = start + bytes;
            var remaining = validPos - propertiesEnd;
            if (defaults)
            {
                if (remaining != sizeof(int))
                    throw new InvalidDataException($"Invalid class default size for {obj.Name}");
                return;
            }

            const int trailerSize = 3 * sizeof(int) + 2 * 16;
            if (remaining < trailerSize)
                throw new InvalidDataException($"Truncated actor data for {obj.Name}");

            Ar.Position = propertiesEnd;
            var hasGuid = Ar.Read<int>();
            var cooked = Ar.Read<int>();
            var length = Ar.Read<int>();
            Ar.Position = start;
            var labelBytes = length < 0 ? -2L * length : length;
            if (hasGuid != 0 || cooked != 1 || remaining != trailerSize + labelBytes)
                throw new InvalidDataException($"Unexpected cooked actor trailer for {obj.Name}");
        }

        void Read(string name)
        {
            for (Struct? current = schema; current != null; current = current.Super.Value)
            {
                foreach (var prop in current.Properties.Values)
                {
                    if (prop.Name != name) continue;
                    fields.Add(new FPropertyTag(Ar, prop, ReadType.NORMAL));
                    return;
                }
            }
            throw new InvalidDataException($"Missing {bp.Name} property {name}");
        }

        void ReadFogDefaults()
        {
            // Only expose defaults confirmed by the component material overrides,
            // texture imports and native nested struct headers.
            Read("Fog Density");
            Read("Emissive Intensity");
            Read("Opacity Map");
            Read("FlowmapIntensity");
            Read("Flowmap");
            ReadUnmappedDefault();
            Read("FlowmapSpeed");
            Read("BaseColorContrast");
            Read("FlowmapTiling");
            Read("Wind Noise Tiling");
            Read("Base Color Intensity");
            Read("Base Color Map");
            Read("Geometry Fading Distance");
            Read("PrimaryActorTick");
            Read("Wind Speed Y");
            Read("Normal Map");
            Read("Camera Fading Distance");
            Read("systemTickRatePerSecond");
            ReadUnmappedDefault();
            Read("UberGraphFrame");
            Read("Base Color Tint");
            Read("Wind Speed X");
            Log.Warning("Misa Online: two zero bytes in the class defaults of {Name} remain unmapped", obj.Name);
        }

        void ReadUnmappedDefault()
        {
            // The two single-byte defaults have no verified property names.
            if (Ar.Read<byte>() != 0)
                throw new InvalidDataException($"Unexpected nonzero default for {obj.Name} at {Ar.Position - 1}");
        }
    }
}
