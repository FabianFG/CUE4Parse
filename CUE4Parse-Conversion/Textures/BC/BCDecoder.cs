using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.X86;

namespace CUE4Parse_Conversion.Textures.BC;

public static partial class BCDecoder
{
    public delegate void LayerDecoder(ReadOnlySpan<byte> input, int sizeX, int sizeY, Span<byte> output);

    public static byte[] DecodeBC(byte[] input, int sizeX, int sizeY, int sizeZ, LayerDecoder layerDecoder, int blockSize)
    {
        var (inputLayerSize, outputLayerSize) = ValidateAndGetLayerSizes(input, sizeX, sizeY, sizeZ, out byte[] output, blockSize);

        for (int i = 0, inputOffset = 0, outputOffset = 0; i < sizeZ; i++)
        {
            layerDecoder(input.AsSpan(inputOffset, inputLayerSize), sizeX, sizeY, output.AsSpan(outputOffset, outputLayerSize));
            inputOffset += inputLayerSize;
            outputOffset += outputLayerSize;
        }

        return output;
    }

    public static void DecodeBC(ReadOnlySpan<byte> input, int sizeX, int sizeY, int sizeZ, Span<byte> output, LayerDecoder layerDecoder, int blockSize)
    {
        var (inputLayerSize, outputLayerSize) = ValidateAndGetLayerSizes(input, sizeX, sizeY, sizeZ, output, blockSize);

        for (int i = 0, inputOffset = 0, outputOffset = 0; i < sizeZ; i++)
        {
            layerDecoder(input.Slice(inputOffset, inputLayerSize), sizeX, sizeY, output.Slice(outputOffset, outputLayerSize));
            inputOffset += inputLayerSize;
            outputOffset += outputLayerSize;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static (int InputLayerSize, int OutputLayerSize) ValidateAndGetLayerSizes(ReadOnlySpan<byte> input, int sizeX, int sizeY, int sizeZ, out byte[] output, int blockSize)
    {
        var inputLayerSize = BCLayerSize(sizeX, sizeY, blockSize);
        var inputSize = inputLayerSize * sizeZ;
        if (input.Length < inputSize)
            throw new ArgumentException($"Input length {input.Length} is smaller than expected size {inputSize}");

        var outputLayerSize = sizeX * sizeY * sizeof(uint);
        var outputSize = outputLayerSize * sizeZ;
        output = new byte[outputSize];

        return (inputLayerSize, outputLayerSize);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static (int InputLayerSize, int OutputLayerSize) ValidateAndGetLayerSizes(ReadOnlySpan<byte> input, int sizeX, int sizeY, int sizeZ, Span<byte> output, int blockSize)
    {
        var inputLayerSize = BCLayerSize(sizeX, sizeY, blockSize);
        var inputSize = inputLayerSize * sizeZ;
        if (input.Length < inputSize)
            throw new ArgumentException($"Input length {input.Length} is smaller than expected size {inputSize}");

        var outputLayerSize = sizeX * sizeY * sizeof(uint);
        var outputSize = outputLayerSize * sizeZ;
        if (output.Length < outputSize)
            throw new ArgumentException($"Output length {output.Length} is smaller than expected size {outputSize}");

        return (inputLayerSize, outputLayerSize);
    }

    public static void ValidateBuffers(ReadOnlySpan<byte> input, int sizeX, int sizeY, int sizeZ, Span<byte> output, int blockSize)
    {
        var inputLayerSize = BCLayerSize(sizeX, sizeY, blockSize);
        var inputSize = inputLayerSize * sizeZ;
        if (input.Length < inputSize)
            throw new ArgumentException("Input buffer is too small", nameof(input));

        var outputLayerSize = sizeX * sizeY * sizeof(uint);
        var outputSize = outputLayerSize * sizeZ;
        if (output.Length < outputSize)
            throw new ArgumentException("Output buffer is too small", nameof(output));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    public static int BCLayerSize(int sizeX, int sizeY, int blockSize)
    {
        var blocksX = (sizeX + 3) >> 2;
        var blocksY = (sizeY + 3) >> 2;
        return blocksX * blocksY * blockSize;
    }

    // integer approximation, identical to the float implementation for all values
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static byte GetZNormal(byte x, byte y)
    {
        var zval = 4 * (y * (255 - y) + x * (255 - x)) - 65025;
        if (zval <= 0) return 128;
        int sqrt = (int) Math.Sqrt(zval * 16130 + 9999);
        return (byte) ((((sqrt << 8) + sqrt) >> 16) + 128);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    public static uint RestoreBlueChannel(uint rg)
    {
        uint a = Bmi2.IsSupported ? Bmi2.ParallelBitDeposit(rg, 0x00FF00FF) : ((rg << 8) | rg) & 0x00FF00FF;
        ulong p = (ulong)a * (a ^ 0x00FF00FF);
        var sum = (int)(p & 0xFFFF) + (int)(p >> 32);
        var zval = sum * 4 - 65025;
        zval &= ~(zval >> 31);
        int sqrt = (int) MathF.Sqrt(zval * 16130 + 9999);
        return rg |(uint) ((((sqrt << 8) + sqrt) >> 16) + 128) << 16;
    }

    // do not switch to const, cause it changes size of the IL and inlining which leads to significantly worse performance
    static readonly ulong _depMask = 0x0003E0001F8000F8UL;
    static readonly ulong _extMask = 0x00001F00007E0007UL;
    static readonly ulong _andMask = 0x0003FC001FE000FFUL;
    static readonly ulong _extractMask = 0x1FE000FF0007F800;

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void ReadColorsBC1bmi(ulong data, Span<uint> op)
    {
        // idk why, but generated assembly refuses to reuse masks in registers
        var bgr0 = Bmi2.X64.ParallelBitDeposit(data, _depMask)| Bmi2.X64.ParallelBitDeposit(data >> 2, _extMask);
        var bgr1 = Bmi2.X64.ParallelBitDeposit(data >> 16, _depMask) | Bmi2.X64.ParallelBitDeposit(data >> 18, _extMask);
        bgr0 = bgr0 & 0x1FE00000UL | bgr0 >> 42 | (bgr0 & 0xFF) << 42;
        bgr1 = bgr1 & 0x1FE00000UL | bgr1 >> 42 | (bgr1 & 0xFF) << 42;

        op[0] = (uint) Bmi2.X64.ParallelBitExtract(bgr0, _andMask) | 0xFF000000;
        op[1] = (uint) Bmi2.X64.ParallelBitExtract(bgr1, _andMask) | 0xFF000000;
        if ((ushort) data > (ushort) (data >> 16))
        {
            // (x * 683) >> 11 = x/3 for all values in range [0,765]
            op[2] = (uint) Bmi2.X64.ParallelBitExtract((2 * bgr0 + bgr1) * 683, _extractMask) | 0xFF000000;
            op[3] = (uint) Bmi2.X64.ParallelBitExtract((2 * bgr1 + bgr0) * 683, _extractMask) | 0xFF000000;
        }
        else
        {
            op[2] = (uint) Bmi2.X64.ParallelBitExtract((bgr0 + bgr1) >> 1, _andMask) | 0xFF000000;
            op[3] = 0;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    public static void ReadColorsBC1(ulong data, Span<uint> op)
    {
        if (Bmi2.X64.IsSupported)
        {
            ReadColorsBC1bmi(data, op);
        }
        else
        {
            ReadColorsBC1Fallback(data, op);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void ReadColorsBC1Fallback(ulong data, Span<uint> op)
    {
        var c0 = (uint)data & 0xFFFF;
        uint rb = c0 & 0xF81F;
        rb = rb << 3 | rb >> 2;
        uint r0 = rb >> 11;
        uint b0 = rb & 0xFF;
        var g = (uint)data & 0x07E007E0;
        g = g << 5 | g >> 1;
        uint g0 = g & 0xFF00;

        var c1 = (uint)data >> 16;
        rb = c1 & 0xF81F;
        rb = (rb << 3) | (rb >> 2);
        uint r1 = rb >> 11;
        uint b1 = rb & 0xFF;
        uint g1 = (g >> 16) & 0xFF00;

        op = op[..4];
        op[0] = 0xFF000000 | (b0 << 16) | g0 | r0;
        op[1] = 0xFF000000 | (b1 << 16) | g1 | r1;

        if (c0 > c1)
        {
            // (x * 683) >> 11 = x/3 for all values in range [0,765]
            op[2] = 0xFF000000 | ((2 * r0 + r1) * 683) >> 11 | (((2 * g0 + g1) * 683) >> 19) << 8 | (((2 * b0 + b1) * 683) >> 11) << 16;
            op[3] = 0xFF000000 | ((r0 + 2 * r1) * 683) >> 11 | (((g0 + 2 * g1) * 683) >> 19) << 8 | (((b0 + 2 * b1) * 683) >> 11) << 16;
        }
        else
        {
            var b2 = (b0 + b1) >> 1;
            var g2 = (g0 + g1) >> 9;
            var r2 = (r0 + r1) >> 1;
            op[2] = 0xFF000000 | r2 | g2 << 8 | b2 << 16;
            op[3] = 0;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void ReadColorsBC3bmi(ulong data, Span<uint> op)
    {
        // idk why, but generated assembly refuses to reuse masks in registers
        var bgr0 = Bmi2.X64.ParallelBitDeposit(data, _depMask)| Bmi2.X64.ParallelBitDeposit(data >> 2, _extMask);
        var bgr1 = Bmi2.X64.ParallelBitDeposit(data >> 16, _depMask) | Bmi2.X64.ParallelBitDeposit(data >> 18, _extMask);
        // swap r and b
        bgr0 = bgr0 & 0x1FE00000UL | bgr0 >> 42 | (bgr0 & 0xFF) << 42;
        bgr1 = bgr1 & 0x1FE00000UL | bgr1 >> 42 | (bgr1 & 0xFF) << 42;

        // (x * 683) >> 11 = x/3 for all values in range [0,765]
        op[3] = (uint) Bmi2.X64.ParallelBitExtract((2 * bgr1 + bgr0) * 683, _extractMask);
        op[2] = (uint) Bmi2.X64.ParallelBitExtract((2 * bgr0 + bgr1) * 683, _extractMask);
        op[1] = (uint) Bmi2.X64.ParallelBitExtract(bgr1, _andMask);
        op[0] = (uint) Bmi2.X64.ParallelBitExtract(bgr0, _andMask);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    public static void ReadColorsBC3(ulong data, Span<uint> op)
    {
        if (Bmi2.X64.IsSupported)
        {
            ReadColorsBC3bmi(data, op);
        }
        else
        {
            ReadColorsBC3Fallback(data, op);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void ReadColorsBC3Fallback(ulong data, Span<uint> op)
    {
        ref uint dst = ref MemoryMarshal.GetReference(op);
        var g = (uint)data & 0x07E007E0;
        uint rb = (uint)data & 0xF81F;
        uint rb1 = ((uint)data >> 16) & 0xF81F;
        g = g << 5 | g >> 1;
        rb = rb << 3 | rb >> 2;
        rb1 = rb1 << 3 | rb1 >> 2;
        uint r0 = rb >> 11;
        uint b0 = rb & 0xFF;
        uint g0 = g & 0xFF00;
        dst = r0 | g0 | (b0 << 16);

        uint r1 = rb1 >> 11;
        uint b1 = rb1 & 0xFF;
        uint g1 = (g >> 16) & 0xFF00;
        Unsafe.Add(ref dst, 1) = r1 | g1 | (b1 << 16);
        Unsafe.Add(ref dst, 2) = ((2 * r0 + r1) * 683) >> 11 | (((2 * g0 + g1) * 683) >> 19) << 8 | (((2 * b0 + b1) * 683) >> 11) << 16;
        Unsafe.Add(ref dst, 3) = ((r0 + 2 * r1) * 683) >> 11 | (((g0 + 2 * g1) * 683) >> 19) << 8 | (((b0 + 2 * b1) * 683) >> 11) << 16;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void DecodeBC3Alpha(ulong data, Span<uint> op)
    {
        var cl = data & 0xFFFF;
        var c0 = (uint) (data & 0xFF);
        var c1 = (uint) (cl >> 8);

        op = op[..8];
        op[0] = c0 << 24;
        op[1] = c1 << 24;
        if (c0 > c1)
        {
            // (x * 9365) >> 16 = x/7 in [0,1788]
            var diff = (c0 - c1) * 9365;
            var temp = (6 * c0 + c1 + 3) * 9365;
            op[2] = (temp >> 16) << 24; temp -= diff;
            op[3] = (temp >> 16) << 24; temp -= diff;
            op[4] = (temp >> 16) << 24; temp -= diff;
            op[5] = (temp >> 16) << 24; temp -= diff;
            op[6] = (temp >> 16) << 24; temp -= diff;
            op[7] = (temp >> 16) << 24;
        }
        else
        {
            // (x * 1639) >> 13 = x/5 in [0,1277]
            var diff = (c1 - c0) * 13112;
            var temp = (1 * c0 + 4 * c1 + 2) * 13112;
            op[7] = 0xFF000000;
            op[6] = 0x00;
            op[5] = (temp >> 16) << 24; temp -= diff;
            op[4] = (temp >> 16) << 24; temp -= diff;
            op[3] = (temp >> 16) << 24; temp -= diff;
            op[2] = (temp >> 16) << 24;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    public static ulong DecodeBCColors(ulong data)
    {
        var cl = data & 0xFFFF;
        var c0 = (uint) (data & 0xFF);
        var c1 = (uint) (cl >> 8);

        if (c0 > c1)
        {
            // (x * 9365) >> 16 = x/7 in [0,1788]
            var diff = (c0 - c1) * 9365;
            var temp = (6 * c0 + c1 + 3) * 9365;
            cl |= (ulong) (temp & 0xFF0000);
            temp -= diff;
            cl |= (ulong) (temp >> 16) << 24;
            temp -= diff;
            cl |= (ulong) (temp >> 16) << 32;
            temp -= diff;
            cl |= (ulong) (temp >> 16) << 40;
            temp -= diff;
            cl |= (ulong) (temp >> 16) << 48;
            temp -= diff;
            cl |= (ulong) (temp >> 16) << 56;
        }
        else
        {
            // (x * 1639) >> 13 = x/5 in [0,1277]
            var diff = (c1 - c0) * 1639;
            var temp = (4 * c0 + c1 + 2) * 1639;
            cl |= (ulong) (temp >> 13) << 16;
            temp += diff;
            cl |= (ulong) (temp >> 13) << 24;
            temp += diff;
            cl |= (ulong) (temp >> 13) << 32;
            temp += diff;
            cl |= (ulong) (temp >> 13) << 40;
            cl |= 0xFF00000000000000;
        }
        return cl;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static void DecodeBCBlock(ulong data, Span<byte> block)
    {
        var cl = DecodeBCColors(data);
        var bits2 = (int) (data >> 40);
        block[15] = (byte) (cl >> ((bits2 >> 18) & 56));
        block[14] = (byte) (cl >> ((bits2 >> 15) & 56));
        block[13] = (byte) (cl >> ((bits2 >> 12) & 56));
        block[12] = (byte) (cl >> ((bits2 >>  9) & 56));
        block[11] = (byte) (cl >> ((bits2 >>  6) & 56));
        block[10] = (byte) (cl >> ((bits2 >>  3) & 56));
        block[ 9] = (byte) (cl >> ((bits2 >>  0) & 56));
        block[ 8] = (byte) (cl >> ((bits2 <<  3) & 56));
        var bits1 = (int) (data >> 16);
        block[ 7] = (byte) (cl >> ((bits1 >> 18) & 56));
        block[ 6] = (byte) (cl >> ((bits1 >> 15) & 56));
        block[ 5] = (byte) (cl >> ((bits1 >> 12) & 56));
        block[ 4] = (byte) (cl >> ((bits1 >>  9) & 56));
        block[ 3] = (byte) (cl >> ((bits1 >>  6) & 56));
        block[ 2] = (byte) (cl >> ((bits1 >>  3) & 56));
        block[ 1] = (byte) (cl >> ((bits1 >>  0) & 56));
        block[ 0] = (byte) (cl >> ((bits1 <<  3) & 56));
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void DecodeBC4Block(ulong data, Span<uint> op)
    {
        var cl = data & 0xFFFF;
        var c0 = (uint) (data & 0xFF);
        var c1 = (uint) (cl >> 8);

        op = op[..8];
        op[0] = 0xFF000000 | c0;
        op[1] = 0xFF000000 | c1;
        if (c0 > c1)
        {
            // (x * 9365) >> 16 = x/7 in [0,1788]
            var diff = (c0 - c1) * 9365;
            var temp = (1 * c0 + 6 * c1 + 3) * 9365;
            op[7] = 0xFF000000 | (temp >> 16); temp += diff;
            op[6] = 0xFF000000 | (temp >> 16); temp += diff;
            op[5] = 0xFF000000 | (temp >> 16); temp += diff;
            op[4] = 0xFF000000 | (temp >> 16); temp += diff;
            op[3] = 0xFF000000 | (temp >> 16); temp += diff;
            op[2] = 0xFF000000 | (temp >> 16);
        }
        else
        {
            // (x * 1639 * 8) >> 16 = x/5 in [0,1277]
            var diff = (c1 - c0) * 13112;
            var temp = (1 * c0 + 4 * c1 + 2) * 13112;
            op[7] = 0xFF0000FF;
            op[6] = 0xFF000000;
            op[5] = 0xFF000000 | (temp >> 16); temp -= diff;
            op[4] = 0xFF000000 | (temp >> 16); temp -= diff;
            op[3] = 0xFF000000 | (temp >> 16); temp -= diff;
            op[2] = 0xFF000000 | (temp >> 16);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void DecodeBC5G(ulong data, Span<uint> op)
    {
        var cl = data & 0xFFFF;
        var c0 = (uint) (data & 0xFF);
        var c1 = (uint) (cl >> 8);

        op = op[..8];
        op[0] = c0 << 8;
        op[1] = c1 << 8;
        if (c0 > c1)
        {
            // (x * 9365) >> 16 = x/7 in [0,1788]
            var diff = (c0 - c1) * 9365;
            var temp = (6 * c0 + c1 + 3) * 9365;
            op[2] = (temp >> 16) << 8; temp -= diff;
            op[3] = (temp >> 16) << 8; temp -= diff;
            op[4] = (temp >> 16) << 8; temp -= diff;
            op[5] = (temp >> 16) << 8; temp -= diff;
            op[6] = (temp >> 16) << 8; temp -= diff;
            op[7] = (temp >> 16) << 8;
        }
        else
        {
            // (x * 1639) >> 13 = x/5 in [0,1277]
            var diff = (c1 - c0) * 13112;
            var temp = (c0 + 4 * c1 + 2) * 13112;
            op[7] = 0xFF00;
            op[6] = 0x00;
            op[5] = (temp >> 16) << 8; temp -= diff;
            op[4] = (temp >> 16) << 8; temp -= diff;
            op[3] = (temp >> 16) << 8; temp -= diff;
            op[2] = (temp >> 16) << 8;
        }
    }
}
