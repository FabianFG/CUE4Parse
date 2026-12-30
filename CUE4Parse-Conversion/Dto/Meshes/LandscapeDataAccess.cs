using System.Diagnostics;
using System.Runtime.InteropServices;
using CUE4Parse.UE4.Assets.Exports.Component.Landscape;
using CUE4Parse.UE4.Assets.Exports.Texture;
using CUE4Parse.UE4.Exceptions;
using CUE4Parse.UE4.Objects.Core.Math;
using CUE4Parse.UE4.Readers;
using CUE4Parse_Conversion.Textures;

namespace CUE4Parse_Conversion.Dto.Meshes;

internal class FLandscapeComponentDataInterface
{
    // offset of this component's data into heightmap texture
    public readonly ULandscapeComponent Component;
    // private readonly bool _bWorkOnEditingLayer;
    private readonly int _heightmapStride;
    private readonly int _heightmapComponentOffsetX;
    private readonly int _heightmapComponentOffsetY;
    private readonly int _mipLevel = 0;

    public readonly int HeightmapSubsectionOffset;

    private readonly FColor[] _heightMipData;
    // private readonly unsafe FColor* _xyOffsetMipData;

    private readonly int _componentSizeVerts;
    private readonly int _subsectionSizeVerts;
    // private readonly int _componentNumSubsections;

    private readonly byte[]?[] _cache;
    private readonly Lock _dataLock = new();

    private bool _bEnsuredWeightmapTexCache;

    internal unsafe FLandscapeComponentDataInterface(ULandscapeComponent inComponent, int inMipLevel)
    {
        Component = inComponent;
        // _xyOffsetMipData = null;
        _mipLevel = inMipLevel;

        _cache = new byte[inComponent.GetWeightmapLayerAllocations().Length][];

        UTexture2D heightMapTexture = Component.GetHeightmap()!;

        var format = heightMapTexture.Format;
        Debug.Assert(heightMapTexture.Format == EPixelFormat.PF_B8G8R8A8);

        if (!PixelFormatUtils.PixelFormats.TryGetValue(format, out var formatInfo) || !formatInfo.Supported || formatInfo.BlockBytes == 0)
            throw new NotImplementedException($"The supplied pixel format {format} is not supported!");

        _heightmapStride = heightMapTexture.PlatformData.SizeX >> _mipLevel;
        _heightmapComponentOffsetX = (int)((heightMapTexture.PlatformData.SizeX >> _mipLevel) * Component.HeightmapScaleBias.Z);
        _heightmapComponentOffsetY = (int)((heightMapTexture.PlatformData.SizeY >> _mipLevel) * Component.HeightmapScaleBias.W);
        HeightmapSubsectionOffset = (Component.SubsectionSizeQuads + 1) >> _mipLevel;

        _componentSizeVerts = (Component.ComponentSizeQuads + 1) >> _mipLevel;
        _subsectionSizeVerts = (Component.SubsectionSizeQuads + 1) >> _mipLevel;
        // _componentNumSubsections = Component.NumSubsections;

        if (_mipLevel < heightMapTexture.PlatformData.Mips.Length)
        {
            Trace.Assert(heightMapTexture.Owner != null, "heightMapTexture.Owner != null");
            var platform = heightMapTexture.Owner!.Provider!.Versions.Platform;

            var mip = heightMapTexture.GetMip(_mipLevel) ?? throw new ParserException($"Failed to load height map mip {_mipLevel}");
            var bulkData = mip.BulkData?.Data ?? throw new ParserException($"Missing height map bulk data for mip {_mipLevel}");

            switch (platform)
            {
                case ETexturePlatform.XboxAndPlaystation4:
                    bulkData = PlatformDeswizzlers.DeswizzleXBPS4(bulkData, mip, formatInfo);
                    break;
                case ETexturePlatform.NintendoSwitch:
                    bulkData = PlatformDeswizzlers.GetDeswizzledData(bulkData, mip, formatInfo);
                    break;
                case ETexturePlatform.Playstation5 when heightMapTexture.CookPlatformTilingSettings is not ETextureCookPlatformTilingSettings.TCPTS_DoNotTile:
                    bulkData = PlatformDeswizzlers.DeswizzlePS5(bulkData, mip, formatInfo);
                    break;
            }

            var Ar = new FStreamArchive("HeightMap", new MemoryStream(bulkData));

            _heightMipData = Ar.ReadArray<FColor>(bulkData.Length / sizeof(FColor));
            Debug.Assert(Ar.Position == bulkData.Length);
            Debug.Assert(_heightMipData.Length == bulkData.Length / sizeof(FColor));

            // if (Component.XYOffsetmapTexture != null)
            // {
            // 	XYOffsetMipData = Component.XYOffsetmapTexture.GetMipData(MipLevel);
            // }
        }
        else
        {
            throw new ParserException($"Height map texture contains no mip level {_mipLevel}");
        }
    }

