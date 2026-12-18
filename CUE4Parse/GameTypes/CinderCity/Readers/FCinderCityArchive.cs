using CUE4Parse.UE4.Crypto;
using CUE4Parse.UE4.Readers;
using Org.BouncyCastle.Crypto.Digests;

namespace CUE4Parse.GameTypes.CinderCity.Readers;

public sealed class FCinderCityArchive : FArchive
{
    public const int HeaderSize = 48;
    public static ReadOnlySpan<byte> Magic => "CFZXC201"u8;
    private static ReadOnlySpan<byte> Password => "e4ef6426d041bcc87f0087101c33b10b107c044301510c69fd76f6a7c00b1cde"u8;

    private readonly FArchive _inner;
    private readonly ChaChaEngine _cipher;

    private FCinderCityArchive(FArchive Ar, ChaChaEngine cipher) : base(Ar.Versions)
    {
        _inner = Ar;
        _cipher = cipher;
    }

    public FCinderCityArchive(FArchive Ar, ReadOnlySpan<byte> header) : base(Ar.Versions)
    {
        _inner = Ar;
        Span<byte> key = stackalloc byte[32];
        var hash = new Blake2bDigest(256);
        hash.BlockUpdate(Password);
        hash.BlockUpdate(header[Magic.Length..24]); // Salt
        hash.DoFinal(key);
        _cipher = new ChaChaEngine(key, header[24..]);
    }

    public override string Name => _inner.Name;
    public override bool CanSeek => _inner.CanSeek;
    public override long Length => _inner.Length - HeaderSize;
    public override long Position { get; set; }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        var read = ReadAt(Position, buffer);
        Position += read;
        return read;
    }

    public override int ReadAt(long position, byte[] buffer, int offset, int count) => ReadAt(position, buffer.AsSpan(offset, count));

    public override int ReadAt(long position, Span<byte> buffer)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(position);
        if (position >= Length)
            return 0;

        var read = _inner.ReadAt(position + HeaderSize, buffer);
        _cipher.ProcessBytes(buffer[..read], position);
        return read;
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        var position = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => Position + offset,
            SeekOrigin.End => Length + offset,
            _ => throw new ArgumentOutOfRangeException(nameof(origin))
        };

        if (position < 0)
            throw new IOException("Attempted to seek before the start of the archive");

        return Position = position;
    }

    public override object Clone() => new FCinderCityArchive((FArchive) _inner.Clone(), _cipher) { Position = Position };

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _inner.Dispose();

        base.Dispose(disposing);
    }
}
