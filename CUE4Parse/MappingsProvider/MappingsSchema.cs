using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using CUE4Parse.UE4.Objects.UObject;

namespace CUE4Parse.MappingsProvider;

public class Struct
{
    public readonly TypeMappings? Context;
    public string Name;
    public string? SuperType;
    public Lazy<Struct?>? Super;
    public Dictionary<int, PropertyInfo>? Properties;
    public int PropertyCount;

    public Struct(TypeMappings? context, string name, int propertyCount)
    {
        Context = context;
        Name = name;
        PropertyCount = propertyCount;
    }

    public Struct(TypeMappings? context, string name, string? superType, Dictionary<int, PropertyInfo> properties, int propertyCount) : this(context, name, propertyCount)
    {
        SuperType = superType;
        Super = new Lazy<Struct?>(() =>
        {
            if (SuperType != null && Context != null && Context.Types.TryGetValue(SuperType, out var superStruct))
            {
                return superStruct;
            }

            return null;
        });
        Properties = properties;
    }

    public bool TryGetValue(int i, [MaybeNullWhen(false)] out PropertyInfo info)
    {
        if (Properties is null)
        {
            info = null;
            return false;
        }
        if (!Properties.TryGetValue(i, out info))
        {
            return i >= PropertyCount && Super?.Value != null &&
                   Super.Value.TryGetValue(i - PropertyCount, out info);
        }

        return true;
    }

    public int CountProperties(bool includeSuper)
    {
        int total = 0;
        var current = this;

        while (current != null)
        {
            total += current.PropertyCount;
            current = includeSuper ? current.Super?.Value : null;
        }

        return total;
    }
}

public class SerializedStruct : Struct
{

    public SerializedStruct(TypeMappings? context, UStruct struc) : base(context, struc.Name, struc.ChildProperties?.Length ?? 0)
    {
        Super = new Lazy<Struct?>(() =>
        {
            //if (struc.SuperStruct.TryLoad<UStruct>(out var superStruct))
            var superStruct = struc.SuperStruct?.Load<UStruct>();
            if (superStruct != null)
            {
                if (superStruct is UScriptClass)
                {
                    if (Context != null && Context.Types.TryGetValue(superStruct.Name, out var scriptStruct))
                        return scriptStruct;

                    Log.Warning("Missing prop mappings for type {0}", superStruct.Name);
                    return null;
                }

                return new SerializedStruct(Context, superStruct);
            }

            return null;
        });

        Properties = [];
        if (struc.ChildProperties is null)
            return;

        for (var i = 0; i < struc.ChildProperties.Length; i++)
        {
            var prop = (FProperty) struc.ChildProperties[i];
            var propInfo = new PropertyInfo(Math.Min(i, prop.ArrayDim - 1), prop.Name.Text, new PropertyType(prop), prop.ArrayDim);
            for (var j = 0; j < prop.ArrayDim; j++)
            {
                Properties[i + j] = propInfo;
            }
        }
    }
}

public class PropertyInfo : ICloneable
{
    public int Index;
    public string Name;
    public int? ArraySize;
    public PropertyType MappingType;

    public PropertyInfo(int index, string name, PropertyType mappingType, int? arraySize = null)
    {
        Index = index;
        Name = name;
        ArraySize = arraySize;
        MappingType = mappingType;
    }

    public override string ToString() => $"{Index + 1}/{ArraySize} -> {Name}";
    public object Clone() => MemberwiseClone();
}

public class PropertyType
{
    public string Type;
    public string? StructType;
    public PropertyType? InnerType;
    public PropertyType? ValueType;
    public string? EnumName;
    public bool? IsEnumAsByte;
    public bool? Bool;
    public UStruct? Struct;
    public UEnum? Enum;

    public PropertyType(string type, string? structType = null, PropertyType? innerType = null, PropertyType? valueType = null, string? enumName = null, bool? isEnumAsByte = null, bool? b = null)
    {
        Type = type;
        StructType = structType;
        InnerType = innerType;
        ValueType = valueType;
        EnumName = enumName;
        IsEnumAsByte = isEnumAsByte;
        Bool = b;
    }

    public PropertyType(FProperty prop)
    {
        Type = prop.GetType().Name[1..];
        switch (prop)
        {
            case FArrayProperty array:
                var inner = array.Inner;
                if (inner != null) InnerType = new PropertyType(inner);
                break;
            case FByteProperty b:
                ApplyEnum(prop, b.Enum);
                break;
            case FEnumProperty e:
                ApplyEnum(prop, e.Enum);
                // The underlying numeric property decides how many bytes the value takes
                // (e.g. an enum class : uint16 is 2 bytes); the size switch in ApplyEnum is only a fallback.
                // Only its type name is used: a serialized underlying ByteProperty can reference the enum
                // too, and reading it as an enum would return a name instead of the index.
                if (e.UnderlyingProp != null) InnerType = new PropertyType(e.UnderlyingProp.GetType().Name[1..]);
                break;
            case FMapProperty map:
                var key = map.KeyProp;
                var value = map.ValueProp;
                if (key != null) InnerType = new PropertyType(key);
                if (value != null) ValueType = new PropertyType(value);
                break;
            case FSetProperty set:
                var element = set.ElementProp;
                if (element != null) InnerType = new PropertyType(element);
                break;
            case FStructProperty struc:
                var structObj = struc.Struct?.ResolvedObject;
                Struct = structObj?.Object?.Value as UStruct;
                StructType = structObj?.Name.Text;
                break;
            case FOptionalProperty optional:
                value = optional.ValueProperty;
                if (value != null) InnerType = new PropertyType(value);
                break;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ApplyEnum(FProperty prop, FPackageIndex? enumIndex)
    {
        var enumObj = enumIndex?.ResolvedObject;
        Enum = enumObj?.Object?.Value as UEnum;
        EnumName = enumObj?.Name.Text;
        InnerType = prop.ElementSize switch
        {
            4 => new PropertyType("IntProperty"),
            _ => null
        };
    }
}
