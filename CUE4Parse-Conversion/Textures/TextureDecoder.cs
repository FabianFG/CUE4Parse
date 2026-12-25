using System.Buffers;
using System.Runtime.InteropServices;
using AssetRipper.TextureDecoder.Bc;
using AssetRipper.TextureDecoder.Pvrtc;
using AssetRipper.TextureDecoder.Rgb.Formats;
using CUE4Parse_Conversion.Textures.ASTC;
using CUE4Parse_Conversion.Textures.BC;
using CUE4Parse_Conversion.Textures.ETC;
using CUE4Parse_Conversion.Textures.Crunch;
using CUE4Parse_Conversion.Textures.Custom;
using CUE4Parse_Conversion.Options;
using CUE4Parse.Compression;
using CUE4Parse.UE4.Assets.Exports.Texture;
using CUE4Parse.UE4.Exceptions;
using CUE4Parse.UE4.Versions;
using CUE4Parse.Utils;

namespace CUE4Parse_Conversion.Textures;

public static class TextureDecoder
{
    [Obsolete("Optional AssetRipper(AR) decoders have been replaced with faster local implementations. AR is still used as the default decoder for BC6HSigned and PVRTC4 formats.")]
    public static bool UseAssetRipperTextureDecoder { get; set; } = false;
    //internal static readonly bool IsWindows = OperatingSystem.IsWindows();

    public static CTexture? Decode(this UTexture texture, int maxMipSize, ExportOptions options, CancellationToken cancellationToken = default)
        => texture.DecodeMip(texture.GetMipIndexByMaxSize(maxMipSize), options, cancellationToken: cancellationToken);

    public static CTexture? Decode(this UTexture texture, ExportOptions options, CancellationToken cancellationToken = default)
        => texture.DecodeMip(texture.GetFirstMipIndex(), options, cancellationToken: cancellationToken);

    public static CTexture? DecodeMip(this UTexture texture, int mipIndex, ExportOptions options, int zLayer = 0, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (texture.PlatformData is { FirstMipToSerialize: >= 0, VTData: { } vt } && vt.IsInitialized())
            return DecodeVT(texture, vt, mipIndex);

        var mip = texture.GetMip(mipIndex);
        if (mip is null) return null; // TODO: we should let it throw the exception

        DecodeTexture(texture, mip, options, zLayer, out var data, out var colorType, out var sizeX, out var sizeY, out _);
        return new CTexture(sizeX, sizeY, colorType, data);
    }

    private static unsafe Span<byte> GetSliceData(byte* data, int sizeX, int sizeY, int bytesPerPixel, int zLayer = 0)
    {
        var offset = sizeX * sizeY * bytesPerPixel;
        var startIndex = offset * zLayer;
        return new Span<byte>(data + startIndex, offset);
    }

    public static int GetMinLevel(FVirtualTextureBuiltData vt)
    {
        // currently we only use rgba8/bgra8
        var tileSize = vt.TileSize * vt.TileSize * sizeof(uint);
        for ( var i = 0; i < vt.NumMips; i++)
        {
            var tileOffsetData = vt.GetTileOffsetData(i);
            ulong length = (ulong)tileOffsetData.Height * tileOffsetData.Width * tileSize;
            if (length < (ulong)Array.MaxLength)
                return i;
        }
        return 0;
    }

