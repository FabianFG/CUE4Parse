using ZstdSharp;

namespace CUE4Parse.Compression;

public static class ZstdHelper
{
    public const int DefaultCompressionLevel = 6;
    private const long MaxRetainedBufferBytes = 64L * 1024 * 1024;
    private static readonly object PoolLock = new();
    private static readonly List<CompressorLease> Pool = [];
    private static readonly int PoolLimit = Math.Clamp(Environment.ProcessorCount / 2, 2, 8);
    private static long _retainedBufferBytes;

    private sealed class CompressorLease(int level)
    {
        public readonly int Level = level;
        public readonly Compressor Compressor = new(level);
        public byte[] Buffer = [];
    }

    public delegate void CompressedCallback(ReadOnlySpan<byte> compressed);

    public static void Compress(ReadOnlySpan<byte> source, CompressedCallback writeCompressed)
    {
        Compress(source, DefaultCompressionLevel, writeCompressed);
    }

    public static void Compress(ReadOnlySpan<byte> source, int level, CompressedCallback writeCompressed)
    {
        var bound = Compressor.GetCompressBound(source.Length);
        var lease = RentCompressor(level, bound);
        var returned = false;
        try
        {
            if (lease.Buffer.Length < bound)
                lease.Buffer = new byte[bound];
            if (!lease.Compressor.TryWrap(source, lease.Buffer.AsSpan(0, bound), out var written))
                throw new InvalidOperationException("ZSTD compression failed");

            writeCompressed(lease.Buffer.AsSpan(0, written));
            returned = true;
        }
        finally
        {
            if (returned)
                ReturnCompressor(lease);
            else
            {
                lease.Compressor.Dispose();
                lease.Buffer = [];
            }
        }
    }

    private static CompressorLease RentCompressor(int level, int bufferLength)
    {
        lock (PoolLock)
        {
            var candidate = -1;
            for (var i = Pool.Count - 1; i >= 0; i--)
            {
                if (Pool[i].Level != level) continue;
                if (candidate < 0) candidate = i;
                if (Pool[i].Buffer.Length >= bufferLength)
                {
                    candidate = i;
                    break;
                }
            }
            if (candidate >= 0)
            {
                var lease = Pool[candidate];
                Pool.RemoveAt(candidate);
                _retainedBufferBytes -= lease.Buffer.Length;
                return lease;
            }
        }
        return new CompressorLease(level);
    }

    private static void ReturnCompressor(CompressorLease lease)
    {
        lock (PoolLock)
        {
            if (Pool.Count < PoolLimit)
            {
                if (_retainedBufferBytes + lease.Buffer.Length <= MaxRetainedBufferBytes)
                {
                    _retainedBufferBytes += lease.Buffer.Length;
                    Pool.Add(lease);
                    return;
                }
                lease.Buffer = [];
                Pool.Add(lease);
                return;
            }
        }
        lease.Compressor.Dispose();
        lease.Buffer = [];
    }
}
