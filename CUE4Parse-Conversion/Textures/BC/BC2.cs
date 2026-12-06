using System.Runtime.Intrinsics.X86;

namespace CUE4Parse_Conversion.Textures.BC;

public static partial class BCDecoder
{
    public const int BC2BlockSize = 16;

    public static byte[] BC2(byte[] input, int sizeX, int sizeY, int sizeZ)
    {
        var (inputLayerSize, outputLayerSize) = ValidateAndGetLayerSizes(input, sizeX, sizeY, sizeZ, out byte[] output, BC2BlockSize);

        for (int i = 0, inputOffset = 0, outputOffset = 0; i < sizeZ; i++)
        {
            BC2(input.AsSpan(inputOffset, inputLayerSize), sizeX, sizeY, output.AsSpan(outputOffset, outputLayerSize));
            inputOffset += inputLayerSize;
            outputOffset += outputLayerSize;
        }

        return output;
    }

    public static void BC2(ReadOnlySpan<byte> input, int sizeX, int sizeY, int sizeZ, Span<byte> output)
    {
        var (inputLayerSize, outputLayerSize) = ValidateAndGetLayerSizes(input, sizeX, sizeY, sizeZ, output, BC2BlockSize);

        for (int i = 0, inputOffset = 0, outputOffset = 0; i < sizeZ; i++)
        {
            BC2(input.Slice(inputOffset, inputLayerSize), sizeX, sizeY, output.Slice(outputOffset, outputLayerSize));
            inputOffset += inputLayerSize;
            outputOffset += outputLayerSize;
        }
    }

    private static ulong BC2GetAlpha(ulong alphaBits)
    {
        if (Bmi2.X64.IsSupported)
        {
            return Bmi2.X64.ParallelBitDeposit(alphaBits, 0x0F0F0F0F0F0F0F0F) * 17;
        }
        else
        {
            ulong alpha = 0;
            for (var i = 0; i < 64; i += 8)
            {
                alpha |= (alphaBits & 0xF) << i;
                alphaBits >>= 4;
            }

            return alpha * 17;
        }
    }

    public static unsafe void BC2(ReadOnlySpan<byte> input, int sizeX, int sizeY, Span<byte> output)
    {
        ValidateBuffers(input, sizeX, sizeY, 1, output, BC2BlockSize);

        Span<uint> colors = stackalloc uint[4];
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
                    var alphaBits = *src++;
                    var data = *src++;
                    ReadColorsBC3(data, colors);
                    int bitmask = (int)(data >> 32);

                    uint* blockDst = dst + x;
                    if (incompleteBlocks && (x + 4 > sizeX || y + 4 > sizeY))
                    {
                        int width = Math.Min(4, sizeX - x);
                        int height = Math.Min(4, sizeY - y);

                        for (int row = 0; row < height; row++)
                        {
                            for (int col = 0; col < width; col++)
                            {
                                var shift = row * 8 + col * 2;
                                blockDst[col] = colors[(bitmask >> shift) & 3] | (((uint)(alphaBits >> (shift * 2) & 0xF) * 17) << 24);
                            }
                            blockDst += sizeX;
                        }
                    }
                    else
                    {
                        var bits = BC2GetAlpha(alphaBits);
                        blockDst[0] = colors[bitmask & 3] | (uint)((byte)bits << 24);
                        bitmask >>= 2; bits >>= 8;
                        blockDst[1] = colors[bitmask & 3] | (uint)((byte)bits << 24);
                        bitmask >>= 2; bits >>= 8;
                        blockDst[2] = colors[bitmask & 3] | (uint)((byte)bits << 24);
                        bitmask >>= 2; bits >>= 8;
                        blockDst[3] = colors[bitmask & 3] | (uint)((byte)bits << 24);
                        bitmask >>= 2; bits >>= 8;

                        blockDst += sizeX;
                        blockDst[0] = colors[bitmask & 3] | (uint)((byte)bits << 24);
                        bitmask >>= 2; bits >>= 8;
                        blockDst[1] = colors[bitmask & 3] | (uint)((byte)bits << 24);
                        bitmask >>= 2; bits >>= 8;
                        blockDst[2] = colors[bitmask & 3] | (uint)((byte)bits << 24);
                        bitmask >>= 2; bits >>= 8;
                        blockDst[3] = colors[bitmask & 3] | (uint)((byte)bits << 24);
                        bitmask >>= 2;

                        blockDst += sizeX;
                        bits = BC2GetAlpha(alphaBits >> 32);
                        blockDst[0] = colors[bitmask & 3] | (uint)((byte)bits << 24);
                        bitmask >>= 2; bits >>= 8;
                        blockDst[1] = colors[bitmask & 3] | (uint)((byte)bits << 24);
                        bitmask >>= 2; bits >>= 8;
                        blockDst[2] = colors[bitmask & 3] | (uint)((byte)bits << 24);
                        bitmask >>= 2; bits >>= 8;
                        blockDst[3] = colors[bitmask & 3] | (uint)((byte)bits << 24);
                        bitmask >>= 2; bits >>= 8;

                        blockDst += sizeX;
                        blockDst[0] = colors[bitmask & 3] | (uint)((byte)bits << 24);
                        bitmask >>= 2; bits >>= 8;
                        blockDst[1] = colors[bitmask & 3] | (uint)((byte)bits << 24);
                        bitmask >>= 2; bits >>= 8;
                        blockDst[2] = colors[bitmask & 3] | (uint)((byte)bits << 24);
                        bitmask >>= 2; bits >>= 8;
                        blockDst[3] = colors[bitmask & 3] | (uint)((byte)bits << 24);
                    }
                }
                dst += sizeX * 4;
            }
        }
    }
}