    private bool GetWeightMapIndex(FWeightmapLayerAllocationInfo allocationInfo, out int LayerIdx)
    {
        LayerIdx = -1;
        FWeightmapLayerAllocationInfo[] componentWeightmapLayerAllocations = Component.GetWeightmapLayerAllocations();
        UTexture2D[] componentWeightmapTextures = Component.GetWeightmapTextures();

        for (int Idx = 0; Idx < componentWeightmapLayerAllocations.Length; Idx++)
        {
            if (componentWeightmapLayerAllocations[Idx].LayerInfo.Equals(allocationInfo.LayerInfo))
            {
                LayerIdx = Idx;
                break;
            }
        }

        if (LayerIdx < 0)
        {
            return false;
        }

        if (componentWeightmapLayerAllocations[LayerIdx].WeightmapTextureIndex >= componentWeightmapTextures.Length)
            return false;
        if (componentWeightmapLayerAllocations[LayerIdx].WeightmapTextureChannel >= 4)
            return false;

        return true;
    }

    public bool EnsureWeightmapTextureDataCache()
    {
        var allocationInfos = Component.GetWeightmapLayerAllocations();
        for (var index = 0; index < allocationInfos.Length; index++)
        {
            var allocationInfo = allocationInfos[index];
            if (!GetWeightMapIndex(allocationInfo, out _))
                throw new ArgumentOutOfRangeException(); // "LayerInfo not found" should not happen

            if (!GetWeightmapTextureData(index, out _))
                return false;
        }

        _bEnsuredWeightmapTexCache = true;
        return true;
    }

    private bool GetWeightmapTextureData(int /*ULandscapeLayerInfoObject*/ layerIdx, out byte[]? outData)
    {
        if (_bEnsuredWeightmapTexCache)
        {
            // can read without lock
            outData = _cache[layerIdx];
            return true;
        }

        lock (_dataLock)
        {
            if (_cache[layerIdx] != null)
            {
                outData = _cache[layerIdx];
                return true;
            }
        }


        outData = [];
        var componentWeightmapLayerAllocations = Component.GetWeightmapLayerAllocations();
        var componentWeightmapTextures = Component.GetWeightmapTextures();

        int weightmapSize = ((Component.SubsectionSizeQuads + 1) * Component.NumSubsections) >> _mipLevel;
        outData = new byte[weightmapSize * weightmapSize]; // not *4 because we only want one channel

        // BGRA
        var weightTexture = componentWeightmapTextures[componentWeightmapLayerAllocations[layerIdx].WeightmapTextureIndex];
        var format = weightTexture.Format;

        if (!PixelFormatUtils.PixelFormats.TryGetValue(format, out var formatInfo) || !formatInfo.Supported || formatInfo.BlockBytes == 0)
            throw new NotImplementedException($"The supplied pixel format {format} is not supported!");

        var platform = weightTexture.Owner!.Provider!.Versions.Platform;
        var mip = weightTexture.GetMip(_mipLevel) ?? throw new ParserException($"WeightTexture contains no mip level {_mipLevel}");
        var bulkData = mip.BulkData?.Data ?? throw new ParserException($"Missing weight map bulk data for mip {_mipLevel}");

        switch (platform)
        {
            case ETexturePlatform.XboxAndPlaystation4:
                bulkData = PlatformDeswizzlers.DeswizzleXBPS4(bulkData!, mip, formatInfo);
                break;
            case ETexturePlatform.NintendoSwitch:
                bulkData = PlatformDeswizzlers.GetDeswizzledData(bulkData!, mip, formatInfo);
                break;
        }

        // FColor is BGRA
        // Channel remapping
        int[] channelOffsets = [
            (int)Marshal.OffsetOf<FColor>("R"),
            (int)Marshal.OffsetOf<FColor>("G"),
            (int)Marshal.OffsetOf<FColor>("B"),
            (int)Marshal.OffsetOf<FColor>("A")
        ];

        var offset = channelOffsets[componentWeightmapLayerAllocations[layerIdx].WeightmapTextureChannel];

        // separate the channel
        for (int i = 0; i < weightmapSize * weightmapSize; i++)
        {
            outData[i] = bulkData[i * 4 + offset];
        }

        lock (_dataLock) {
            _cache[layerIdx] = outData;
        }

        return true;
    }

