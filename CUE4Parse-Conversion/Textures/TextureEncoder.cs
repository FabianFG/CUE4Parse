using System.Runtime.CompilerServices;
using System.Text;
using CUE4Parse_Conversion.Options;
using CUE4Parse.UE4.Assets.Exports.Texture;
using CUE4Parse.UE4.Objects.Core.Math;
using OffiUtils;
using SkiaSharp;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Tga;
using SixLabors.ImageSharp.PixelFormats;

namespace CUE4Parse_Conversion.Textures;

public static class TextureEncoder
{
    public static byte[] Encode(this CTexture bitmap, ExportOptions options, out string ext, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (options.ExportHdrTexturesAsHdr && PixelFormatUtils.IsHDR(bitmap.PixelFormat))
        {
            ext = "hdr";
            return bitmap.ToHdrBitmap();
        }

        switch (options.TextureFormat)
        {
            case ETextureFormat.Png:
            {
                ext = "png";
                using var bmp = bitmap.ToSkBitmap();
                using var pixels = bmp.PeekPixels();
                using var data = pixels.Encode(GetPngOptions(options)) ?? throw new InvalidOperationException("PNG encoding failed.");
                return data.ToArray();
            }
            case ETextureFormat.Jpeg:
            {
                ext = "jpg";
                using var bmp = bitmap.ToSkBitmap();
                using var data = bmp.Encode(SKEncodedImageFormat.Jpeg, options.TextureQuality);
                return data.ToArray();
            }
            case ETextureFormat.Webp:
            {
                ext = "webp";
                using var bmp = bitmap.ToSkBitmap();
                using var data = bmp.Encode(SKEncodedImageFormat.Webp, options.TextureQuality);
                return data.ToArray();
            }
            case ETextureFormat.Tga:
            {
                ext = "tga";
                return EncodeTga(bitmap, options);
            }
            default:
                throw new NotImplementedException("Unsupported texture format: " + options.TextureFormat);
        }
    }

    // This way it makes it slightly faster and smaller for low compression levels
    internal static SKPngEncoderOptions GetPngOptions(ExportOptions options)
    {
        var filters = options.PngCompressionLevel <= 3 ? SKPngEncoderFilterFlags.Sub | SKPngEncoderFilterFlags.Up : SKPngEncoderFilterFlags.AllFilters;
        return new SKPngEncoderOptions(filters, options.PngCompressionLevel);
    }

    private static byte[] EncodeTga(CTexture bitmap, ExportOptions options)
    {
        using var skBitmap = bitmap.ToSkBitmap();
        using var pixels = skBitmap.PeekPixels();
        using Image image = skBitmap.ColorType switch
        {
            SKColorType.Bgra8888 => Image.LoadPixelData<Bgra32>(pixels.GetPixelSpan(), skBitmap.Width, skBitmap.Height),
            SKColorType.Rgba8888 => Image.LoadPixelData<Rgba32>(pixels.GetPixelSpan(), skBitmap.Width, skBitmap.Height),
            SKColorType.Gray8 => Image.LoadPixelData<L8>(pixels.GetPixelSpan(), skBitmap.Width, skBitmap.Height),
            _ => throw new NotSupportedException("Unsupported TGA color type: " + skBitmap.ColorType)
        };

        using var stream = new MemoryStream();
        image.Save(stream, new TgaEncoder
        {
            BitsPerPixel = TgaBitsPerPixel.Pixel32,
            Compression = options.TgaRleCompression ? TgaCompression.RunLength : TgaCompression.None
        });

        return stream.ToArray();
    }

#region Hdr

