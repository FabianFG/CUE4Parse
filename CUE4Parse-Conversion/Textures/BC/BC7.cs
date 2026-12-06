using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics.X86;
using CommunityToolkit.HighPerformance;

namespace CUE4Parse_Conversion.Textures.BC;

public static partial class BCDecoder
{
    public const int BC7BlockSize = 16;

    public static byte[] BC7(byte[] input, int sizeX, int sizeY, int sizeZ)
    {
        var (inputLayerSize, outputLayerSize) = ValidateAndGetLayerSizes(input, sizeX, sizeY, sizeZ, out byte[] output, BC7BlockSize);

        for (int i = 0, inputOffset = 0, outputOffset = 0; i < sizeZ; i++)
        {
            BC7(input.AsSpan(inputOffset, inputLayerSize), sizeX, sizeY, output.AsSpan(outputOffset, outputLayerSize));
            inputOffset += inputLayerSize;
            outputOffset += outputLayerSize;
        }

        return output;
    }

    public static void BC7(ReadOnlySpan<byte> input, int sizeX, int sizeY, int sizeZ, Span<byte> output)
    {
        var (inputLayerSize, outputLayerSize) = ValidateAndGetLayerSizes(input, sizeX, sizeY, sizeZ, output, BC7BlockSize);

        for (int i = 0, inputOffset = 0, outputOffset = 0; i < sizeZ; i++)
        {
            BC7(input.Slice(inputOffset, inputLayerSize), sizeX, sizeY, output.Slice(outputOffset, outputLayerSize));
            inputOffset += inputLayerSize;
            outputOffset += outputLayerSize;
        }
    }

    public static unsafe void BC7(ReadOnlySpan<byte> input, int sizeX, int sizeY, Span<byte> output)
    {
        ValidateBuffers(input, sizeX, sizeY, 1, output, BC7BlockSize);

        Span<byte> rgba = stackalloc byte[8 * 6];
        Span<uint> result = stackalloc uint[16];
        var incompleteBlocks = (sizeX & 3) != 0 || (sizeY & 3) != 0;

        fixed (uint* resPtr = result)
        fixed (byte* inputPtr = input)
        fixed (byte* outputPtr = output)
        {
            UInt128* src = (UInt128*) inputPtr;
            uint* dst = (uint*) outputPtr;

            for (int y = 0; y < sizeY; y += 4)
            {
                for (int x = 0; x < sizeX; x += 4)
                {
                    DecodeBC7Block(*src++, result, rgba);

                    uint* blockDst = dst + x;
                    if (incompleteBlocks && (x + 4 > sizeX || y + 4 > sizeY))
                    {
                        int width = Math.Min(4, sizeX - x);
                        int height = Math.Min(4, sizeY - y);

                        for (int row = 0; row < height; row++)
                        {
                            int srcOffset = row * 4;
                            for (int col = 0; col < width; col++)
                                blockDst[col] = result[srcOffset + col];

                            blockDst += sizeX;
                        }
                    }
                    else
                    {
                        Unsafe.CopyBlockUnaligned(blockDst + 0 * sizeX, resPtr +  0, 16);
                        Unsafe.CopyBlockUnaligned(blockDst + 1 * sizeX, resPtr +  4, 16);
                        Unsafe.CopyBlockUnaligned(blockDst + 2 * sizeX, resPtr +  8, 16);
                        Unsafe.CopyBlockUnaligned(blockDst + 3 * sizeX, resPtr + 12, 16);
                    }
                }
                dst += sizeX * 4;
            }
        }
    }