    private FColor GetHeightData(int localX, int localY)
    {
#if true //LANDSCAPE_VALIDATE_DATA_ACCESS
        Debug.Assert(Component != null);
        Debug.Assert(_heightMipData != null);
        Debug.Assert(localX >= 0 && localY >= 0 && localX < _componentSizeVerts && localY < _componentSizeVerts);
#endif

        VertexXYToTexelXY(localX, localY, out var texelX, out var texelY);
        return _heightMipData[texelX + _heightmapComponentOffsetX + (texelY + _heightmapComponentOffsetY) * _heightmapStride];
    }

    internal byte GetLayerWeight(int localX, int localY, FWeightmapLayerAllocationInfo? /*ULandscapeLayerInfoObject*/ allocationInfo)
    {
        if (allocationInfo != null && GetWeightMapIndex(allocationInfo, out var LayerIdx))
            return GetLayerWeight(localX, localY, LayerIdx);

        return 0;
    }

    private byte GetLayerWeight(int localX, int localY, int /*ULandscapeLayerInfoObject*/ layerIdx)
    {
#if true //LANDSCAPE_VALIDATE_DATA_ACCESS
        Debug.Assert(Component != null);
        Debug.Assert(_heightMipData != null);
        Debug.Assert(localX >= 0 && localY >= 0 && localX < _componentSizeVerts && localY < _componentSizeVerts);
#endif

        VertexXYToTexelXY(localX, localY, out var texelX, out var texelY);

        var weightData = GetWeightmapTextureData(layerIdx, out var outData);

        // if (!GetWeightMapIndex(layerInfo, false, out var LayerIdx)) {
        // 	return 0;
        // 	throw new ArgumentOutOfRangeException(nameof(layerInfo), "LayerInfo not found");
        // }

        var componentWeightmapLayerAllocations = Component.GetWeightmapLayerAllocations();
        var weightmapTexture = Component.GetWeightmapTextures()[componentWeightmapLayerAllocations[layerIdx].WeightmapTextureIndex];

        var weightmapStride = weightmapTexture.PlatformData.SizeX >> _mipLevel;
        var weightmapComponentOffsetX = (int)((weightmapTexture.PlatformData.SizeX >> _mipLevel) * Component.WeightmapScaleBias.Z);
        var weightmapComponentOffsetY = (int)((weightmapTexture.PlatformData.SizeY >> _mipLevel) * Component.WeightmapScaleBias.W);

        if (weightData && outData != null)
        {
            return outData[texelX + weightmapComponentOffsetX + (texelY + weightmapComponentOffsetY) * weightmapStride];
            // return outData[texelX + texelY * weightmapSize];
        }

        return 0;
    }

    // public void GetHeightData(int LocalX, int LocalY, out float Height, out bool bHasHeight)
    // {
    // 	int TexelX = 0, TexelY = 0;
    // 	VertexXYToTexelXY(LocalX, LocalY, ref TexelX, ref TexelY);
    // }

    private void VertexXYToTexelXY(int VertX, int VertY, out int OutX, out int OutY)
    {
        ComponentXYToSubsectionXY(VertX, VertY, out var SubNumX, out var SubNumY, out var SubX, out var SubY);

        OutX = SubNumX * _subsectionSizeVerts + SubX;
        OutY = SubNumY * _subsectionSizeVerts + SubY;
    }

    private void ComponentXYToSubsectionXY(int compX, int compY, out int subNumX, out int subNumY, out int subX, out int subY)
    {
        // We do the calculation as if we're looking for the previous vertex.
        // This allows us to pick up the last shared vertex of every subsection correctly.
        subNumX = (compX - 1) / (_subsectionSizeVerts - 1);
        subNumY = (compY - 1) / (_subsectionSizeVerts - 1);
        subX = (compX - 1) % (_subsectionSizeVerts - 1) + 1;
        subY = (compY - 1) % (_subsectionSizeVerts - 1) + 1;

        // If we're asking for the first vertex, the calculation above will lead
        // to a negative SubNumX/Y, so we need to fix that case up.
        if (subNumX < 0)
        {
            subNumX = 0;
            subX = 0;
        }

        if (subNumY < 0)
        {
            subNumY = 0;
            subY = 0;
        }
    }

