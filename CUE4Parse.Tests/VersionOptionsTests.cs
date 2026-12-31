using System.Runtime.InteropServices;
using CUE4Parse.UE4.Objects.Meshes;
using CUE4Parse.UE4.Readers;
using CUE4Parse.UE4.Versions;

namespace CUE4Parse.Tests;

public class VersionOptionsTests
{
    private const string PrecisionFlag = "PositionVertexBuffer.HasPrecisionFlag";
    private const string InlineBounds = "PositionVertexBuffer.HasInlineBounds";

    [Fact]
    public void ReadsStockPositions()
    {
        var bytes = Join([12, 1], [12, 1], [1f, 2f, 3f]);
        AssertPosition(bytes, new VersionContainer(EGame.GAME_UE4_25));
    }

    [Fact]
    public void ReadsFullPrecisionPositionsWithFlag()
    {
        var bytes = Join([12, 1, 1], [12, 1], [1f, 2f, 3f]);
        AssertPosition(bytes, Versions(EGame.GAME_UE4_25, false));
    }

    [Fact]
    public void ReadsHalfPrecisionPositionsWithFlag()
    {
        var half = MemoryMarshal.AsBytes<Half>([(Half) 1f, (Half) 2f, (Half) 3f, (Half) 0f]).ToArray();
        byte[] bytes = [.. Join([8, 1, 0], [8, 1], []), .. half];
        AssertPosition(bytes, Versions(EGame.GAME_UE4_25, false));
    }

    [Fact]
    public void ReadsScaledPositionsWithInlineBounds()
    {
        // origin (0, 2, 2), extent (1, 1, 1), sphere radius 1
        var bounds = MemoryMarshal.AsBytes<float>([0f, 2f, 2f, 1f, 1f, 1f, 1f]).ToArray();
        var scaled = MemoryMarshal.AsBytes<short>([short.MaxValue, 0, short.MaxValue, short.MaxValue]).ToArray();
        byte[] bytes = [.. Join([8, 1, 0], [], []), .. bounds, .. Join([8, 1], [], []), .. scaled];
        AssertPosition(bytes, Versions(EGame.GAME_UE4_26, true));
        AssertPosition(bytes, new VersionContainer(EGame.GAME_Valorant_PRE_11_2));
    }

    [Theory]
    [InlineData(EGame.GAME_Valorant_PRE_11_2, true, true, true, true)]
    [InlineData(EGame.GAME_NeedForSpeedMobile, false, true, true, false)]
    [InlineData(EGame.GAME_HYENAS, true, false, false, false)]
    [InlineData(EGame.GAME_Valorant, false, false, false, true)]
    [InlineData(EGame.GAME_UE4_27, false, false, false, false)]
    public void KeepsGameDefaults(EGame game, bool header, bool flag, bool bounds, bool allVersions)
    {
        var versions = new VersionContainer(game);
        Assert.Equal(header, versions["PackageFileSummary.HasExtraBytes"]);
        Assert.Equal(flag, versions[PrecisionFlag]);
        Assert.Equal(bounds, versions[InlineBounds]);
        Assert.Equal(allVersions, versions["ReflectionCaptureData.HasExtraArray"]);
        Assert.Equal(allVersions, versions["LightComponent.HasExtraBytes"]);
        Assert.Equal(allVersions, versions["MaterialInstance.HasExtraBytes"]);
        Assert.Equal(allVersions, versions["Vector_NetQuantize_AsStruct"]);
    }

    [Theory]
    [InlineData(EGame.GAME_Valorant, true, true)]
    [InlineData(EGame.GAME_MarvelRivals, false, true)]
    [InlineData(EGame.GAME_DeadByDaylight, false, true)]
    [InlineData(EGame.GAME_Enginefall, false, true)]
    [InlineData(EGame.GAME_Valorant_PRE_11_2, false, false)]
    [InlineData(EGame.GAME_UE5_3, false, false)]
    public void KeepsNewerGameDefaults(EGame game, bool instanced, bool shaderMap)
    {
        var versions = new VersionContainer(game);
        Assert.Equal(instanced, versions["InstancedStaticMeshComponent.HasExtraBytes"]);
        Assert.Equal(shaderMap, versions["ShaderMap.HasExtraBytes"]);
    }

    [Fact]
    public void KeepsTamasShadowveilDefaults()
    {
        var versions = new VersionContainer(EGame.GAME_TamasShadowveil);
        Assert.True(versions["ReflectionCaptureData.HasExtraArray"]);
        Assert.False(versions["PackageFileSummary.HasExtraBytes"]);
        Assert.False(versions[PrecisionFlag]);
        Assert.False(versions[InlineBounds]);
        Assert.False(versions["LightComponent.HasExtraBytes"]);
        Assert.False(versions["MaterialInstance.HasExtraBytes"]);
        Assert.False(versions["InstancedStaticMeshComponent.HasExtraBytes"]);
        Assert.False(versions["ShaderMap.HasExtraBytes"]);
    }

    private static VersionContainer Versions(EGame game, bool bounds) =>
        new(game, optionOverrides: new Dictionary<string, bool> { [PrecisionFlag] = true, [InlineBounds] = bounds });

    private static byte[] Join(int[] header, int[] bulk, float[] data) =>
        [.. MemoryMarshal.AsBytes<int>(header), .. MemoryMarshal.AsBytes<int>(bulk), .. MemoryMarshal.AsBytes<float>(data)];

    private static void AssertPosition(byte[] bytes, VersionContainer versions)
    {
        using var Ar = new FByteArchive("positions", bytes, versions);
        var buffer = new FPositionVertexBuffer(Ar);
        var vert = Assert.Single(buffer.Verts);
        Assert.Equal(1f, vert.X, 3);
        Assert.Equal(2f, vert.Y, 3);
        Assert.Equal(3f, vert.Z, 3);
        Assert.Equal(bytes.Length, Ar.Position);
    }
}
