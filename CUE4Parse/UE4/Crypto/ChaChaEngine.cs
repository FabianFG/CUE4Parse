using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using CUE4Parse.Utils;

namespace CUE4Parse.UE4.Crypto;

public sealed class ChaChaEngine
{
    private const int BlockSize = 64;
    private const int Rounds = 20;
    private static ReadOnlySpan<uint> Sigma => [0x61707865, 0x3320646E, 0x79622D32, 0x6B206574];
    private readonly uint[] _state = new uint[16];

    public ChaChaEngine(ReadOnlySpan<byte> key, ReadOnlySpan<byte> nonce)
    {
        if (key.Length != 32)
            throw new ArgumentException("Expected a 32-byte key", nameof(key));
        if (nonce.Length is not (8 or 12 or 24))
            throw new ArgumentException("Expected an 8, 12 or 24-byte nonce", nameof(nonce));

        Sigma.CopyTo(_state);
        for (var i = 0; i < 8; i++)
        {
            _state[4 + i] = BinaryPrimitives.ReadUInt32LittleEndian(key[(i * 4)..]);
        }

        if (nonce.Length == 24)
        {
            // XChaCha20 uses HChaCha20 on the first 16 nonce bytes to derive the subkey
            Span<uint> working = stackalloc uint[16];
            _state.CopyTo(working);
            for (var i = 0; i < 4; i++)
            {
                working[12 + i] = BinaryPrimitives.ReadUInt32LittleEndian(nonce[(i * 4)..]);
            }

            Permute(working, Rounds);
            working[..4].CopyTo(_state.AsSpan(4));
            working[12..].CopyTo(_state.AsSpan(8));
            nonce = nonce[16..];
        }

        if (nonce.Length == 12)
        {
            _state[13] = BinaryPrimitives.ReadUInt32LittleEndian(nonce);
            _state[14] = BinaryPrimitives.ReadUInt32LittleEndian(nonce[4..]);
            _state[15] = BinaryPrimitives.ReadUInt32LittleEndian(nonce[8..]);
        }
        else
        {
            _state[14] = BinaryPrimitives.ReadUInt32LittleEndian(nonce);
            _state[15] = BinaryPrimitives.ReadUInt32LittleEndian(nonce[4..]);
        }
    }

    public void ProcessBytes(Span<byte> data, long offset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        Span<uint> state = stackalloc uint[16];
        _state.CopyTo(state);
        var counter = offset / BlockSize;
        state[12] = (uint) counter;
        state[13] = (uint) (counter >> 32);
        ProcessBytes(data, state, Rounds, (int) (offset % BlockSize));
    }

    internal static void ProcessBytes(Span<byte> data, Span<uint> state, int rounds, int skip = 0)
    {
        Span<uint> working = stackalloc uint[16];
        Span<byte> block = stackalloc byte[BlockSize];
        while (!data.IsEmpty)
        {
            state.CopyTo(working);
            Permute(working, rounds);
            for (var i = 0; i < working.Length; i++)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(block[(i * 4)..], working[i] + state[i]);
            }

            var length = Math.Min(BlockSize - skip, data.Length);
            TensorUtils.Xor(data[..length], block.Slice(skip, length));
            data = data[length..];
            skip = 0;

            if (++state[12] == 0)
                state[13]++;
        }
    }

    private static void Permute(Span<uint> working, int rounds)
    {
        var rows = MemoryMarshal.Cast<uint, Vector128<uint>>(working);
        var a = rows[0];
        var b = rows[1];
        var c = rows[2];
        var d = rows[3];
        for (var i = 0; i < rounds; i += 2)
        {
            // Process four columns together, then align the diagonals as columns
            QuarterRound(ref a, ref b, ref c, ref d);
            b = Vector128.Shuffle(b, Vector128.Create(1u, 2u, 3u, 0u));
            c = Vector128.Shuffle(c, Vector128.Create(2u, 3u, 0u, 1u));
            d = Vector128.Shuffle(d, Vector128.Create(3u, 0u, 1u, 2u));

            QuarterRound(ref a, ref b, ref c, ref d);
            b = Vector128.Shuffle(b, Vector128.Create(3u, 0u, 1u, 2u));
            c = Vector128.Shuffle(c, Vector128.Create(2u, 3u, 0u, 1u));
            d = Vector128.Shuffle(d, Vector128.Create(1u, 2u, 3u, 0u));
        }

        rows[0] = a;
        rows[1] = b;
        rows[2] = c;
        rows[3] = d;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void QuarterRound(ref Vector128<uint> a, ref Vector128<uint> b, ref Vector128<uint> c, ref Vector128<uint> d)
    {
        a += b;
        d = RotateLeft(d ^ a, 16);
        c += d;
        b = RotateLeft(b ^ c, 12);
        a += b;
        d = RotateLeft(d ^ a, 8);
        c += d;
        b = RotateLeft(b ^ c, 7);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<uint> RotateLeft(Vector128<uint> value, int bits) => (value << bits) | (value >> (32 - bits));
}