    public static byte[] ToHdrBitmap(this CTexture texture)
    {
        var dataSpan = new ReadOnlySpan<byte>(texture.Data);
        nint convertedDataPtr = nint.Zero;

        // Convert the texture data to RGBE format
        switch (texture.PixelFormat)
        {
            case EPixelFormat.PF_R16F:
            case EPixelFormat.PF_FloatRGB:
            case EPixelFormat.PF_FloatRGBA:
                convertedDataPtr = ConvertToRGBE<Half>(texture.PixelFormat, texture.Width, texture.Height, dataSpan, x => (float)x);
                break;

            case EPixelFormat.PF_R32_FLOAT:
            case EPixelFormat.PF_R32G32B32F:
                convertedDataPtr = ConvertToRGBE<float>(texture.PixelFormat, texture.Width, texture.Height, dataSpan, x => x);
                break;

            case EPixelFormat.PF_A32B32G32R32F:
                convertedDataPtr = ConvertToRGBE<float>(texture.PixelFormat, texture.Width, texture.Height, dataSpan, x => x, flipOrder: true);
                break;

            default:
                throw new NotImplementedException("Unsupported pixel format: " + texture.PixelFormat);
        }

        if (convertedDataPtr == nint.Zero)
            throw new Exception("Failed to convert texture data to RGBE format.");

        using var stream = new MemoryStream();

        WriteHdrHeader(stream, texture.Width, texture.Height);

        for (int y = 0; y < texture.Height; y++)
            WriteScanlineRLE(stream, convertedDataPtr, texture.Width, y * texture.Width * 4);

        MemoryUtils.NativeFree(convertedDataPtr);
        return stream.ToArray();
    }

    private static void WriteHdrHeader(Stream stream, int width, int height)
    {
        stream.Write("#?RADIANCE\n# Written by CUE4Parse\nFORMAT=32-bit_rle_rgbe\n\n"u8);
        stream.Write(Encoding.ASCII.GetBytes($"-Y {height} +X {width}\n"));
    }

    // TODO cant cast to float from T so have to use Func<T, float>
    private static unsafe nint ConvertToRGBE<T>(EPixelFormat pixelFormat, int width, int height, ReadOnlySpan<byte> inp, Func<T, float> toFloat, bool flipOrder = false) where T : unmanaged
    {
        if (!PixelFormatUtils.PixelFormats.TryGetValue(pixelFormat, out var formatInfo))
            throw new NotImplementedException("Unsupported pixel format: " + pixelFormat);

        int channelCount = formatInfo.NumComponents;

        MemoryUtils.NativeAlloc<byte>(width * height * 4, out var retPtr);

        fixed (byte* inpPtr = inp)
        {
            byte* outPtr = (byte*)retPtr;
            int elementSize = sizeof(T);

            for (int i = 0; i < width * height; i++)
            {
                int pixelOffset = i * channelCount * elementSize;

                float r = 0, g = 0, b = 0;

                if (channelCount == 1)
                    r = g = b = toFloat(*(T*)(inpPtr + pixelOffset));
                else
                {
                    for (int c = 0; c < channelCount; c++)
                    {
                        int channelIndex = flipOrder ? (channelCount - 1 - c) : c;
                        T value = *(T*)(inpPtr + pixelOffset + channelIndex * elementSize);
                        float channelValue = toFloat(value);

                        if (c == 0)
                            r = channelValue;
                        else if (c == 1)
                            g = channelValue;
                        else if (c == 2)
                            b = channelValue;
                    }
                }

                float maxValue = Math.Max(r, Math.Max(g, b));

                byte rByte, gByte, bByte, exponentByte;
                if (maxValue < 1e-32f)
                    rByte = gByte = bByte = exponentByte = 0;
                else
                {
                    int exponent = (int)Math.Floor(Math.Log2(maxValue)) + 1;
                    float scaleFactor = 256.0f / MathF.Pow(2, exponent);

                    rByte = (byte)(r * scaleFactor);
                    gByte = (byte)(g * scaleFactor);
                    bByte = (byte)(b * scaleFactor);
                    exponentByte = (byte)(exponent + 128);
                }

                int idx = i * 4;
                outPtr[idx] = rByte;
                outPtr[idx + 1] = gByte;
                outPtr[idx + 2] = bByte;
                outPtr[idx + 3] = exponentByte;
            }
        }

        return retPtr;
    }


