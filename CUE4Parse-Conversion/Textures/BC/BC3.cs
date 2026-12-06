namespace CUE4Parse_Conversion.Textures.BC;

public static partial class BCDecoder
{
    public const int BC3BlockSize = 16;

    public static byte[] BC3(byte[] input, int sizeX, int sizeY, int sizeZ)
    {
        var (inputLayerSize, outputLayerSize) = ValidateAndGetLayerSizes(input, sizeX, sizeY, sizeZ, out byte[] output, BC3BlockSize);

        for (int i = 0, inputOffset = 0, outputOffset = 0; i < sizeZ; i++)
        {
            BC3(input.AsSpan(inputOffset, inputLayerSize), sizeX, sizeY, output.AsSpan(outputOffset, outputLayerSize));
            inputOffset += inputLayerSize;
            outputOffset += outputLayerSize;
        }

        return output;
    }

    public static void BC3(ReadOnlySpan<byte> input, int sizeX, int sizeY, int sizeZ, Span<byte> output)
    {
        var (inputLayerSize, outputLayerSize) = ValidateAndGetLayerSizes(input, sizeX, sizeY, sizeZ, output, BC3BlockSize);

        for (int i = 0, inputOffset = 0, outputOffset = 0; i < sizeZ; i++)
        {
            BC3(input.Slice(inputOffset, inputLayerSize), sizeX, sizeY, output.Slice(outputOffset, outputLayerSize));
            inputOffset += inputLayerSize;
            outputOffset += outputLayerSize;
        }
    }

    public static unsafe void BC3(ReadOnlySpan<byte> input, int sizeX, int sizeY, Span<byte> output)
    {
        ValidateBuffers(input, sizeX, sizeY, 1, output, BC3BlockSize);

        Span<uint> colors = stackalloc uint[4];
        Span<uint> alpha = stackalloc uint[8];
        var incompleteBlocks = (sizeX & 3) != 0 || (sizeY & 3) != 0;

        fixed (byte* inputPtr = input)
        fixed (byte* outputPtr = output)
        {
            ulong* src = (ulong*)inputPtr;
            uint* dst = (uint*)outputPtr;

            for (int y = 0; y < sizeY; y += 4)
            {
                for (int x = 0; x < sizeX; x += 4)
                {
                    var data = *src++;
                    var data2 = *src++;
                    ReadColorsBC3(data2, colors);
                    DecodeBC3Alpha(data, alpha);
                    int bitmask = (int)(data2 >> 32);

                    uint* blockDst = dst + x;
                    if (incompleteBlocks && (x + 4 > sizeX || y + 4 > sizeY))
                    {
                        int width = Math.Min(4, sizeX - x);
                        int height = Math.Min(4, sizeY - y);

                        var bits = data >> 16;
                        for (int row = 0; row < height; row++)
                        {
                            for (int col = 0; col < width; col++)
                            {
                                var shift = row * 4 + col;
                                var colorIndex = (bitmask >> (shift * 2)) & 3;
                                var alphaIndex = (int) ((bits >> (shift * 3)) & 7);
                                blockDst[col] = colors[colorIndex] | alpha[alphaIndex];
                            }
                            blockDst += sizeX;
                        }
                    }
                    else
                    {
                        var bits = (int)(data >> 16);
                        blockDst[0] = colors[bitmask & 3] | alpha[bits & 7]; bitmask >>= 2; bits >>= 3;
                        blockDst[1] = colors[bitmask & 3] | alpha[bits & 7]; bitmask >>= 2; bits >>= 3;
                        blockDst[2] = colors[bitmask & 3] | alpha[bits & 7]; bitmask >>= 2; bits >>= 3;
                        blockDst[3] = colors[bitmask & 3] | alpha[bits & 7]; bitmask >>= 2; bits >>= 3;

                        blockDst += sizeX;
                        blockDst[0] = colors[bitmask & 3] | alpha[bits & 7]; bitmask >>= 2; bits >>= 3;
                        blockDst[1] = colors[bitmask & 3] | alpha[bits & 7]; bitmask >>= 2; bits >>= 3;
                        blockDst[2] = colors[bitmask & 3] | alpha[bits & 7]; bitmask >>= 2; bits >>= 3;
                        blockDst[3] = colors[bitmask & 3] | alpha[bits & 7]; bitmask >>= 2;

                        bits = (int) (data >> 40);
                        blockDst += sizeX;
                        blockDst[0] = colors[bitmask & 3] | alpha[bits & 7]; bitmask >>= 2; bits >>= 3;
                        blockDst[1] = colors[bitmask & 3] | alpha[bits & 7]; bitmask >>= 2; bits >>= 3;
                        blockDst[2] = colors[bitmask & 3] | alpha[bits & 7]; bitmask >>= 2; bits >>= 3;
                        blockDst[3] = colors[bitmask & 3] | alpha[bits & 7]; bitmask >>= 2; bits >>= 3;

                        blockDst += sizeX;
                        blockDst[0] = colors[bitmask & 3] | alpha[bits & 7]; bitmask >>= 2; bits >>= 3;
                        blockDst[1] = colors[bitmask & 3] | alpha[bits & 7]; bitmask >>= 2; bits >>= 3;
                        blockDst[2] = colors[bitmask & 3] | alpha[bits & 7]; bitmask >>= 2; bits >>= 3;
                        blockDst[3] = colors[bitmask & 3] | alpha[bits & 7];
                    }
                }
                dst += sizeX * 4;
            }
        }
    }
}
