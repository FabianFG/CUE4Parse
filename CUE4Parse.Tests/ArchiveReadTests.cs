using CUE4Parse.UE4.Readers;

namespace CUE4Parse.Tests;

public class ArchiveReadTests
{
    private sealed class ShortReadStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override int Read(byte[] buffer, int offset, int count) => base.Read(buffer, offset, Math.Min(count, 1));
    }

    [Fact]
    public void ReadsAndPeekHandleShortReads()
    {
        using var Ar = new FStreamArchive("short", new ShortReadStream([0, 1, 2, 3, 4, 5]));
        Ar.Position = 1;

        Assert.Equal(BitConverter.ToInt32([1, 2, 3, 4]), Ar.Peek<int>());
        Assert.Equal(1, Ar.Position);
        Assert.Equal([1, 2, 3], Ar.ReadBytes(3));
        Assert.Equal([4, 5], Ar.ReadSpan(2).ToArray());
        Assert.Equal(Ar.Length, Ar.Position);
    }

    [Fact]
    public void TruncatedPeekRestoresPosition()
    {
        using var Ar = new FStreamArchive("truncated", new ShortReadStream([0, 1]));
        Ar.Position = 1;

        Assert.Throws<EndOfStreamException>(() => Ar.Peek<int>());
        Assert.Equal(1, Ar.Position);
    }

    [Fact]
    public void EmptyArrayAtEndOfFileDoesNotAdvanceTheArchive()
    {
        using var Ar = new FRandomAccessFileStreamArchive(typeof(ArchiveReadTests).Assembly.Location);
        Ar.Position = Ar.Length;

        Assert.Empty(Ar.ReadArray<int>(0));
        Assert.Equal(Ar.Length, Ar.Position);
    }
}