    public static void DecodeBC7Block(UInt128 compressedBlock, Span<uint> decompressedBlock, Span<byte> rgba)
    {
        var dword = (uint) compressedBlock;
		int zeros = BitOperations.TrailingZeroCount(dword);
		int pos = zeros >= 8 ? 8 : zeros + 1;
		int mode = int.Min(zeros, 8);

        if (mode >= 8)
        {
            decompressedBlock.Clear();
            return;
        }

        int partition = 0;
        int numPartitions = 1;
        int rotation = 0;
        int indexSelectionBit = 0;

        switch (mode)
        {
            case 0:
                numPartitions = 3;
                partition = (int) (dword >> pos) & 0xF;
                pos += 4;
                break;
            case 1 or 3 or 7:
                numPartitions = 2;
                partition = (int) (dword >> pos) & 0x3F;
                pos += 6;
                break;
            case 2:
                numPartitions = 3;
                partition = (int) (dword >> pos) & 0x3F;
                pos += 6;
                break;
            case 4:
                rotation = (int) (dword >> pos) & 0x3;
                pos += 2;
                indexSelectionBit = (int) (dword >> pos++) & 1;
                break;
            case 5:
                rotation = (int) (dword >> pos) & 0x3;
                pos += 2;
                break;
        }

        int numEndpoints = numPartitions * 2;

        // Extract endpoints
        var colorBits = BC7Tables.ActualBitsCount[0][mode];
        var colorMask = (1u << colorBits) - 1;
        var stride = colorBits * numEndpoints;
        for (int i = 0; i < 3; ++i)
        {
            var l = i * 2;
            var data = (uint) (compressedBlock >> pos);
            for (int j = 0; j < numEndpoints; ++j, l += 8)
            {
                rgba[l] = (byte) (data & colorMask);
                data >>= colorBits;
            }

            pos += stride;
        }

        var alphaBits = BC7Tables.ActualBitsCount[1][mode];
        if (alphaBits > 0)
        {
            var data = (uint) (compressedBlock >> pos);
            var alphaMask = (1u << alphaBits) - 1;
            var l = 6;
            for (int j = 0; j < numEndpoints; ++j, l += 8)
            {
                rgba[l] = (byte) (data & alphaMask);
                data >>= alphaBits;
            }
            pos += alphaBits * numEndpoints;
        }

        // Fully decode endpoints
        var rgbalong = rgba.Cast<byte, ulong>();
        if (mode is 0 or 1 or 3 or 6 or 7)
        {
            for (var j = 0; j < numEndpoints; j++)
            {
                rgbalong[j] <<= 1;
            }

            if (mode == 1)
            {
                // if P-bit is shared
                var pBits = (int)(compressedBlock >> pos) & 0x3;
                pos += 2;
                for (var j = 0; j < 4; j += 2)
                {
                    if ((pBits & 1) != 0)
                    {
                        rgbalong[j] |= 0x0001000100010001;
                        rgbalong[j+1] |= 0x0001000100010001;
                    }

                    pBits >>= 1;
                }
            }
            else
            {
                // unique P-bit per endpoint
                var pBits = (int)(compressedBlock >> pos) & ((1u << numEndpoints) - 1);
                pos += numEndpoints;
                for (var j = 0; j < numEndpoints; j++)
                {
                    rgbalong[j] |= (0UL - (ulong)(pBits & 1)) & 0x0001000100010001UL;
                    pBits >>= 1;
                }
            }
        }

        int s = colorBits + ((BC7Tables.ModeHasPBits >> mode) & 1);
        int sa = alphaBits + ((BC7Tables.ModeHasPBits >> mode) & 1);
        for (var j = 0; j < numEndpoints; j++)
        {
            var x = rgbalong[j] & 0x00FF00FF00FF;
            ulong a = 0xFF;
            if (alphaBits != 0)
            {
                a = rgbalong[j] >> 48;
                a <<= (8 - sa);
                a |= a >> sa;
            }

            x <<= 8 - s;
            rgbalong[j] = (x | x >> s | a << 48) & 0x00FF00FF00FF00FF;
        }

        int indexBits = mode switch
        {
            0 or 1 => 3,
            6 => 4,
            _ => 2
        };
        int indexBits2 = mode switch
        {
            4 => 3,
            5 => 2,
            _ => 0
        };
        ReadOnlySpan<int> weights = indexBits switch
        {
            2 => BC7Tables.AWeight2,
            3 => BC7Tables.AWeight3,
            _ => BC7Tables.AWeight4
        };

        [MethodImpl(MethodImplOptions.AggressiveOptimization | MethodImplOptions.AggressiveInlining)]
        uint FastInterpolate(int a, int b, int weight)
        {
            return (uint) (a + b * weight) >> 6;
        }

		if (numPartitions == 1)
        {
            ulong rgba0 = rgbalong[0];
            ulong rgba1 = rgbalong[1];
            if (indexBits2 == 0)
            {
                var data0 = (ulong) (compressedBlock >> pos);
                var mask0 = (1u << indexBits) - 1;
                for (int i = 0; i < 16; ++i)
                {
                    var anchor = (i - 1) >>> 31;
                    var weight = (ulong)weights[(int) (data0 & (mask0 >> anchor))];
                    data0 >>= indexBits - anchor;
                    var rgbai = (rgba0 * (64 - weight) + rgba1 * weight + 0x0020002000200020);
                    decompressedBlock[i] = BC7ExtractRGBA(rgbai);
                }

                return;
            }

            rgba0 &= 0x00FF00FF00FF;
            rgba1 &= 0x00FF00FF00FF;

			var (a0, a1) = ((rgba[6] << 6) + 32, rgba[14] - rgba[6]);

            var data = (ulong) (compressedBlock >> pos);
            var mask = (1u << indexBits) - 1;
            var data2 = (ulong) (compressedBlock >> (pos + 16 * indexBits - 1));
            var mask2 = (1u << indexBits2) - 1;
            ReadOnlySpan<int> weights2 = indexBits2 == 2 ? BC7Tables.AWeight2 : BC7Tables.AWeight3;
            for (int i = 0; i < 16; ++i)
            {
                ulong rgbai;
                var anchor = (i - 1) >>> 31;
                var weight = (ulong)weights[(int)(data & (mask >> anchor))];
                data >>= indexBits - anchor;

                var anchor2 = (i - 1) >>> 31;
                var weight2 = (ulong)weights2[(int)(data2 & (mask2 >> anchor2))];
                data2 >>= indexBits2 - anchor2;
                if (indexSelectionBit == 0)
                {
                    rgbai = (rgba0 * (64 - weight) + rgba1 * weight + 0x0020002000200020) | (ulong)FastInterpolate(a0, a1, (int)weight2) << 54;
                }
                else
                {
                    rgbai = (rgba0 * (64 - weight2) + rgba1 * weight2 + 0x0020002000200020) | (ulong)FastInterpolate(a0, a1, (int)weight) << 54;
                }

                var x = BC7ExtractRGBA(rgbai);
                var shift = ((rotation + 3) & 3) * 8;
                var t = ((x >> shift) ^ (x >> 24)) & 0xFF;
                x ^= (t << shift) | (t << 24);

                decompressedBlock[i] = x;
            }
        }
        else
        {
            var partitionTable = BC7Tables.PartitionSets[numPartitions - 2][partition];
            var data = (ulong) (compressedBlock >> pos);
            var mask = (1u << indexBits) - 1;

            for (int i = 0; i < 16; ++i)
            {
                int partitionSet = partitionTable[i];
                int anchor = partitionSet >> 7;
                var weight = (ulong)weights[(int)(data & (mask >> anchor))];
                data >>= indexBits - anchor;
                var p = (partitionSet & 0x03) * 2;

                var rgbai = (rgbalong[p] * (64 - weight) + rgbalong[p + 1] * weight + 0x0020002000200020);
                decompressedBlock[i] = BC7ExtractRGBA(rgbai);
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static uint BC7ExtractRGBA(ulong rgba)
    {
        if (Bmi2.X64.IsSupported)
        {
            return (uint) Bmi2.X64.ParallelBitExtract(rgba, 0x3FC03FC03FC03FC0);
        }

        rgba >>= 6;
        return (uint)((byte)rgba | (byte)(rgba >> 16) << 8 | (byte)(rgba >> 32) << 16 | (byte)(rgba >> 48) << 24);
    }
}
