namespace CUE4Parse_Conversion.Textures.BC;

public static partial class BCDecoder
{
    public const int BC1BlockSize = 8;

    public static byte[] BC1(byte[] input, int sizeX, int sizeY, int sizeZ)
    {
        var (inputLayerSize, outputLayerSize) = ValidateAndGetLayerSizes(input, sizeX, sizeY, sizeZ, out byte[] output, BC1BlockSize);

        for (int i = 0, inputOffset = 0, outputOffset = 0; i < sizeZ; i++)
        {
            BC1(input.AsSpan(inputOffset, inputLayerSize), sizeX, sizeY, output.AsSpan(outputOffset, outputLayerSize));
            inputOffset += inputLayerSize;
            outputOffset += outputLayerSize;
        }

        return output;
    }

    public static void BC1(ReadOnlySpan<byte> input, int sizeX, int sizeY, int sizeZ, Span<byte> output)
    {
        var (inputLayerSize, outputLayerSize) = ValidateAndGetLayerSizes(input, sizeX, sizeY, sizeZ, output, BC1BlockSize);

        for (int i = 0, inputOffset = 0, outputOffset = 0; i < sizeZ; i++)
        {
            BC1(input.Slice(inputOffset, inputLayerSize), sizeX, sizeY, output.Slice(outputOffset, outputLayerSize));
            inputOffset += inputLayerSize;
            outputOffset += outputLayerSize;
        }
    }

    public static unsafe void BC1(ReadOnlySpan<byte> input, int sizeX, int sizeY, Span<byte> output)
    {
        ValidateBuffers(input, sizeX, sizeY, 1, output, BC1BlockSize);
        Span<uint> colors = stackalloc uint[4];
        var incompleteBlocks = (sizeX & 3) != 0 || (sizeY & 3) != 0;

        fixed (byte* inputPtr = input)
        fixed (byte* outputPtr = output)
        fixed (uint* colorsPtr = colors)
        {
            ulong* src = (ulong*)inputPtr;
            uint* dst = (uint*)outputPtr;

            for (int y = 0; y < sizeY; y += 4)
            {
                for (int x = 0; x < sizeX; x += 4)
                {
                    var data = *src++;
                    ReadColorsBC1(data, colors);

                    uint bitmask = (uint)(data >> 32);
                    uint* blockDst = dst + x;
                    if (incompleteBlocks && (x + 4 > sizeX || y + 4 > sizeY))
                    {
                        int width = Math.Min(4, sizeX - x);
                        int height = Math.Min(4, sizeY - y);

                        for (int row = 0; row < height; row++)
                        {
                            int shift = row * 8;
                            for (int col = 0; col < width; col++)
                                blockDst[col] = colorsPtr[(bitmask >> (shift + col * 2)) & 3];

                            blockDst += sizeX;
                        }
                    }
                    else
                    {
                        blockDst[0] = colorsPtr[bitmask & 3]; bitmask >>= 2;
                        blockDst[1] = colorsPtr[bitmask & 3]; bitmask >>= 2;
                        blockDst[2] = colorsPtr[bitmask & 3]; bitmask >>= 2;
                        blockDst[3] = colorsPtr[bitmask & 3]; bitmask >>= 2;

                        blockDst += sizeX;
                        blockDst[0] = colorsPtr[bitmask & 3]; bitmask >>= 2;
                        blockDst[1] = colorsPtr[bitmask & 3]; bitmask >>= 2;
                        blockDst[2] = colorsPtr[bitmask & 3]; bitmask >>= 2;
                        blockDst[3] = colorsPtr[bitmask & 3]; bitmask >>= 2;

                        blockDst += sizeX;
                        blockDst[0] = colorsPtr[bitmask & 3]; bitmask >>= 2;
                        blockDst[1] = colorsPtr[bitmask & 3]; bitmask >>= 2;
                        blockDst[2] = colorsPtr[bitmask & 3]; bitmask >>= 2;
                        blockDst[3] = colorsPtr[bitmask & 3]; bitmask >>= 2;

                        blockDst += sizeX;
                        blockDst[0] = colorsPtr[bitmask & 3]; bitmask >>= 2;
                        blockDst[1] = colorsPtr[bitmask & 3]; bitmask >>= 2;
                        blockDst[2] = colorsPtr[bitmask & 3]; bitmask >>= 2;
                        blockDst[3] = colorsPtr[bitmask & 3];
                    }
                }
                dst += sizeX * 4;
            }
        }
    }
}
