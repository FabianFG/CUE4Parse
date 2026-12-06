using CUE4Parse.MappingsProvider;

namespace CUE4Parse.GameTypes.CinderCity.Mappings;

internal static class CinderCityMappingFixes
{
    internal static void Apply(TypeMappings mappings)
    {
        if (!mappings.Types.ContainsKey("PForceDataAsset") ||
            !mappings.Types.ContainsKey("PPrimaryDataAsset") ||
            !mappings.Types.TryGetValue("KAggregateGeom", out var aggregate) ||
            aggregate.PropertyCount != 9 ||
            !aggregate.Properties.TryGetValue(3, out var convexElems) ||
            convexElems.Name != "ConvexElems" ||
            convexElems.MappingType is not { Type: "ArrayProperty", InnerType: { Type: "StructProperty" } inner } ||
            inner.StructType is not (null or "None") ||
            !mappings.Types.TryGetValue("KShapeElem", out var shape) ||
            shape.PropertyCount != 4)
            return;

        // CINDER CITY's recovered mapping omits this engine schema. Its layout matches the UE5.8 fixture.
        if (!mappings.Types.ContainsKey("KConvexElem"))
        {
            var properties = new Dictionary<int, PropertyInfo>
            {
                [0] = new(0, "VertexData", new PropertyType("ArrayProperty", innerType: new PropertyType("StructProperty", structType: "Vector"))),
                [1] = new(0, "IndexData", new PropertyType("ArrayProperty", innerType: new PropertyType("IntProperty"))),
                [2] = new(0, "ElemBox", new PropertyType("StructProperty", structType: "Box")),
                [3] = new(0, "Transform", new PropertyType("StructProperty", structType: "Transform"))
            };
            mappings.Types.Add("KConvexElem", new Struct(mappings, "KConvexElem", "KShapeElem", properties, 4));
        }

        inner.StructType = "KConvexElem";
    }
}
