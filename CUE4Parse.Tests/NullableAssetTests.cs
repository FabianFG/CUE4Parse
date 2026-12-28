using CUE4Parse.UE4.Assets;
using CUE4Parse.UE4.Assets.Exports.Animation;
using CUE4Parse.UE4.Assets.Exports.WorldPartition;
using CUE4Parse.UE4.Assets.Objects;
using CUE4Parse.UE4.Assets.Objects.Properties;
using CUE4Parse.UE4.Objects.GameplayTags;
using CUE4Parse.UE4.Objects.UObject;

namespace CUE4Parse.Tests;

public class NullableAssetTests
{
    [Fact]
    public void ScriptClassesCanBeResolvedWithoutAnOwningPackage()
    {
        var scriptClass = new UScriptClass("Class");
        var resolved = new ResolvedLoadedObject(scriptClass);

        Assert.Null(resolved.Package);
        Assert.Same(scriptClass, resolved.Load());
        Assert.Equal("Class", resolved.Name.Text);
        Assert.Contains(new ResolvedLoadedObject(scriptClass), new HashSet<ResolvedObject> { resolved });
    }

    [Fact]
    public void PropertyConversionPreservesNullArraySlots()
    {
        var property = new ArrayProperty(new UScriptArray([new StrProperty("first"), null, new StrProperty("last")], "StrProperty"));

        string?[] expected = ["first", null, "last"];
        Assert.Equal(expected, property.GetValue<string?[]>());
        Assert.Equal(expected, property.GetValue<List<string?>>());
    }

    [Fact]
    public void FloatCurvesStartEmptyAndReuseSuppliedCurves()
    {
        var curve = new FFloatCurve().FloatCurve;
        var missing = new FFloatCurve(new FStructFallback());

        Assert.Empty(curve.Keys);
        Assert.Empty(missing.FloatCurve.Keys);
        Assert.NotSame(curve, missing.FloatCurve);
        Assert.Same(curve, new FFloatCurve(curve).FloatCurve);
    }

    [Fact]
    public void MissingGameplayTagQueryArraysDeserializeAsEmpty()
    {
        var query = new FGameplayTagQuery(new FStructFallback());

        Assert.Empty(query.TagDictionary);
        Assert.Empty(query.QueryTokenStream);
    }

    [Fact]
    public void WorldPartitionCollectionsStartEmpty()
    {
        var hash = new UWorldPartitionRuntimeHashSet();
        Assert.Empty(hash.RuntimePartitions);
        Assert.Empty(hash.RuntimeStreamingData);
        Assert.Empty(new UWorldPartitionRuntimeSpatialHash().StreamingGrids);
    }
}