    private static CTexture DecodeVT(UTexture texture, FVirtualTextureBuiltData vt, int mip = -1)
    {
        unsafe
        {
            var tileSize = (int) vt.TileSize;
            var tileBorderSize = (int) vt.TileBorderSize;
            var tilePixelSize = (int) vt.GetPhysicalTileSize();
            var minLevel = GetMinLevel(vt);
            int level = mip <= -1 ? minLevel : Math.Max(mip, minLevel);

            var tileOffsetData = vt.GetTileOffsetData(level);

            var bitmapWidth = (int) tileOffsetData.Width * tileSize;
            var bitmapHeight = (int) tileOffsetData.Height * tileSize;
            var maxLevel = Math.Ceiling(Math.Log2(Math.Max(tileOffsetData.Width, tileOffsetData.Height)));
            if (tileOffsetData.MaxAddress > 1 && (maxLevel == 0 || vt.IsLegacyData()))
            {
                // if we are here that means the mip is tiled and so the bitmap size must be lowered by one-fourth
                // if texture is legacy we must always lower the bitmap size because GetXXXXInTiles gives the number of tiles in mip 0
                // but that doesn't mean the mip is tiled in the first place
                var baseLevel = vt.IsLegacyData() ? maxLevel : Math.Ceiling(Math.Log2(Math.Max(vt.TileOffsetData[0].Width, vt.TileOffsetData[0].Height)));
                var factor = Convert.ToInt32(Math.Max(Math.Pow(2, vt.IsLegacyData() ? level : level - baseLevel), 1));
                bitmapWidth /= factor;
                bitmapHeight /= factor;
            }

            EPixelFormat colorType = EPixelFormat.PF_Unknown;
            void* pixelDataPtr = null;
            var bytesPerPixel = 0;
            var rowBytes = 0;
            var tileRowBytes = 0;
            var result = Span<byte>.Empty;

            for (uint layer = 0; layer < vt.NumLayers; layer++)
            {
                var layerFormat = vt.LayerTypes[layer];
                if (!PixelFormatUtils.PixelFormats.TryGetValue(layerFormat, out var formatInfo) || !formatInfo.Supported || formatInfo.BlockBytes == 0)
                    throw new NotImplementedException($"The supplied pixel format {layerFormat} is not supported!");

                var tileWidthInBlocks = tilePixelSize.DivideAndRoundUp(formatInfo.BlockSizeX);
                var tileHeightInBlocks = tilePixelSize.DivideAndRoundUp(formatInfo.BlockSizeY);
                var packedStride = tileWidthInBlocks * formatInfo.BlockBytes;
                var packedOutputSize = packedStride * tileHeightInBlocks;

                var layerData = ArrayPool<byte>.Shared.Rent(packedOutputSize);
                var crunchContextCache = new Dictionary<(int ChunkIndex, uint Layer), CrunchDecoder.CrunchContext>();

                for (uint tileIndexInMip = 0; tileIndexInMip < tileOffsetData.MaxAddress; tileIndexInMip++)
                {
                    if (!vt.IsValidAddress(level, tileIndexInMip)) continue;

                    var tileX = (int)MathUtils.ReverseMortonCode2(tileIndexInMip) * tileSize;
                    var tileY = (int)MathUtils.ReverseMortonCode2(tileIndexInMip >> 1) * tileSize;
                    var (chunkIndex, tileStart, tileLength) = vt.GetTileData(level, tileIndexInMip, layer);
                    if (tileStart == ~0u)
                    {
                        // skip empty blocks, could fill with LayerFallbackColors
                        continue;
                    }

                    if (vt.Chunks[chunkIndex].CodecType[layer] == EVirtualTextureCodec.ZippedGPU_DEPRECATED)
                        Compression.Decompress(vt.Chunks[chunkIndex].BulkData.Data!, (int)tileStart, (int)tileLength, layerData, 0, packedOutputSize, CompressionMethod.Zlib);
                    else if (vt.Chunks[chunkIndex].CodecType[layer] == EVirtualTextureCodec.Crunch_DEPRECATED)
                    {
                        var chunk = vt.Chunks[chunkIndex];
                        var chunkData = chunk.BulkData.Data!;
                        var contextKey = (chunkIndex, layer);
                        try
                        {
                            if (!crunchContextCache.TryGetValue(contextKey, out var context))
                            {
                                var headerOffset = (int) chunk.CodecPayloadOffset[layer];
                                var headerEnd = (int) chunk.CodecPayloadSize;
                                if (layer + 1 < chunk.CodecPayloadOffset.Length)
                                {
                                    var nextOffset = (int) chunk.CodecPayloadOffset[layer + 1];
                                    if (nextOffset > headerOffset)
                                        headerEnd = nextOffset;
                                }

                                var headerSize = headerEnd - headerOffset;
                                if (headerSize <= 0 || (headerOffset + headerSize) > chunkData.Length)
                                    throw new ParserException("Incorrect crunch codec payload");

                                context = new CrunchDecoder.CrunchContext(chunkData, headerOffset, headerSize);
                                crunchContextCache[contextKey] = context;
                            }

                            var rowPitch = (uint) (tilePixelSize / formatInfo.BlockSizeX * formatInfo.BlockBytes);
                            if (!context.TryDecompressSegment(chunkData, checked((int) tileStart), tileLength, layerData, rowPitch, 0))
                                throw new ParserException($"Failed to unpack tile ({tileX}, {tileY}) at {tileStart}");
                        }
                        catch (ParserException e)
                        {
                            Log.Error(e, "Failed to decompress crunch codec texture");
                            break;
                        }
                    }
                    else
                        Array.Copy(vt.Chunks[chunkIndex].BulkData.Data!, tileStart, layerData, 0, packedOutputSize);

                    DecodeBytes(layerData, tilePixelSize, tilePixelSize, 1, formatInfo, texture.IsNormalMap, out var data, out var tileColorType);

                    if (pixelDataPtr is null)
                    {
                        colorType = tileColorType;
                        if (!PixelFormatUtils.PixelFormats.TryGetValue(tileColorType, out var tempFormatInfo))
                            throw new NotImplementedException("Unsupported pixel format: " + tileColorType);
                        bytesPerPixel = tempFormatInfo.BlockBytes / (tempFormatInfo.BlockSizeX * tempFormatInfo.BlockSizeY * tempFormatInfo.BlockSizeZ);
                        rowBytes = bytesPerPixel * bitmapWidth;
                        tileRowBytes = tileSize * bytesPerPixel;
                        var imageBytes = bitmapHeight * bitmapWidth * bytesPerPixel;
                        pixelDataPtr = NativeMemory.Alloc((nuint)imageBytes);
                        result = new Span<byte>(pixelDataPtr, imageBytes);
                    }
                    else if (colorType != tileColorType)
                        throw new NotSupportedException("multiple pixelformats/colortypes in a single virtual image is not supported");

                    for (int i = 0; i < tileSize; i++)
                    {
                        var tileOffset = ((i + tileBorderSize) * tilePixelSize + tileBorderSize) * bytesPerPixel;
                        var offset = tileX * bytesPerPixel + (tileY + i) * rowBytes;
                        var srcSpan = data.AsSpan(tileOffset, tileRowBytes);
                        var destSpan = result[offset..];
                        srcSpan.CopyTo(destSpan);
                    }
                }

                // free crunch context
                foreach (var context in crunchContextCache.Values)
                    context.Dispose();

                ArrayPool<byte>.Shared.Return(layerData);
            }
            var managedData = GetSliceData((byte*)pixelDataPtr, bitmapWidth, bitmapHeight, bytesPerPixel).ToArray();
            NativeMemory.Free(pixelDataPtr);

            return new CTexture(bitmapWidth, bitmapHeight, colorType, managedData);
        }
    }