    private static void WriteScanlineRLE(MemoryStream stream, nint dataPtr, int scanlineWidth, int rowOffset)
    {
        // Write the scanline header (scanline type 2 and width)
        stream.WriteByte(2);
        stream.WriteByte(2);
        stream.WriteByte((byte)(scanlineWidth >> 8));
        stream.WriteByte((byte)(scanlineWidth & 0xFF));

        // Process each channel (RGBA) separately
        for (int channel = 0; channel < 4; channel++)
            WriteChannelRLE(stream, dataPtr, scanlineWidth, rowOffset, channel);
    }

    private static void WriteChannelRLE(MemoryStream stream, nint dataPtr, int scanlineWidth, int rowOffset, int channel)
    {
        int current = 0;

        while (current < scanlineWidth)
        {
            unsafe
            {
                // Get a pointer to the current channel byte in the pixel data
                byte* pixelPtr = (byte*)dataPtr + rowOffset + (current * 4) + channel;

                // Try to find a run of identical values for the current channel
                int runLength = 1;

                // Check for identical values in the current channel
                while (current + runLength < scanlineWidth && runLength < 127 && *(pixelPtr) == *(pixelPtr + (runLength * 4)))
                    runLength++;

                // If we found a run of 4 or more identical values, encode the run using RLE
                if (runLength >= 4)
                {
                    stream.WriteByte((byte)(128 + runLength)); // Start of RLE, 128 + runLength
                    stream.WriteByte(*(pixelPtr)); // Value to repeat
                    current += runLength;
                }
                else
                {
                    // If it's not a run, write individual values
                    int nonRunLength = 1;
                    while (current + nonRunLength < scanlineWidth && nonRunLength < 128)
                    {
                        int nextRun = 1;
                        while (current + nonRunLength + nextRun < scanlineWidth && nextRun < 127 && *(pixelPtr + (nonRunLength * 4)) == *(pixelPtr + ((nonRunLength + nextRun) * 4)))
                            nextRun++;

                        // Break early if a run is detected
                        if (nextRun >= 4)
                            break;

                        nonRunLength++;
                    }

                    // Write the non-run length values
                    stream.WriteByte((byte)nonRunLength);
                    for (int i = 0; i < nonRunLength; i++)
                        stream.WriteByte(*(pixelPtr + (i * 4)));

                    current += nonRunLength;
                }
            }
        }
    }

#endregion

#region SkBitmap

    public static SKBitmap ToSkBitmap(this CTexture texture)
    {
        var dataSpan = new ReadOnlySpan<byte>(texture.Data);
        var convertedData = nint.Zero;

        var skColorType = SKColorType.Rgba8888;
        switch (texture.PixelFormat)
        {
            case EPixelFormat.PF_R8G8B8A8:
                break;
            case EPixelFormat.PF_A8R8G8B8:
            case EPixelFormat.PF_B8G8R8A8:
                skColorType = SKColorType.Bgra8888;
                break;
            case EPixelFormat.PF_R8:
            case EPixelFormat.PF_G8:
                skColorType = SKColorType.Gray8;
                break;
            case EPixelFormat.PF_FloatRGB:
            case EPixelFormat.PF_FloatRGBA:
            case EPixelFormat.PF_R32_FLOAT:
            case EPixelFormat.PF_R32G32B32F:
            case EPixelFormat.PF_A32B32G32R32F:
            case EPixelFormat.PF_A16B16G16R16:
            case EPixelFormat.PF_G16:
            case EPixelFormat.PF_G16R16:
            case EPixelFormat.PF_G16R16F:
            case EPixelFormat.PF_G32R32F:
            case EPixelFormat.PF_R16F:
            case EPixelFormat.PF_V8U8:
                ConvertToRgba8(texture, out convertedData);
                break;
            default:
                throw new NotImplementedException("Unsupported pixel format: " + texture.PixelFormat);
        }

        var info = new SKImageInfo(texture.Width, texture.Height, skColorType, SKAlphaType.Unpremul);
        return InstallPixels(dataSpan, convertedData, info);
    }

