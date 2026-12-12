using System.Collections;
using CUE4Parse.UE4.Readers;
using CUE4Parse.GameTypes.MisaOnline;
using CUE4Parse.Utils;

namespace CUE4Parse.UE4.Assets.Objects.Unversioned;

public class FUnversionedHeader
{
    private static readonly BitArray EmptyBitArray = new BitArray(0);

    public IReadOnlyList<FFragment> Fragments;
    public BitArray ZeroMask;
    public readonly bool HasNonZeroValues;
    public bool HasValues => HasNonZeroValues | ZeroMask.Length > 0;

    public FUnversionedHeader(FArchive Ar) : this(Ar, 0) { }

    internal FUnversionedHeader(FArchive Ar, ulong misaSeed)
    {
        var fragments = new List<FFragment>();

        FFragment fragment;
        var zeroMaskNum = 0;
        uint unmaskedNum = 0;
        ushort firstFragmentWord = 0;

        do
        {
            var packed = Ar.Read<ushort>();
            if (misaSeed != 0)
                packed = MisaOnlineUnversionedHeaderCipher.DecodeFragment(packed, misaSeed, fragments.Count);
            if (fragments.Count == 0)
                firstFragmentWord = packed;
            fragment = new FFragment(packed);
            fragments.Add(fragment);

            if (fragment.HasAnyZeroes)
                zeroMaskNum += fragment.ValueNum;
            else
                unmaskedNum += fragment.ValueNum;
        } while (!fragment.IsLast);

        if (zeroMaskNum > 0)
        {
            LoadZeroMaskData(Ar, zeroMaskNum, out ZeroMask, misaSeed, firstFragmentWord);
            HasNonZeroValues = unmaskedNum > 0 || ZeroMask.Contains(false);
        }
        else
        {
            ZeroMask = EmptyBitArray;
            HasNonZeroValues = unmaskedNum > 0;
        }
        Fragments = fragments;
    }

    private static void LoadZeroMaskData(FArchive reader, int numBits, out BitArray data, ulong misaSeed, ushort firstFragmentWord)
    {
        if (misaSeed == 0)
        {
            data = numBits switch
            {
                <= 8 => new BitArray(reader.ReadBytes(1)),
                <= 16 => new BitArray(reader.ReadBytes(2)),
                _ => new BitArray(reader.ReadArray<int>(numBits.DivideAndRoundUp(32)))
            };
        }
        else if (numBits <= 8)
        {
            var mask = (byte) MisaOnlineUnversionedHeaderCipher.ZeroMask(misaSeed, firstFragmentWord, 0);
            data = new BitArray([(byte) (reader.Read<byte>() ^ mask)]);
        }
        else if (numBits <= 16)
        {
            var mask = (ushort) MisaOnlineUnversionedHeaderCipher.ZeroMask(misaSeed, firstFragmentWord, 0);
            var plain = (ushort) (reader.Read<ushort>() ^ mask);
            data = new BitArray(BitConverter.GetBytes(plain));
        }
        else
        {
            var words = reader.ReadArray<int>(numBits.DivideAndRoundUp(32));
            for (var i = 0; i < words.Length; i++)
                words[i] ^= (int) MisaOnlineUnversionedHeaderCipher.ZeroMask(misaSeed, firstFragmentWord, i);
            data = new BitArray(words);
        }

        data.Length = numBits;
    }
}