    public static CTexture[]? DecodeTextureArray(this UTexture2DArray texture, ExportOptions options, CancellationToken cancellationToken = default)
        => texture.DecodeTextureArray(texture.GetFirstMipIndex(), options, cancellationToken);

    public static CTexture[]? DecodeTextureArray(this UTexture2DArray texture, int mipIndex, ExportOptions options, CancellationToken cancellationToken = default)
        => texture.DecodeTextureArray(texture.GetMip(mipIndex), options, cancellationToken);

    public static unsafe CTexture[]? DecodeTextureArray(this UTexture2DArray texture, FTexture2DMipMap? mip, ExportOptions options, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (mip is null) return null; // TODO: we should let it throw the exception

        DecodeTexture(texture, mip, options, null, out var data, out var colorType, out var sizeX, out var sizeY, out var sizeZ);

        var bitmaps = new CTexture[sizeZ];
        var bytesPerPixel = GetBytesPerPixel(colorType);
        var offset = sizeX * sizeY * bytesPerPixel;

        fixed (byte* dataPtr = data)
        {
            for (var i = 0; i < sizeZ; i++)
            {
                if (offset * (i + 1) > data.Length)
                    break;
                bitmaps[i] = new CTexture(sizeX, sizeY, colorType, GetSliceData(dataPtr, sizeX, sizeY, bytesPerPixel, i).ToArray());
            }
        }
        return bitmaps;
    }

