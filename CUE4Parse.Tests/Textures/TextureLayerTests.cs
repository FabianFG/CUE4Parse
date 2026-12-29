using CUE4Parse.UE4.Assets.Exports.Texture;
using CUE4Parse.UE4.Assets.Objects;
using CUE4Parse.UE4.Exceptions;
using CUE4Parse_Conversion.Options;
using CUE4Parse_Conversion.Textures;

namespace CUE4Parse.Tests.Textures;

public class TextureLayerTests
{
    private const int LayerCount = 3;

    // The 2x2 mip is smaller than a block
    [Theory]
    [InlineData(EPixelFormat.PF_B8G8R8A8)]
    [InlineData(EPixelFormat.PF_DXT1)]
    [InlineData(EPixelFormat.PF_BC6H_Signed)]
    [InlineData(EPixelFormat.PF_BC7)]
    public void ArrayLayersDecodeLikeSeparateTextures(EPixelFormat format)
    {
        int[] sizes = [8, 4, 2];
        var layers = sizes.Select(size => CreateLayers(format, size)).ToArray();
        var texture = new TestArrayTexture(format, sizes.Zip(layers, CreateMip).ToArray());

        for (var mip = 0; mip < sizes.Length; mip++)
        {
            for (var layer = 0; layer < LayerCount; layer++)
            {
                var decoded = texture.DecodeMip(mip, new ExportOptions(), layer, ct: TestContext.Current.CancellationToken);

                Assert.NotNull(decoded);
                Assert.Equal((sizes[mip], sizes[mip]), (decoded.Width, decoded.Height));
                Assert.Equal(DecodeLayer(format, layers[mip][layer], sizes[mip], sizes[mip]), decoded.Data);
            }
        }
    }

    [Fact]
    public void ArraysDecodeTheirFirstLayerByDefault()
    {
        var layers = CreateLayers(EPixelFormat.PF_B8G8R8A8, 8);
        var texture = new TestArrayTexture(EPixelFormat.PF_B8G8R8A8, CreateMip(8, layers));

        Assert.Equal(layers[0], texture.Decode(new ExportOptions(), ct: TestContext.Current.CancellationToken)?.Data);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(LayerCount)]
    public void MissingArrayLayersThrow(int layer)
    {
        var layers = CreateLayers(EPixelFormat.PF_DXT1, 8);
        var texture = new TestArrayTexture(EPixelFormat.PF_DXT1, CreateMip(8, layers));

        Assert.Throws<ParserException>(() => texture.DecodeMip(0, new ExportOptions(), layer, ct: TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(EPixelFormat.PF_B8G8R8A8)]
    [InlineData(EPixelFormat.PF_DXT1)]
    public void VolumesStayOneTallImage(EPixelFormat format)
    {
        var layers = CreateLayers(format, 8);
        var texture = new TestVolumeTexture(format, CreateMip(8, layers));

        var decoded = texture.DecodeMip(0, new ExportOptions(), ct: TestContext.Current.CancellationToken);

        Assert.NotNull(decoded);
        Assert.Equal((8, 8 * LayerCount), (decoded.Width, decoded.Height));
        Assert.Equal(DecodeLayer(format, layers.SelectMany(layer => layer).ToArray(), 8, 8 * LayerCount), decoded.Data);
        Assert.Throws<ParserException>(() => texture.DecodeMip(0, new ExportOptions(), 1, ct: TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(6, 1)]
    [InlineData(2, 2)]
    public void CubesStayOneTallImage(int mipDepth, int decodedDepth)
    {
        const EPixelFormat format = EPixelFormat.PF_DXT1;
        const int size = 8;
        const int cubeSlices = 6;
        const int height = size * cubeSlices;
        var formatInfo = PixelFormatUtils.PixelFormats[format];
        var bytes = new byte[formatInfo.Get2DImageSizeInBytes(size, height) * decodedDepth];
        new Random(42).NextBytes(bytes);
        var mip = new FTexture2DMipMap(new FByteArrayData(bytes), size, size, mipDepth);
        var texture = new TestCubeTexture(format, mip, cubeSlices);

        var decoded = texture.Decode(new ExportOptions(), ct: TestContext.Current.CancellationToken);

        Assert.NotNull(decoded);
        Assert.Equal((size, height), (decoded.Width, decoded.Height));
        TextureDecoder.DecodeBytes(bytes, size, height, decodedDepth, formatInfo, false, out var expected, out _);
        Assert.Equal(expected, decoded.Data);
        Assert.Throws<ParserException>(() => texture.DecodeMip(0, new ExportOptions(), 1, ct: TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void SingleTexturesOnlyHaveOneLayer(int sizeZ)
    {
        var bytes = CreateLayers(EPixelFormat.PF_B8G8R8A8, 8)[0];
        var texture = new TestArrayTexture(EPixelFormat.PF_B8G8R8A8, new FTexture2DMipMap(new FByteArrayData(bytes), 8, 8, sizeZ));

        Assert.Equal(bytes, texture.DecodeMip(0, new ExportOptions(), ct: TestContext.Current.CancellationToken)?.Data);
        Assert.Throws<ParserException>(() => texture.DecodeMip(0, new ExportOptions(), 1, ct: TestContext.Current.CancellationToken));
    }

    private static byte[][] CreateLayers(EPixelFormat format, int size)
    {
        var random = new Random(1000 * (int) format + size);
        var layers = new byte[LayerCount][];
        for (var layer = 0; layer < LayerCount; layer++)
        {
            layers[layer] = new byte[PixelFormatUtils.PixelFormats[format].Get2DImageSizeInBytes(size, size)];
            random.NextBytes(layers[layer]);
        }
        return layers;
    }

    private static FTexture2DMipMap CreateMip(int size, byte[][] layers) =>
        new(new FByteArrayData(layers.SelectMany(layer => layer).ToArray()), size, size, layers.Length);

    private static byte[] DecodeLayer(EPixelFormat format, byte[] bytes, int width, int height)
    {
        TextureDecoder.DecodeBytes(bytes, width, height, 1, PixelFormatUtils.PixelFormats[format], false, out var data, out _);
        return data;
    }

    private sealed class TestArrayTexture : UTexture2DArray
    {
        public TestArrayTexture(EPixelFormat format, params FTexture2DMipMap[] mips)
        {
            Format = format;
            PlatformData.Mips = mips;
        }
    }

    private sealed class TestVolumeTexture : UVolumeTexture
    {
        public TestVolumeTexture(EPixelFormat format, params FTexture2DMipMap[] mips)
        {
            Format = format;
            PlatformData.Mips = mips;
        }
    }

    private sealed class TestCubeTexture : UTextureCube
    {
        public TestCubeTexture(EPixelFormat format, FTexture2DMipMap mip, uint sliceCount)
        {
            Format = format;
            PlatformData.Mips = [mip];
            typeof(FTexturePlatformData).GetField(nameof(FTexturePlatformData.PackedData))!.SetValue(PlatformData, sliceCount);
        }
    }
}
