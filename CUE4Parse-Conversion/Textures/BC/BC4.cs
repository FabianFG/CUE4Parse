namespace CUE4Parse_Conversion.Textures.BC;

public static partial class BCDecoder
{
    public const int BC4BlockSize = 8;

    public static byte[] BC4(byte[] input, int sizeX, int sizeY, int sizeZ)
    {
        var (inputLayerSize, outputLayerSize) = ValidateAndGetLayerSizes(input, sizeX, sizeY, sizeZ, out byte[] output, BC4BlockSize);

        for (int i = 0, inputOffset = 0, outputOffset = 0; i < sizeZ; i++)
        {
            BC4(input.AsSpan(inputOffset, inputLayerSize), sizeX, sizeY, output.AsSpan(outputOffset, outputLayerSize));
            inputOffset += inputLayerSize;
            outputOffset += outputLayerSize;
        }

        return output;
    }

    public static void BC4(ReadOnlySpan<byte> input, int sizeX, int sizeY, int sizeZ, Span<byte> output)
    {
        var (inputLayerSize, outputLayerSize) = ValidateAndGetLayerSizes(input, sizeX, sizeY, sizeZ, output, BC4BlockSize);

        for (int i = 0, inputOffset = 0, outputOffset = 0; i < sizeZ; i++)
        {
            BC4(input.Slice(inputOffset, inputLayerSize), sizeX, sizeY, output.Slice(outputOffset, outputLayerSize));
            inputOffset += inputLayerSize;
            outputOffset += outputLayerSize;
        }
    }

    public static unsafe void BC4(ReadOnlySpan<byte> input, int sizeX, int sizeY, Span<byte> output)
    {
        ValidateBuffers(input, sizeX, sizeY, 1, output, BC4BlockSize);

        Span<uint> colors = stackalloc uint[8];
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
                    DecodeBC4Block(data, colors);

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
                                var alphaIndex = (int) ((bits >> (shift * 3)) & 7);
                                blockDst[col] = colors[alphaIndex];
                            }
                            blockDst += sizeX;
                        }
                    }
                    else
                    {
                        var bits = (int)(data >> 16);
                        blockDst[0] = colors[bits & 7]; bits >>= 3;
                        blockDst[1] = colors[bits & 7]; bits >>= 3;
                        blockDst[2] = colors[bits & 7]; bits >>= 3;
                        blockDst[3] = colors[bits & 7]; bits >>= 3;

                        blockDst += sizeX;
                        blockDst[0] = colors[bits & 7]; bits >>= 3;
                        blockDst[1] = colors[bits & 7]; bits >>= 3;
                        blockDst[2] = colors[bits & 7]; bits >>= 3;
                        blockDst[3] = colors[bits & 7];

                        bits = (int) (data >> 40);
                        blockDst += sizeX;
                        blockDst[0] = colors[bits & 7]; bits >>= 3;
                        blockDst[1] = colors[bits & 7]; bits >>= 3;
                        blockDst[2] = colors[bits & 7]; bits >>= 3;
                        blockDst[3] = colors[bits & 7]; bits >>= 3;

                        blockDst += sizeX;
                        blockDst[0] = colors[bits & 7]; bits >>= 3;
                        blockDst[1] = colors[bits & 7]; bits >>= 3;
                        blockDst[2] = colors[bits & 7]; bits >>= 3;
                        blockDst[3] = colors[bits & 7];
                    }
                }
                dst += sizeX * 4;
            }
        }
    }
}