    public static Image<Rgba32> ToImage(this CTexture texture)
    {
        switch (texture.PixelFormat)
        {
            case EPixelFormat.PF_R8G8B8A8:
                return Image.LoadPixelData<Rgba32>(texture.Data, texture.Width, texture.Height);
            case EPixelFormat.PF_A8R8G8B8:
            case EPixelFormat.PF_B8G8R8A8:
            {
                using var bgra = Image.LoadPixelData<Bgra32>(texture.Data, texture.Width, texture.Height);
                return bgra.CloneAs<Rgba32>();
            }
            case EPixelFormat.PF_R8:
            case EPixelFormat.PF_G8:
            {
                using var gray = Image.LoadPixelData<L8>(texture.Data, texture.Width, texture.Height);
                return gray.CloneAs<Rgba32>();
            }
            case EPixelFormat.PF_FloatRGB:
            case EPixelFormat.PF_FloatRGBA:
            case EPixelFormat.PF_R32_FLOAT:
            case EPixelFormat.PF_R32G32B32F:
            case EPixelFormat.PF_A32B32G32R32F:
            case EPixelFormat.PF_A16B16G16R16:
            case EPixelFormat.PF_G16:
            case EPixelFormat.PF_G16R16:
            case EPixelFormat.PF_G16R16F:
            case EPixelFormat.PF_G32R32F:
            case EPixelFormat.PF_R16F:
            case EPixelFormat.PF_V8U8:
            {
                var span = ConvertToRgba8(texture, out var ptr);
                try
                {
                    return Image.LoadPixelData<Rgba32>(span, texture.Width, texture.Height);
                }
                finally
                {
                    MemoryUtils.NativeFree(ptr);
                }
            }
            default:
                throw new NotImplementedException("Unsupported pixel format: " + texture.PixelFormat);
        }
    }

