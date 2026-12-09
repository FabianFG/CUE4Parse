using System.Collections;
using System.Reflection;
using CUE4Parse.GameTypes.BioshockInfinite.Assets.Objects.Properties;
using CUE4Parse.GameTypes.Borderlands4.Assets.Objects.Properties;
using CUE4Parse.GameTypes.FN.Assets.Exports;
using CUE4Parse.GameTypes.OuterWorlds2.Properties;
using CUE4Parse.GameTypes.OuterWorlds2.Readers;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Assets.Utils;
using CUE4Parse.UE4.Objects.UObject;
using CUE4Parse.UE4.Versions;
using CUE4Parse.Utils;
using Newtonsoft.Json;

namespace CUE4Parse.UE4.Assets.Objects.Properties;

public enum ReadType : byte
{
    ZERO,
    NORMAL,
    MAP,
    ARRAY,
    OPTIONAL,
    RAW,
}

public abstract class FPropertyTagType<T> : FPropertyTagType
{
    public T? Value { get; internal set; }

    public override object? GenericValue => Value;

    public override string ToString() => Value != null ? $"{Value.ToString()} ({GetType().Name})" : string.Empty;
}

[JsonConverter(typeof(FPropertyTagTypeConverter))]
public abstract class FPropertyTagType
{
    public abstract object? GenericValue { get; }
    public object? GetValue(Type type)
    {
        var generic = GenericValue;

        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type.IsInstanceOfType(generic))
        {
            return generic;
        }