    internal void VertexIndexToXY(int vertexIndex, out int outX, out int outY)
    {
#if true //LANDSCAPE_VALIDATE_DATA_ACCESS
        Debug.Assert(_mipLevel == 0);
#endif
        outX = vertexIndex % _componentSizeVerts;
        outY = vertexIndex / _componentSizeVerts;
    }

    //private ushort GetHeight(int vertexIndex)
    //{
    //    VertexIndexToXY(vertexIndex, out var x, out var y);
    //    return GetHeight(x, y);
    //}

    public ushort GetHeight(int localX, int localY)
    {
        FColor texel = GetHeightData(localX, localY);
        return (ushort) ((texel.R << 8) + texel.G);
        // return (ushort)((texel->R << 8) + texel->G);
    }

    internal void XYtoVertexIndex(int vertX, int vertY, out int outVertexIndex)
    {
        outVertexIndex = vertY * _componentSizeVerts + vertX;
    }

    internal FVector GetLocalVertex(int localX, int localY)
    {
        var scaleFactor = (float) Component.ComponentSizeQuads / (float) (_componentSizeVerts - 1);
        GetXYOffset(localX, localY, out float xOffset, out float yOffset);
        return new FVector(localX * scaleFactor + xOffset, localY * scaleFactor + yOffset, GetLocalHeight(GetHeight(localX, localY)));
    }

    // same as GetLocalVertex but without the GetLocalHeight
    internal FVector GetVertex(int localX, int localY)
    {
        var scaleFactor = (float) Component.ComponentSizeQuads / (float) (_componentSizeVerts - 1);
        GetXYOffset(localX, localY, out float xOffset, out float yOffset);
        return new FVector(localX * scaleFactor + xOffset, localY * scaleFactor + yOffset, GetHeight(localX, localY));
    }

    private static float GetLocalHeight(ushort height)
    {
        const float LANDSCAPE_ZSCALE = 1.0f / 128.0f;
        const float MidValue = 32768f;
        // Reserved 2 bits for other purpose
        // Most significant bit - Visibility, 0 is visible(default), 1 is invisible
        // 2nd significant bit - Triangle flip, not implemented yet
        return (height - MidValue) * LANDSCAPE_ZSCALE;
    }

    private static void GetXYOffset(int x, int y, out float xOffset, out float yOffset)
    {
        // if (XYOffsetMipData != null)
        // if (XYOffsetMipData) // false
        // {
        // 	FColor* Texel = GetXYOffsetData(X, Y);
        // 	XOffset = ((float)((Texel->R << 8) + Texel->G) - 32768.f) * LANDSCAPE_XYOFFSET_SCALE;
        // 	YOffset = ((float)((Texel->B << 8) + Texel->A) - 32768.f) * LANDSCAPE_XYOFFSET_SCALE;
        // }
        // else
        {
            xOffset = yOffset = 0.0f;
        }
    }

    //private void GetXYOffset(int vertexIndex, out float xOffset, out float yOffset)
    //{
    //    VertexIndexToXY(vertexIndex, out var x, out var y);
    //    GetXYOffset(x, y, out xOffset, out yOffset);
    //}

    private void GetLocalTangentVectors(int localX, int localY, out FVector4 localTangentX, out FVector localTangentY, out FVector localTangentZ)
    {
        // Note: these are still pre-scaled, just not rotated

        FColor data = GetHeightData(localX, localY);
        // localTangentZ.X = 2.0f * data->B / 255.0f - 1.0f;
        localTangentZ.X = 2.0f * data.B / 255.0f - 1.0f;
        localTangentZ.Y = 2.0f * data.A / 255.0f - 1.0f;
        // localTangentZ.Y = 2.0f * data->A / 255.0f - 1.0f;
        localTangentZ.Z = (float) Math.Sqrt(1.0f - (localTangentZ.X * localTangentZ.X + localTangentZ.Y * localTangentZ.Y));
        localTangentX = new FVector4(-localTangentZ.Z, 0.0f, localTangentZ.X, 1.0f); // W=1.0??
        localTangentY = new FVector(0.0f, localTangentZ.Z, -localTangentZ.Y);
    }

    internal void GetLocalTangentVectors(int vertexIndex, out FVector4 localTangentX, out FVector localTangentY, out FVector localTangentZ)
    {
        VertexIndexToXY(vertexIndex, out var x, out var y);
        GetLocalTangentVectors(x, y, out localTangentX, out localTangentY, out localTangentZ);
    }
}