    private static Span<byte> ConvertToRgba8(CTexture texture, out nint ptr)
    {
        var dataSpan = new ReadOnlySpan<byte>(texture.Data);
        return texture.PixelFormat switch
        {
            EPixelFormat.PF_FloatRGB or EPixelFormat.PF_FloatRGBA => ConvertTo8<Half>(texture.PixelFormat, texture.Width, texture.Height, dataSpan, ConvertHalfTo8, out ptr),
            EPixelFormat.PF_R32_FLOAT or EPixelFormat.PF_R32G32B32F => ConvertTo8<float>(texture.PixelFormat, texture.Width, texture.Height, dataSpan, ConvertFloatTo8, out ptr),
            EPixelFormat.PF_A32B32G32R32F => ConvertTo8<float>(texture.PixelFormat, texture.Width, texture.Height, dataSpan, ConvertFloatTo8, out ptr, true),
            EPixelFormat.PF_A16B16G16R16 => ConvertTo8<ushort>(texture.PixelFormat, texture.Width, texture.Height, dataSpan, Convert16To8, out ptr, true),
            EPixelFormat.PF_G16 => ConvertTo8<ushort>(texture.PixelFormat, texture.Width, texture.Height, dataSpan, Convert16To8, out ptr),
            EPixelFormat.PF_G16R16 => ConvertTo8<ushort>(texture.PixelFormat, texture.Width, texture.Height, dataSpan, Convert16To8, out ptr, true),
            EPixelFormat.PF_G16R16F => ConvertTo8<Half>(texture.PixelFormat, texture.Width, texture.Height, dataSpan, ConvertHalfTo8, out ptr, true),
            EPixelFormat.PF_G32R32F => ConvertTo8<float>(texture.PixelFormat, texture.Width, texture.Height, dataSpan, ConvertFloatTo8, out ptr, true),
            EPixelFormat.PF_R16F => ConvertTo8<Half>(texture.PixelFormat, texture.Width, texture.Height, dataSpan, ConvertHalfTo8, out ptr),
            EPixelFormat.PF_V8U8 => ConvertV8U8ToRGBA(texture.Width, texture.Height, dataSpan, out ptr),
            _ => throw new NotImplementedException("Unsupported pixel format: " + texture.PixelFormat)
        };
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static byte Convert16To8(ushort value) => FColor.Requantize16to8(value);
    
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static byte ConvertFloatTo8(float value) => (byte) Math.Clamp(value * 255.0f, 0, byte.MaxValue);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static byte ConvertHalfTo8(Half value) => (byte)Math.Clamp((float)value * 255.0f, 0, byte.MaxValue);

    private static unsafe Span<byte> ConvertV8U8ToRGBA(int width, int height, ReadOnlySpan<byte> data, out nint retPtr)
    {
        int pixelCount = width * height;
        const int bytesPerPixel = 4;

        var span = MemoryUtils.NativeAlloc<byte>(pixelCount * bytesPerPixel, out retPtr);
        byte* dst = (byte*)retPtr;

        for (int i = 0; i < pixelCount; i++)
        {
            sbyte v = (sbyte)data[i * 2 + 0];
            sbyte u = (sbyte)data[i * 2 + 1];

            float fx = u / 127f;
            float fy = v / 127f;
            float fz = MathF.Sqrt(MathF.Max(0f, 1f - (fx * fx + fy * fy)));

            int offset = i * bytesPerPixel;
            dst[offset + 0] = (byte)((fx * 0.5f + 0.5f) * 255f);
            dst[offset + 1] = (byte)((fy * 0.5f + 0.5f) * 255f);
            dst[offset + 2] = (byte)((fz * 0.5f + 0.5f) * 255f);
            dst[offset + 3] = 255;
        }

        return span;
    }

    private static unsafe Span<byte> ConvertTo8<T>(EPixelFormat pixelFormat, int width, int height, ReadOnlySpan<byte> inp, Func<T, byte> conversionFunc, out nint retPtr, bool flipOrder = false) where T : unmanaged
    {
        if (!PixelFormatUtils.PixelFormats.TryGetValue(pixelFormat, out var formatInfo))
            throw new NotImplementedException("Unsupported pixel format: " + pixelFormat);

        int channelCount = formatInfo.NumComponents;

        //(4 bytes per pixel for RGBA)
        var span = MemoryUtils.NativeAlloc<byte>(width * height * 4, out retPtr);

        fixed (byte* inpPtr = inp)
        {
            byte* outPtr = (byte*)retPtr;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int pixelOffset = (y * width + x) * channelCount * sizeof(T);
                    for (int c = 0; c < channelCount; c++)
                    {
                        int channelIndex = flipOrder ? (channelCount - 1 - c) : c;
                        T value = *(T*)(inpPtr + pixelOffset + channelIndex * sizeof(T));
                        *outPtr = conversionFunc(value);
                        outPtr += sizeof(byte);
                    }
                    FillMissingChannels(ref outPtr, channelCount);
                }
            }
        }
        return span;
    }

    private static unsafe void FillMissingChannels(ref byte* outPtr, int channelCount)
    {
        for (int i = channelCount; i < 4; i++)
        {
            switch (i)
            {
                case 3:  //Alpha channel
                case 2 when channelCount == 2:  //Special case for RG format
                    *outPtr = byte.MaxValue; //fill with MaxValue
                    break;
                default: // Copy the last channel (grayscale value)
                    *outPtr = *(outPtr - sizeof(byte));
                    break;
            }
            outPtr += sizeof(byte);
        }
    }

    private static SKBitmap InstallPixels(ReadOnlySpan<byte> data, nint pixelsPtr, SKImageInfo info)
    {
        var bitmap = new SKBitmap();
        if (pixelsPtr == nint.Zero)
        {
            var pixelsSpan = MemoryUtils.NativeAlloc<byte>(data.Length, out pixelsPtr);
            data.CopyTo(pixelsSpan);
        }
        bitmap.InstallPixels(info, pixelsPtr, info.RowBytes, static (address, _) => MemoryUtils.NativeFree(address));
        return bitmap;
    }

    #endregion
}
