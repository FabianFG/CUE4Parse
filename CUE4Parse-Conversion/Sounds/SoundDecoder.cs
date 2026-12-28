using CUE4Parse_Conversion.Sounds.ADPCM;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Assets.Exports.Sound;
using CUE4Parse.UE4.Assets.Exports.Sound.Node;
using CUE4Parse.UE4.Assets.Exports.Wwise;
using CUE4Parse.UE4.Exceptions;
using CUE4Parse.UE4.Readers;
using CUE4Parse.Utils;

namespace CUE4Parse_Conversion.Sounds;

public static class SoundDecoder
{
    public static void Decode(this UObject export, bool shouldDecompress, out string audioFormat, out byte[]? data)
    {
        switch (export)
        {
            case UAkMediaAssetData mediaAsset: mediaAsset.Decode(shouldDecompress, out audioFormat, out data); break;
            case USoundNodeWave nodeWave: nodeWave.Decode(shouldDecompress, out audioFormat, out data); break;
            case USoundWave soundWave: soundWave.Decode(shouldDecompress, out audioFormat, out data); break;
            default:
                audioFormat = string.Empty;
                data = null;
                break;
        }
    }

    public static void Decode(this USoundNodeWave nodeWave, bool shouldDecompress, out string audioFormat, out byte[]? data)
    {
        // sometimes some platforms can be null so search for non-null
        byte[]? input = new[]
            {
                nodeWave.RawSound,
                nodeWave.PCSound,
                nodeWave.XboxSound,
                nodeWave.WIIUSound,
                nodeWave.PS3Sound,
                nodeWave.IPhoneSound,
                nodeWave.FlashSound
            }
            .FirstOrDefault(s => s?.Data != null && s.Header.ElementCount > 4)?.Data;

        if (input == null)
        {
            audioFormat = string.Empty;
            data = null;
            return;
        }

        var magic = (EChunkIdentifier) BitConverter.ToUInt32(input);
        audioFormat = "OGG";
        if (magic == EChunkIdentifier.RIFF)
        {
            audioFormat = "WEM";
        }
        data = Decompress(shouldDecompress, ref audioFormat, input);
    }

    public static void Decode(this USoundWave soundWave, bool shouldDecompress, out string audioFormat, out byte[]? data)
    {
        audioFormat = string.Empty;
        byte[]? input = null;

        if (!soundWave.bStreaming)
        {
            if (soundWave.CompressedFormatData != null)
            {
                var compressedData = soundWave.CompressedFormatData.Formats.First();
                audioFormat = compressedData.Key.Text.SubstringBefore('_');
                input = compressedData.Value.Data;
            }

            if (soundWave.RawData?.Data != null)
            {
                audioFormat = "WEM";
                input = soundWave.RawData.Data;
            }
        }
        else if (soundWave.RunningPlatformData?.Chunks != null)
        {
            var offset = 0;
            var ret = new byte[soundWave.RunningPlatformData.Chunks.Sum(x => x.AudioDataSize)];
            for (var i = 0; i < soundWave.RunningPlatformData.NumChunks; i++)
            {
                var chunk = soundWave.RunningPlatformData.Chunks[i];
                Buffer.BlockCopy(chunk.BulkData.Data ?? throw new ParserException("Missing audio chunk"), 0, ret, offset, chunk.AudioDataSize);
                offset += chunk.AudioDataSize;
            }

            audioFormat = soundWave.RunningPlatformData.AudioFormat.Text;
            input = ret;
        }

        data = Decompress(shouldDecompress, ref audioFormat, input);
    }

    public static void Decode(this UAkMediaAssetData media, bool shouldDecompress, out string audioFormat, out byte[]? data)
    {
        var offset = 0;
        audioFormat = "WEM";

        var input = new byte[media.DataChunks.Where(x => !x.IsPrefetch).Sum(x => x.Data.Data?.Length ?? throw new ParserException("Missing media chunk"))];
        foreach (var dataChunk in media.DataChunks)
        {
            if (dataChunk.IsPrefetch) continue;
            var bytes = dataChunk.Data.Data ?? throw new ParserException("Missing media chunk");
            Buffer.BlockCopy(bytes, 0, input, offset, bytes.Length);
            offset += bytes.Length;
        }

        data = Decompress(shouldDecompress, ref audioFormat, input);
    }

    public static byte[]? Decompress(bool shouldDecompress, ref string audioFormat, byte[]? input)
    {
        if (input == null)
            return null;

        if (!shouldDecompress)
            return input;

        switch (audioFormat.ToUpperInvariant())
        {
            case "PCM":
            case "ADPCM":
            {
                using var archive = new FByteArchive(nameof(SoundDecoder), input);

                switch (ADPCMDecoder.GetAudioFormat(archive))
                {
                    case EAudioFormat.WAVE_FORMAT_PCM:
                        audioFormat = "WAV";
                        return input;

                    case EAudioFormat.WAVE_FORMAT_ADPCM:
                        return input;

                    default:
                        return null;
                }
            }

            case "BINKA":
            case "RADA":
            case "OPUS":
            case "WEM":
            case "AT9":
                return input;

            default:
                if (audioFormat.Contains("OGG", StringComparison.OrdinalIgnoreCase))
                {
                    audioFormat = "OGG";
                    return input;
                }

                return null;
        }
    }
}
