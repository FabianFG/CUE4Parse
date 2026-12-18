using System.Buffers.Binary;
using CUE4Parse.UE4.Crypto;

namespace CUE4Parse.GameTypes.ProSpi.Encryption.Aes;

public static partial class ProSpiEncryption
{
    private const int ChaChaBlockSize = 64;

    private static void ProSpiChaCha(Span<byte> payload, ReadOnlySpan<byte> trailer, CipherSpecs spec)
    {
        Span<uint> state = stackalloc uint[16];
        BuildChaChaState(state, trailer, spec);
        ChaChaEngine.ProcessBytes(payload, state, spec.Rounds);
    }

    private static void BuildChaChaState(Span<uint> state, ReadOnlySpan<byte> trailer, CipherSpecs spec)
    {
        state[0] = 0x61707865;
        state[1] = 0x3120646E;
        state[2] = 0x79622D36;
        state[3] = 0x6B206574;

        var firstHalfOffset = spec.KeyLayout switch
        {
            KeyLayout.Swap16 or KeyLayout.Second16Repeated => 16,
            _ => 0
        };
        var secondHalfOffset = spec.KeyLayout switch
        {
            KeyLayout.First16Repeated => 0,
            KeyLayout.Second16Repeated => 16,
            KeyLayout.Swap16 => 0,
            _ => 16
        };

        for (var i = 0; i < 4; i++)
            state[4 + i] = BinaryPrimitives.ReadUInt32LittleEndian(_aesKey.AsSpan(firstHalfOffset + i * sizeof(uint), sizeof(uint)));
        for (var i = 0; i < 4; i++)
            state[8 + i] = BinaryPrimitives.ReadUInt32LittleEndian(_aesKey.AsSpan(secondHalfOffset + i * sizeof(uint), sizeof(uint)));

        state[12] = 0;
        state[13] = 0;
        var trailerWordOffset = spec.NonceOffset / sizeof(uint);
        switch (spec.NonceLayout)
        {
            case NonceLayout.Nonce96:
                state[13] = ReadTrailerWord(trailer, trailerWordOffset);
                state[14] = ReadTrailerWord(trailer, trailerWordOffset + 1);
                state[15] = ReadTrailerWord(trailer, trailerWordOffset + 2);
                break;
            case NonceLayout.Nonce64WithFirstWord:
                state[13] = ReadTrailerWord(trailer, trailerWordOffset);
                state[14] = ReadTrailerWord(trailer, trailerWordOffset + 1);
                state[15] = ReadTrailerWord(trailer, 0);
                break;
            default:
                state[14] = ReadTrailerWord(trailer, trailerWordOffset);
                state[15] = ReadTrailerWord(trailer, trailerWordOffset + 1);
                break;
        }
    }
}
