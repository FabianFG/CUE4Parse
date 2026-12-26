using System.Runtime.InteropServices;
using System.Text;
using CUE4Parse.GameTypes.Krafton;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Readers;
using CUE4Parse.UE4.Versions;

namespace CUE4Parse.UE4.Objects.UObject
{
    public readonly struct FNameEntrySerialized
    {
        public readonly string? Name;

#if NAME_HASHES
        public readonly ushort NonCasePreservingHash;
        public readonly ushort CasePreservingHash;
#endif
        public FNameEntrySerialized(FArchive Ar)
        {
            var bHasNameHashes = Ar.Ver >= EUnrealEngineObjectUE4Version.NAME_HASHES_SERIALIZED || Ar.Game is GAME_GearsOfWar4 or GAME_DaysGone;

            if (Ar.Ver >= EUnrealEngineObjectUE3Version.Release64)
            {
                Name = Ar.ReadFString().Trim();
                if (Ar.Game == GAME_AvaGlobal) Ar.Position += (Name.Length ^ 7) & 0xF;
            }
            else
            {
                // todo: add ReadAnsi
            }

            if (Name is not null)
            {
                Name = Ar.Game switch
                {
                    GAME_PlayerUnknownsBattlegrounds => PUBGNames.Restore(Name),
                    GAME_PUBGNewState => PUBGNewStateNames.Restore(Name),
                    _ => Name
                };
            }

            if (Ar.Game < GAME_UE4_0)
            {
                _ = (Ar.Ver >= EUnrealEngineObjectUE3Version.Use64BitFlag)
                    ? (EObjectFlags)Ar.Read<long>()
                    : Ar.Read<EObjectFlags>(); // flags
            }
            if (bHasNameHashes)
            {
#if NAME_HASHES
                NonCasePreservingHash = Ar.Read<ushort>();
                CasePreservingHash = Ar.Read<ushort>();
#else
                Ar.Position += 4;
#endif
            }
        }

        public FNameEntrySerialized(string? name)
        {
            Name = name;
        }

        public override string ToString() => Name ?? "None";

        public static FNameEntrySerialized[] LoadNameBatch(FArchive nameAr, int nameCount)
        {
            var result = new FNameEntrySerialized[nameCount];
            for (int i = 0; i < nameCount; i++)
            {
                result[i] = LoadNameHeader(nameAr);
            }

            return result;
        }

        public static FNameEntrySerialized[] LoadNameBatch(FArchive Ar)
        {
            var num = Ar.Read<int>();
            if (num == 0) return [];

            var numStringBytes = Ar.Read<uint>();
            Ar.Position += sizeof(ulong); // var hashVersion = Ar.Read<ulong>();
            Ar.Position += num * sizeof(ulong); // var hashes = Ar.ReadArray<ulong>(num);

            var headers = MemoryMarshal.Cast<byte, FSerializedNameHeader>(Ar.ReadSpan(num * FSerializedNameHeader.Size));
            var entries = new FNameEntrySerialized[num];

            if (numStringBytes <= 64 * 1024 && GetUtf8BatchSize(headers) == numStringBytes)
            {
                var strings = Ar.ReadSpan((int) numStringBytes);
                for (var i = 0; i < num; i++)
                {
                    var length = (int) headers[i].Length;
                    entries[i] = new FNameEntrySerialized(Encoding.UTF8.GetString(strings[..length]));
                    strings = strings[length..];
                }

                return entries;
            }

            for (var i = 0; i < num; i++)
            {
                var header = headers[i];
                var length = (int) header.Length;
                var s = header.IsUtf16 ? new string(Ar.ReadArray<char>(length)) : Ar.ReadFUtf8String(length);
                entries[i] = new FNameEntrySerialized(s);
            }

            return entries;
        }

        private static long GetUtf8BatchSize(ReadOnlySpan<FSerializedNameHeader> headers)
        {
            long size = 0;
            foreach (var header in headers)
            {
                if (header.IsUtf16)
                    return -1;

                size += header.Length;
            }

            return size;
        }

        private static FNameEntrySerialized LoadNameHeader(FArchive Ar)
        {
            var header = Ar.Read<FSerializedNameHeader>();

            var length = (int) header.Length;
            if (header.IsUtf16)
            {
                if (Ar.Position % 2 == 1) Ar.Position++;
                unsafe
                {
                    var utf16Length = length * 2;
                    var nameData = stackalloc byte[utf16Length];
                    Ar.Serialize(nameData, utf16Length);
                    return new FNameEntrySerialized(new string((char*) nameData, 0, length));
                }
            }

            unsafe
            {
                var nameData = stackalloc byte[length];
                Ar.Serialize(nameData, length);
                return new FNameEntrySerialized(new string((sbyte*) nameData, 0, length));
            }
        }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = Size)]
    public readonly struct FSerializedNameHeader : IEquatable<FSerializedNameHeader>
    {
        public const int Size = 2;

        private readonly byte _data0;
        private readonly byte _data1;

        public bool IsUtf16 => (_data0 & 0x80u) != 0;
        public uint Length => ((_data0 & 0x7Fu) << 8) + _data1;

        public bool Equals(FSerializedNameHeader other)
        {
            return _data0 == other._data0 && _data1 == other._data1;
        }

        public override bool Equals(object? obj)
        {
            return obj is FSerializedNameHeader other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(_data0, _data1);
        }

        public static bool operator ==(FSerializedNameHeader left, FSerializedNameHeader right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(FSerializedNameHeader left, FSerializedNameHeader right)
        {
            return !left.Equals(right);
        }
    }
}