    private static void DecodeTexture(UTexture texture, FTexture2DMipMap? mip, ExportOptions options, int? zLayer, out byte[] data, out EPixelFormat colorType, out int sizeX, out int sizeY, out int sizeZ)
    {
        var format = texture.Format;
        if (mip?.BulkData?.Data is not { Length: > 0 } bytes)
            throw new ParserException("Supplied MipMap is null or has empty data!");
        if (!PixelFormatUtils.PixelFormats.TryGetValue(format, out var formatInfo) || !formatInfo.Supported || formatInfo.BlockBytes == 0)
            throw new NotImplementedException($"The supplied pixel format {format} is not supported!");

        sizeX = mip.SizeX;
        sizeY = mip.SizeY;
        sizeZ = mip.SizeZ;

        if (texture is UVolumeTexture or UTextureCube)
        {
            var slices = texture.PlatformData.GetNumSlices();
            if (texture.Owner?.Provider?.Versions.Game == EGame.GAME_Borderlands4)
            {
                slices = slices != 1 ? slices >> 1 : 1;
            }

            // A volume's depth shrinks with every mip and is written on the mip itself, while
            // PackedData only describes mip 0 and doesn't always work with it. Mips below 4.20
            // have no depth at all, so we fall back to the slice count when there's nothing usable
            if (texture is UVolumeTexture && sizeZ > 1)
            {
                slices = sizeZ;
            }

            sizeY *= slices;
            if (sizeZ == slices) sizeZ = 1;
        }

        // TODO: Only known game to use this is PUBG Mobile, not sure if this is right place to decompress, probably not and should be refactored
        if (texture.PlatformData.PixelFormat.EndsWith("_crunched", StringComparison.OrdinalIgnoreCase))
            bytes = CrunchDecoder.DecompressMip(bytes, sizeX, sizeY, sizeZ, formatInfo);

        // If the platform requires deswizzling, check if we should even try.
        if (options.TexturePlatform is not ETexturePlatform.DesktopMobile)
        {
            var blockSizeX = mip.SizeX / formatInfo.BlockSizeX;
            var blockSizeY = mip.SizeY / formatInfo.BlockSizeY;
            var totalBlocks = bytes.Length / formatInfo.BlockBytes;
            if (blockSizeX * blockSizeY > totalBlocks)
                throw new ParserException("The supplied MipMap could not be untiled!");
        }

        // Handle deswizzling if necessary.
        switch (options.TexturePlatform)
        {
            case ETexturePlatform.XboxAndPlaystation4:
                bytes = PlatformDeswizzlers.DeswizzleXBPS4(bytes, mip, formatInfo);
                break;
            case ETexturePlatform.NintendoSwitch:
                bytes = PlatformDeswizzlers.GetDeswizzledData(bytes, mip, formatInfo);
                break;
            case ETexturePlatform.Playstation5 when texture.CookPlatformTilingSettings is not ETextureCookPlatformTilingSettings.TCPTS_DoNotTile:
                bytes = PlatformDeswizzlers.DeswizzlePS5(bytes, mip, formatInfo);
                break;
        }

        // Array layers are stored one after another, cubes and volumes were already joined into a single tall layer
        if (zLayer is { } layer)
        {
            var layerCount = Math.Max(sizeZ, 1);
            if (layer < 0 || layer >= layerCount)
            {
                throw new ParserException($"Layer {layer} is out of range, the supplied MipMap has {layerCount} layer(s)!");
            }

            if (layerCount > 1)
            {
                var layerSize = formatInfo.Get2DImageSizeInBytes(sizeX, sizeY);
                bytes = bytes.AsSpan(layer * layerSize, layerSize).ToArray();
                sizeZ = 1;
            }
        }

        DecodeBytes(bytes, sizeX, sizeY, sizeZ, formatInfo, texture.IsNormalMap, out data, out colorType);
    }

