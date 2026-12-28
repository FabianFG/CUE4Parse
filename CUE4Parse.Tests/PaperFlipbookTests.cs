using CUE4Parse.UE4.Assets.Exports.Paper2D;
using CUE4Parse.UE4.Assets.Exports.Texture;
using CUE4Parse.UE4.Objects.Core.Math;
using CUE4Parse_Conversion;
using CUE4Parse_Conversion.Options;
using CUE4Parse_Conversion.Textures;
using CUE4Parse_Conversion.Textures.Paper2D;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;

namespace CUE4Parse.Tests;

public class PaperFlipbookTests
{
    // Every pixel stores its own coordinates, so crops and rotations can be checked pixel by pixel
    private static CTexture CoordinateTexture(int width, int height, Func<int, int, (int X, int Y)>? source = null)
    {
        var data = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var (sourceX, sourceY) = source?.Invoke(x, y) ?? (x, y);
                data[(y * width + x) * 4] = (byte) sourceX;
                data[(y * width + x) * 4 + 1] = (byte) sourceY;
                data[(y * width + x) * 4 + 3] = 255;
            }
        }
        return new CTexture(width, height, EPixelFormat.PF_R8G8B8A8, data);
    }

    private static (int X, int Y) Pixel(CTexture texture, int x, int y) =>
        (texture.Data[(y * texture.Width + x) * 4], texture.Data[(y * texture.Width + x) * 4 + 1]);

    // Vertices of a sprite rectangle as UPaperSprite::RebuildRenderData bakes them
    private static FVector4[] RenderData(float x, float y, float width, float height, float pivotX, float pivotY,
        float ppuu, int textureWidth, int textureHeight, bool rotated = false)
    {
        return new[] { (x, y), (x + width, y), (x, y + height), (x + width, y + height) }.Select(corner =>
        {
            var (pivotSpaceX, pivotSpaceY) = (corner.Item1 - pivotX, -corner.Item2 + pivotY);
            if (rotated)
                (pivotSpaceX, pivotSpaceY) = (-pivotSpaceY, pivotSpaceX);
            return new FVector4(pivotSpaceX / ppuu, pivotSpaceY / ppuu, corner.Item1 / textureWidth, corner.Item2 / textureHeight);
        }).ToArray();
    }

    [Fact]
    public void SpritesAreCutFromSmallerCookedMips()
    {
        var sheet = CoordinateTexture(32, 32);
        var sprite = new UPaperSprite
        {
            BakedSourceUV = new FVector2D(32, 0),
            BakedSourceDimension = new FVector2D(32, 32),
            PixelsPerUnrealUnit = 2.56f,
            BakedRenderData = RenderData(32, 0, 32, 32, 48, 16, 2.56f, 64, 64),
        };

        var decoded = sprite.Decode(sheet, new FIntPoint(64, 64), out var pivot);

        Assert.Equal((16, 16), (decoded.Width, decoded.Height));
        Assert.Equal((16, 0), Pixel(decoded, 0, 0));
        Assert.Equal((31, 15), Pixel(decoded, 15, 15));
        Assert.Equal(new FIntPoint(8, 8), pivot);
    }

    [Fact]
    public void RotatedSpritesAreTurnedUpright()
    {
        // The upright sprite is 3x2, the atlas holds it as 2x3 turned clockwise
        var atlas = CoordinateTexture(2, 3, (x, y) => (y, 1 - x));
        var sprite = new UPaperSprite
        {
            BakedSourceUV = new FVector2D(0, 0),
            BakedSourceDimension = new FVector2D(2, 3),
            PixelsPerUnrealUnit = 1,
            BakedRenderData = RenderData(0, 0, 2, 3, 1, 1.5f, 1, 2, 3, rotated: true),
        };

        var decoded = sprite.Decode(atlas, new FIntPoint(2, 3), out var pivot);

        Assert.Equal((3, 2), (decoded.Width, decoded.Height));
        for (var y = 0; y < 2; y++)
            for (var x = 0; x < 3; x++)
                Assert.Equal((x, y), Pixel(decoded, x, y));
        Assert.Equal(new FIntPoint(2, 1), pivot);
    }

    [Fact]
    public void CropRegionsStayInsideTheTexture()
    {
        var sprite = new UPaperSprite
        {
            BakedSourceUV = new FVector2D(0, 0),
            BakedSourceDimension = new FVector2D(17, 16),
            PixelsPerUnrealUnit = 1,
            BakedRenderData = RenderData(0, 0, 17, 16, 8, 8, 1, 16, 16),
        };

        var decoded = sprite.Decode(CoordinateTexture(16, 16), new FIntPoint(16, 16), out _);

        Assert.Equal((16, 16), (decoded.Width, decoded.Height));
    }

    [Fact]
    public void FractionalSheetCellsKeepTheirSizeAndPivot()
    {
        // A 9 pixel sheet cut into four cells of 2.25 pixels with centered pivots
        var sheet = CoordinateTexture(9, 1);
        var crops = Enumerable.Range(0, 4).Select(cell =>
        {
            var u = cell * 2.25f;
            var sprite = new UPaperSprite
            {
                BakedSourceUV = new FVector2D(u, 0),
                BakedSourceDimension = new FVector2D(2.25f, 1),
                PixelsPerUnrealUnit = 1,
                BakedRenderData = RenderData(u, 0, 2.25f, 1, u + 1.125f, 0.5f, 1, 9, 1),
            };
            var decoded = sprite.Decode(sheet, new FIntPoint(9, 1), out var pivot);
            return (decoded.Width, First: Pixel(decoded, 0, 0).X, pivot.X);
        }).ToArray();

        Assert.Equal([(2, 0, 1), (2, 2, 1), (2, 5, 1), (2, 7, 1)], crops);
    }

    [Fact]
    public void FramesLineUpOnTheirPivots()
    {
        var flipbook = FlipbookDecoder.Assemble([(CoordinateTexture(4, 4), 1, new FIntPoint(2, 2)), (CoordinateTexture(2, 2), 1, new FIntPoint(1, 1))], 10)!;

        Assert.Equal((4, 4), (flipbook.Width, flipbook.Height));
        Assert.Equal(new FIntPoint(0, 0), flipbook.Frames[0].Offset);
        Assert.Equal(new FIntPoint(1, 1), flipbook.Frames[1].Offset);
    }

    [Fact]
    public void KeyFramesThatNeverShowAreLeftOut()
    {
        // UE skips key frames whose run is 0 or less
        var texture = CoordinateTexture(2, 2);
        var flipbook = FlipbookDecoder.Assemble([(texture, 0, default), (texture, -1, default), (texture, 2, default)], 10)!;

        Assert.Equal(2, Assert.Single(flipbook.Frames).FrameRun);
        Assert.Equal(2, flipbook.TotalFrames);
    }

    [Fact]
    public void EmptyKeyFramesStayTransparent()
    {
        var flipbook = FlipbookDecoder.Assemble([(null, 1, default), (CoordinateTexture(2, 2), 1, new FIntPoint(1, 1))], 10)!;

        Assert.Null(flipbook.Frames[0].Texture);
        Assert.Equal((2, 2), (flipbook.Width, flipbook.Height));
        Assert.Null(FlipbookDecoder.Assemble([(null, 1, default)], 10));
    }

    [Fact]
    public void KeyFramesWithoutSpritesDontStopTheDecode()
    {
        var flipbook = new UPaperFlipbook { FramesPerSecond = 10, KeyFrames = [new FPaperFlipbookKeyFrame(null, 1), new FPaperFlipbookKeyFrame(null, 0)] };

        // Nothing to show, but no exception either
        Assert.Null(flipbook.Decode(new ExportOptions(), ct: TestContext.Current.CancellationToken));
    }

    [Fact]
    public void WebpDelaysDontDriftOverTheLoop()
    {
        // 24 one-frame keys at 24 fps: rounding each 41.67 ms frame on its own makes the loop 1008 ms long
        var frames = Enumerable.Range(0, 24).Select(i => new CFlipbookFrame(new CTexture(2, 2, EPixelFormat.PF_R8G8B8A8,
            Enumerable.Repeat(new byte[] { (byte) (i * 10), 0, 0, 255 }, 4).SelectMany(p => p).ToArray()))).ToList();

        using var image = Image.Load<Rgba32>(new CFlipbook(frames, 24).Encode(new ExportOptions(animatedTextureFormat: EAnimatedTextureFormat.Webp), out _, ct: TestContext.Current.CancellationToken));

        Assert.Equal(24, image.Frames.Count);
        var loop = 0L;
        foreach (var frame in image.Frames)
            loop += frame.Metadata.GetWebpMetadata().FrameDelay;
        Assert.Equal(1000, loop);
    }

    [Fact]
    public void StillImagesKeepTheFirstFramesSize()
    {
        var red = new CTexture(4, 4, EPixelFormat.PF_R8G8B8A8, Enumerable.Repeat(new byte[] { 255, 0, 0, 255 }, 16).SelectMany(p => p).ToArray());
        var green = new CTexture(2, 2, EPixelFormat.PF_R8G8B8A8, Enumerable.Repeat(new byte[] { 0, 255, 0, 255 }, 4).SelectMany(p => p).ToArray());
        var flipbook = new CFlipbook([new CFlipbookFrame(green, 1, new FIntPoint(1, 1)), new CFlipbookFrame(red)], 0);

        using var image = Image.Load<Rgba32>(flipbook.Encode(new ExportOptions(), out _, ct: TestContext.Current.CancellationToken));

        Assert.Equal((2, 2), (image.Width, image.Height));
        Assert.Equal(new Rgba32(0, 255, 0, 255), image[0, 0]);
    }

    [Fact]
    public void EncodingStopsWhenCancelled()
    {
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(() => TwoFrames(15).Encode(new ExportOptions(), out _, cancelled.Token));
    }

    [Fact]
    public void ExportSessionsQueueFlipbooks()
    {
        var session = new ExportSession();
        session.Add(new UPaperFlipbook { Name = "Flipbook" });

        Assert.Equal(1, session.TotalQueued);
    }

    private static CFlipbook TwoFrames(float framesPerSecond)
    {
        var red = new CTexture(4, 4, EPixelFormat.PF_R8G8B8A8, Enumerable.Repeat(new byte[] { 255, 0, 0, 255 }, 16).SelectMany(p => p).ToArray());
        var green = new CTexture(2, 2, EPixelFormat.PF_R8G8B8A8, Enumerable.Repeat(new byte[] { 0, 255, 0, 255 }, 4).SelectMany(p => p).ToArray());
        return new CFlipbook([new CFlipbookFrame(red), new CFlipbookFrame(green, 7, new FIntPoint(1, 1))], framesPerSecond);
    }

    [Theory]
    [InlineData(EAnimatedTextureFormat.Png)]
    [InlineData(EAnimatedTextureFormat.Webp)]
    public void FramesReplaceThePreviousFrame(EAnimatedTextureFormat format)
    {
        using var image = Image.Load<Rgba32>(TwoFrames(15).Encode(new ExportOptions(animatedTextureFormat: format), out _, ct: TestContext.Current.CancellationToken));

        Assert.Equal(2, image.Frames.Count);
        Assert.Equal(new Rgba32(0, 255, 0, 255), image.Frames[1][1, 1]);
        Assert.Equal(0, image.Frames[1][0, 0].A);
    }

    [Fact]
    public void PngFrameDelaysFitIntoSixteenBits()
    {
        using var image = Image.Load<Rgba32>(TwoFrames(59.94f).Encode(new ExportOptions(), out _, ct: TestContext.Current.CancellationToken));

        var delays = image.Frames.Select(frame => frame.Metadata.GetPngMetadata().FrameDelay).ToArray();
        Assert.Equal(1 / 59.94, delays[0].ToDouble(), 1e-6);
        Assert.Equal(7 / 59.94, delays[1].ToDouble(), 1e-6);
    }

    [Theory]
    [InlineData(EAnimatedTextureFormat.Png)]
    [InlineData(EAnimatedTextureFormat.Webp)]
    public void FlipbooksWithoutFrameRateShowTheirFirstFrame(EAnimatedTextureFormat format)
    {
        var flipbook = TwoFrames(0);

        using var image = Image.Load<Rgba32>(flipbook.Encode(new ExportOptions(animatedTextureFormat: format), out _, ct: TestContext.Current.CancellationToken));

        Assert.Single(image.Frames);
        Assert.Equal(new Rgba32(255, 0, 0, 255), image[0, 0]);
        Assert.Equal(0, flipbook.Duration);
        Assert.Equal(0, new UPaperFlipbook { FramesPerSecond = 0, KeyFrames = [new FPaperFlipbookKeyFrame(null, 3)] }.GetTotalDuration());
    }

    [Theory]
    [InlineData(ETextureFormat.Jpeg)]
    [InlineData(ETextureFormat.Tga)]
    public void FormatsWithoutAnimationFallBackToPng(ETextureFormat format)
    {
        var data = TwoFrames(15).Encode(new ExportOptions(textureFormat: format), out var ext, ct: TestContext.Current.CancellationToken);

        Assert.Equal("png", ext);
        using var image = Image.Load<Rgba32>(data);
        Assert.Equal(2, image.Frames.Count);
    }
}