        switch (this)
        {
            case FPropertyTagType<FScriptStruct> structProp when type.IsInstanceOfType(structProp.Value!.StructType):
                return structProp.Value.StructType;
            case FPropertyTagType<FScriptStruct> {Value.StructType: FStructFallback fallback} when type.GetCustomAttribute<StructFallback>() != null:
                return fallback.MapToClass(type);
            case FPropertyTagType<UScriptArray> arrayProp when type.IsArray:
                return CreateArray(type, arrayProp.Value!.Properties);
            case FPropertyTagType<UScriptSet> setProp when type.IsArray:
                return CreateArray(type, setProp.Value!.Properties);
            case FPropertyTagType<UScriptArray> arrayProp when typeof(IList).IsAssignableFrom(type):
                return CreateList(type, arrayProp.Value!.Properties);
            case FPropertyTagType<UScriptSet> setProp when typeof(IList).IsAssignableFrom(type):
                return CreateList(type, setProp.Value!.Properties);
            case FPropertyTagType<FPackageIndex> objProp when typeof(UObject).IsAssignableFrom(type):
                if (objProp.Value!.TryLoad(out var objExport) && type.IsInstanceOfType(objExport))
                    return objExport;
                return null;
            case FPropertyTagType<FPackageIndex> objProp when typeof(ResolvedObject).IsAssignableFrom(type):
                return objProp.Value!.ResolvedObject;
            case FPropertyTagType<FSoftObjectPath> softObjProp when typeof(UObject).IsAssignableFrom(type):
                if (softObjProp.Value.TryLoad(out var softExport) && type.IsInstanceOfType(softExport))
                    return softExport;
                return null;
            case FPropertyTagType<FSoftObjectPath> softObjProp when typeof(ResolvedObject).IsAssignableFrom(type):
                if (softObjProp.Value!.TryLoad(out var loadedObject))
                    return new ResolvedLoadedObject(loadedObject);
                return null;
            case EnumProperty enumProp when type.IsEnum:
                var storedEnum = enumProp.Value.Text;
                var search = storedEnum.SubstringAfter("::"); // Strip enum name on namespaced and enum class enums
                var values = type.GetEnumNames();
                var idx = Array.FindIndex(values, it => it == search);
                return idx == -1 ? null : type.GetEnumValues().GetValue(idx);
            case ByteProperty byteProp when type.IsEnum:
                return Enum.ToObject(type, byteProp.Value);
            case FPropertyTagType<UScriptMap> mapProp when type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Dictionary<,>):
                return CreateDictionary(type, mapProp.Value!.Properties);
            case OptionalProperty optionalProperty:
                return optionalProperty.Value?.GetValue(type);
            case AssetObjectProperty assetObjectProp when typeof(FSoftObjectPath).IsAssignableFrom(type):
                var str = assetObjectProp.Value;
                if (str is null or "None") return new FSoftObjectPath();
                var index = str.LastIndexOf('.');
                var (path, substring) = index == -1 ? (str, "") : (str[..index], str[(index+1)..]);
                return new FSoftObjectPath(path, substring, assetObjectProp.Owner);
            case FloatProperty when type == typeof(double):
                return (double)(float)GenericValue;
            case DoubleProperty when type == typeof(double):
                return (float)(double)GenericValue;
            default:
                Log.Warning("Incorrect type conversion from {0} to {1}", this, type);
                return null;
        }
    }

    private IDictionary CreateDictionary(Type type, Dictionary<FPropertyTagType, FPropertyTagType?> properties)
    {
        var typeArgs = type.GetGenericArguments();
        var keyType = typeArgs[0];
        var valueType = typeArgs[1];
        var dictType = typeof(Dictionary<,>).MakeGenericType(keyType, valueType);
        var result = (IDictionary) Activator.CreateInstance(dictType, properties.Count)!;
        foreach (var kv in properties)
        {
            var key = kv.Key.GetValue(keyType);
            if (key == null) continue;
            var value = kv.Value?.GetValue(valueType);
            result[key] = value;
        }
        return result;
    }

    private Array CreateArray(Type type, List<FPropertyTagType> properties)
    {
        var contentType = type.GetElementType()!;
        var result = Array.CreateInstance(contentType, properties.Count);
        for (var i = 0; i < properties.Count; i++)
        {
            result.SetValue(properties[i].GetValue(contentType), i);
        }
        return result;
    }

    private IList CreateList(Type type, List<FPropertyTagType> properties)
    {
        var contentType = type.GenericTypeArguments[0];
        var listType = typeof(List<>).MakeGenericType(contentType);
        var result = (IList) Activator.CreateInstance(listType, properties.Count)!;
        foreach (var element in properties)
        {
            result.Add(element.GetValue(contentType));
        }
        return result;
    }

    public T? GetValue<T>()
    {
        return (T?) GetValue(typeof(T));
    }

    public abstract override string ToString();

    internal static FPropertyTagType? ReadPropertyTagType(FAssetArchive Ar, string propertyType, FPropertyTagData? tagData, ReadType type, int size = 0)
    {
        var tagType = propertyType switch
        {
            "ArrayProperty" => new ArrayProperty(Ar, tagData, type, size),
            "AssetObjectProperty" or "AssetClassProperty" => new AssetObjectProperty(Ar, type),
            "BoolProperty" => new BoolProperty(Ar, tagData, type),
            "ByteProperty" => (tagData?.EnumName != null && !tagData.EnumName.Equals("None", StringComparison.OrdinalIgnoreCase)) || (type is ReadType.MAP && Ar.TestReadFName()) || (Ar.Game < GAME_UE4_0 && Ar.Ver > EUnrealEngineObjectUE3Version.PropertyFlagsSizeExpandedTo64Bits && size != 1)
                ? (FPropertyTagType?) new EnumProperty(Ar, tagData, type)
                : new ByteProperty(Ar, type),
            "ClassProperty" => new ClassProperty(Ar, type),
            "ComponentProperty" => new ClassProperty(Ar, type),
            "DelegateProperty" => new DelegateProperty(Ar, type),
            "DoubleProperty" => new DoubleProperty(Ar, type),
            "EnumProperty" => new EnumProperty(Ar, tagData, type),
            "FieldPathProperty" => new FieldPathProperty(Ar, type),
            "FloatProperty" => new FloatProperty(Ar, type),
            "Int16Property" => new Int16Property(Ar, type),
            "Int64Property" => new Int64Property(Ar, type),
            "Int8Property" => new Int8Property(Ar, type),
            "IntProperty" => new IntProperty(Ar, type),
            "InterfaceProperty" => new InterfaceProperty(Ar, type),
            "LazyObjectProperty" => new LazyObjectProperty(Ar, type),
            "MapProperty" => new MapProperty(Ar, tagData, type),
            "MulticastDelegateProperty" => new MulticastDelegateProperty(Ar, type),
            "MulticastInlineDelegateProperty" => new MulticastInlineDelegateProperty(Ar, type),
            "MulticastSparseDelegateProperty" => new MulticastSparseDelegateProperty(Ar, type),
            "NameProperty" => new NameProperty(Ar, type),
            "ObjectProperty" => Ar switch
                {
                    FLevelSaveRecordArchive => new AssetObjectProperty(Ar, type), // ObjectProperty but serialized as string
                    FOW2ObjectsArchive OW2Ar => new FOW2ObjectProperty(OW2Ar, type),
                    _ => new ObjectProperty(Ar, type),
                },
            "SetProperty" => new SetProperty(Ar, tagData, type),
            "SoftClassProperty" or "SoftObjectProperty" => new SoftObjectProperty(Ar, type),
            "StrProperty" => new StrProperty(Ar, type),
            "AnsiStrProperty" => new AnsiStrProperty(Ar, type),
            "Utf8StrProperty" => new Utf8StrProperty(Ar, type),
            "StructProperty" => new StructProperty(Ar, tagData, type),
            "TextProperty" => new TextProperty(Ar, type),
            "UInt16Property" => new UInt16Property(Ar, type),
            "UInt32Property" => new UInt32Property(Ar, type),
            "UInt64Property" => new UInt64Property(Ar, type),
            "WeakObjectProperty" => new WeakObjectProperty(Ar, type),
            "OptionalProperty" => new OptionalProperty(Ar, tagData, type),
            "ReferenceProperty" => new SoftObjectProperty(Ar, type),
            "VerseStringProperty" => new VerseStringProperty(Ar, type),
            "VerseFunctionProperty" => new DelegateProperty(Ar, type),
            "VerseDynamicProperty" => new ObjectProperty(Ar, type), // idk, but for now read as ObjectProperty
            "VerseClassProperty" => new VerseClassProperty(Ar, type),

            "XWeakReferenceProperty" when Ar.Game == GAME_BioshockInfinite => new XWeakReferenceProperty(Ar, type),
            "CustomProperty_FD" or "GbxDefPtrProperty" when Ar.Game == GAME_Borderlands4 => new GbxDefPtrProperty(Ar, type),
            "CustomProperty_FE" or "GameDataHandleProperty" when Ar.Game == GAME_Borderlands4 => new GameDataHandleProperty(Ar, type),

            _ => null
        };
#if DEBUG
        if (tagType == null)
        {
            Log.Warning("Couldn't read property type {0} at {1}", propertyType, Ar.Position);
        }
#endif
        return tagType;
    }
}