    public static void DecodeBytes(byte[] bytes, int sizeX, int sizeY, int sizeZ, FPixelFormatInfo formatInfo, bool isNormalMap, out byte[] data, out EPixelFormat colorType)
    {
        //default return the original data and Format
        data = bytes;
        colorType = formatInfo.UnrealFormat;

        switch (formatInfo.UnrealFormat)
        {
            case EPixelFormat.PF_DXT1:
                data = BCDecoder.BC1(bytes, sizeX, sizeY, sizeZ);
                colorType = EPixelFormat.PF_R8G8B8A8;
                break;
            case EPixelFormat.PF_DXT3:
                data = BCDecoder.BC2(bytes, sizeX, sizeY, sizeZ);
                colorType = EPixelFormat.PF_R8G8B8A8;
                break;
            case EPixelFormat.PF_DXT5:
                data = BCDecoder.BC3(bytes, sizeX, sizeY, sizeZ);
                colorType = EPixelFormat.PF_R8G8B8A8;
                break;
            case EPixelFormat.PF_ASTC_4x4:
            case EPixelFormat.PF_ASTC_6x6:
            case EPixelFormat.PF_ASTC_8x8:
            case EPixelFormat.PF_ASTC_10x10:
            case EPixelFormat.PF_ASTC_12x12:
            case EPixelFormat.PF_ASTC_5x5:
            case EPixelFormat.PF_ASTC_8x5:
            case EPixelFormat.PF_ASTC_8x6:
            case EPixelFormat.PF_ASTC_10x8:
                data = ASTCDecoder.DecodeASTC(bytes, sizeX, sizeY, sizeZ, formatInfo.BlockSizeX, formatInfo.BlockSizeY, isNormalMap ? ASTCDecoder.AstcChannelMode.RG0A : ASTCDecoder.AstcChannelMode.RGBA);
                colorType = EPixelFormat.PF_R8G8B8A8;
                break;
            case EPixelFormat.PF_ASTC_4x4_NORM_RG:
            case EPixelFormat.PF_ASTC_6x6_NORM_RG:
            case EPixelFormat.PF_ASTC_8x8_NORM_RG:
            case EPixelFormat.PF_ASTC_10x10_NORM_RG:
            case EPixelFormat.PF_ASTC_12x12_NORM_RG:
                data = ASTCDecoder.DecodeASTC(bytes, sizeX, sizeY, sizeZ, formatInfo.BlockSizeX, formatInfo.BlockSizeY, ASTCDecoder.AstcChannelMode.RRRG);
                colorType = EPixelFormat.PF_R8G8B8A8;
                break;
            case EPixelFormat.PF_BC4:
                data = BCDecoder.BC4(bytes, sizeX, sizeY, sizeZ);
                colorType = EPixelFormat.PF_R8G8B8A8;
                break;
            case EPixelFormat.PF_BC5:
                // Blue channel is already restored in BCDecoder.BC5
                data = BCDecoder.BC5(bytes, sizeX, sizeY, sizeZ);
                colorType = EPixelFormat.PF_R8G8B8A8;
                break;
            case EPixelFormat.PF_BC6H:
                data = BCDecoder.BC6H(bytes, sizeX, sizeY, sizeZ);
                colorType = EPixelFormat.PF_R8G8B8A8;
                break;
            case EPixelFormat.PF_BC6H_Signed:
                Bc6h.Decompress<ColorRGBA<byte>, byte>(bytes, sizeX, sizeY, true, out data);
                colorType = EPixelFormat.PF_R8G8B8A8;
                break;
            case EPixelFormat.PF_BC7:
                data = BCDecoder.BC7(bytes, sizeX, sizeY, sizeZ);
                colorType = EPixelFormat.PF_R8G8B8A8;
                break;
            case EPixelFormat.PF_ETC1:
                data = EtcDecoder.Etc1(bytes, sizeX, sizeY, sizeZ);
                colorType = EPixelFormat.PF_R8G8B8A8;
                break;
            case EPixelFormat.PF_ETC2_RGB:
                data = EtcDecoder.Etc2(bytes, sizeX, sizeY, sizeZ);
                colorType = EPixelFormat.PF_R8G8B8A8;
                break;
            case EPixelFormat.PF_ETC2_RGBA:
                data = EtcDecoder.Etc2A8(bytes, sizeX, sizeY, sizeZ);
                colorType = EPixelFormat.PF_R8G8B8A8;
                break;
            case EPixelFormat.PF_ETC2_R11:
            case EPixelFormat.PF_ETC2_R11_EAC:
                data = EtcDecoder.EacR11(bytes, sizeX, sizeY, sizeZ);
                colorType = EPixelFormat.PF_R8G8B8A8;
                break;
            case EPixelFormat.PF_ETC2_RG11_EAC:
                data = EtcDecoder.EacRG11(bytes, sizeX, sizeY, sizeZ);
                colorType = EPixelFormat.PF_R8G8B8A8;
                break;
            // Uses AssetRipper since depth data doesn't exist
            // If this format is used in any UE4/UE5, then switch to the different decoder
            case EPixelFormat.PF_PVRTC2:
                PvrtcDecoder.DecompressPVRTC<ColorRGBA<byte>, byte>(bytes, sizeX, sizeY, true, out data);
                colorType = EPixelFormat.PF_R8G8B8A8;
                break;
            case EPixelFormat.PF_PVRTC4:
                PvrtcDecoder.DecompressPVRTC<ColorRGBA<byte>, byte>(bytes, sizeX, sizeY, false, out data);
                colorType = EPixelFormat.PF_R8G8B8A8;
                break;
            case EPixelFormat.PF_B4G4R4A4:
                data = CustomFormatDecoder.B4G4R4A4(bytes, sizeX, sizeY, sizeZ);
                colorType = EPixelFormat.PF_B8G8R8A8;
                break;
            case EPixelFormat.PF_A2B10G10R10:
                data = CustomFormatDecoder.A2B10G10R10(bytes, sizeX, sizeY, sizeZ);
                colorType = EPixelFormat.PF_R8G8B8A8;
                break;
            //SECTION: raw formats. Do nothing, we return original format and data
            case EPixelFormat.PF_A8R8G8B8:
            case EPixelFormat.PF_B8G8R8A8:
            case EPixelFormat.PF_V8U8:
            case EPixelFormat.PF_G8:
            case EPixelFormat.PF_A32B32G32R32F:
            case EPixelFormat.PF_FloatRGB:
            case EPixelFormat.PF_FloatRGBA:
            case EPixelFormat.PF_R32_FLOAT:
            case EPixelFormat.PF_G16R16F:
            case EPixelFormat.PF_G16R16:
            case EPixelFormat.PF_G32R32F:
            case EPixelFormat.PF_A16B16G16R16:
            case EPixelFormat.PF_R16F:
            case EPixelFormat.PF_G16:
            case EPixelFormat.PF_R32G32B32F:
                break;

            case EPixelFormat.PF_R16F_FILTER:
                colorType = EPixelFormat.PF_R16F;
                break;
            case EPixelFormat.PF_G16R16F_FILTER:
                colorType = EPixelFormat.PF_G16R16F;
                break;

            default:
                throw new NotImplementedException($"Unknown pixel format: {formatInfo.UnrealFormat}");
        }
    }

    private static int GetBytesPerPixel(EPixelFormat pixelFormat)
    {
        var formatKvp = PixelFormatUtils.PixelFormats.ElementAtOrDefault((int) pixelFormat)!;
        var formatInfo = formatKvp.Value;
        return formatInfo.BlockBytes / (formatInfo.BlockSizeX * formatInfo.BlockSizeY * formatInfo.BlockSizeZ);
    }
}
