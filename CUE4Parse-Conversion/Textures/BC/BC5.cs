namespace CUE4Parse_Conversion.Textures.BC;

public static partial class BCDecoder
{
    public const int BC5BlockSize = 16;

    public static byte[] BC5(byte[] input, int sizeX, int sizeY, int sizeZ)
    {
        var (inputLayerSize, outputLayerSize) = ValidateAndGetLayerSizes(input, sizeX, sizeY, sizeZ, out byte[] output, BC5BlockSize);

        for (int i = 0, inputOffset = 0, outputOffset = 0; i < sizeZ; i++)
        {
            BC5(input.AsSpan(inputOffset, inputLayerSize), sizeX, sizeY, output.AsSpan(outputOffset, outputLayerSize));
            inputOffset += inputLayerSize;
            outputOffset += outputLayerSize;
        }

        return output;
    }

    public static void BC5(ReadOnlySpan<byte> input, int sizeX, int sizeY, int sizeZ, Span<byte> output)
    {
        var (inputLayerSize, outputLayerSize) = ValidateAndGetLayerSizes(input, sizeX, sizeY, sizeZ, output, BC5BlockSize);

        for (int i = 0, inputOffset = 0, outputOffset = 0; i < sizeZ; i++)
        {
            BC5(input.Slice(inputOffset, inputLayerSize), sizeX, sizeY, output.Slice(outputOffset, outputLayerSize));
            inputOffset += inputLayerSize;
            outputOffset += outputLayerSize;
        }
    }

    public static unsafe void BC5(ReadOnlySpan<byte> input, int sizeX, int sizeY, Span<byte> output)
    {
        ValidateBuffers(input, sizeX, sizeY, 1, output, BC5BlockSize);

        Span<uint> r = stackalloc uint[8];
        Span<uint> g = stackalloc uint[8];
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
                    DecodeBC4Block(data, r);
                    DecodeBC5G(data2, g);

                    uint* blockDst = dst + x;
                    if (incompleteBlocks && (x + 4 > sizeX || y + 4 > sizeY))
                    {
                        int width = Math.Min(4, sizeX - x);
                        int height = Math.Min(4, sizeY - y);

                        var rbits = data >> 16;
                        var gbits = data2 >> 16;
                        for (int row = 0; row < height; row++)
                        {
                            for (int col = 0; col < width; col++)
                            {
                                var shift = row * 4 + col;
                                var rIndex = (int) ((rbits >> (shift * 3)) & 7);
                                var gIndex = (int) ((gbits >> (shift * 3)) & 7);
                                var rg = r[rIndex] | g[gIndex];
                                blockDst[col] = RestoreBlueChannel(rg);
                            }
                            blockDst += sizeX;
                        }
                    }
                    else
                    {
                        var rbits = (int)(data >> 16);
                        var gbits = (int)(data2 >> 16);
                        var rg0 = r[rbits & 7] | g[gbits & 7]; rbits >>= 3; gbits >>= 3;
                        var rg1 = r[rbits & 7] | g[gbits & 7]; rbits >>= 3; gbits >>= 3;
                        var rg2 = r[rbits & 7] | g[gbits & 7]; rbits >>= 3; gbits >>= 3;
                        var rg3 = r[rbits & 7] | g[gbits & 7]; rbits >>= 3; gbits >>= 3;
                        blockDst[0] = RestoreBlueChannel(rg0);
                        blockDst[1] = RestoreBlueChannel(rg1);
                        blockDst[2] = RestoreBlueChannel(rg2);
                        blockDst[3] = RestoreBlueChannel(rg3);

                        blockDst += sizeX;
                        rg0 = r[rbits & 7] | g[gbits & 7]; rbits >>= 3; gbits >>= 3;
                        rg1 = r[rbits & 7] | g[gbits & 7]; rbits >>= 3; gbits >>= 3;
                        rg2 = r[rbits & 7] | g[gbits & 7]; rbits >>= 3; gbits >>= 3;
                        rg3 = r[rbits & 7] | g[gbits & 7];
                        blockDst[0] = RestoreBlueChannel(rg0);
                        blockDst[1] = RestoreBlueChannel(rg1);
                        blockDst[2] = RestoreBlueChannel(rg2);
                        blockDst[3] = RestoreBlueChannel(rg3);

                        rbits = (int) (data >> 40);
                        gbits = (int) (data2 >> 40);
                        blockDst += sizeX;
                        rg0 = r[rbits & 7] | g[gbits & 7]; rbits >>= 3; gbits >>= 3;
                        rg1 = r[rbits & 7] | g[gbits & 7]; rbits >>= 3; gbits >>= 3;
                        rg2 = r[rbits & 7] | g[gbits & 7]; rbits >>= 3; gbits >>= 3;
                        rg3 = r[rbits & 7] | g[gbits & 7]; rbits >>= 3; gbits >>= 3;
                        blockDst[0] = RestoreBlueChannel(rg0);
                        blockDst[1] = RestoreBlueChannel(rg1);
                        blockDst[2] = RestoreBlueChannel(rg2);
                        blockDst[3] = RestoreBlueChannel(rg3);

                        blockDst += sizeX;
                        rg0 = r[rbits & 7] | g[gbits & 7]; rbits >>= 3; gbits >>= 3;
                        rg1 = r[rbits & 7] | g[gbits & 7]; rbits >>= 3; gbits >>= 3;
                        rg2 = r[rbits & 7] | g[gbits & 7]; rbits >>= 3; gbits >>= 3;
                        rg3 = r[rbits & 7] | g[gbits & 7];
                        blockDst[0] = RestoreBlueChannel(rg0);
                        blockDst[1] = RestoreBlueChannel(rg1);
                        blockDst[2] = RestoreBlueChannel(rg2);
                        blockDst[3] = RestoreBlueChannel(rg3);
                    }
                }
                dst += sizeX * 4;
            }
        }
    }
}
