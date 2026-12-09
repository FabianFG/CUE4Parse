using System.Buffers;
using System.Buffers.Binary;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using CUE4Parse.Compression;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Assets.Exports.Texture;
using CUE4Parse.UE4.Exceptions;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Objects.UObject;
using CUE4Parse.UE4.Versions;
using OffiUtils;
using static CUE4Parse.Compression.Compression;
using static CUE4Parse.UE4.Objects.Core.Misc.ECompressionFlags;
using static CUE4Parse.UE4.Objects.UObject.FPackageFileSummary;

namespace CUE4Parse.UE4.Readers
{
    public abstract class FArchive : RandomAccessStream, ICloneable
    {
        public VersionContainer Versions;
        public EGame Game
        {
            get => Versions.Game;
            set => Versions.Game = value;
        }
        public FPackageFileVersion Ver
        {
            get => Versions.Ver;
            set => Versions.Ver = value;
        }
        public int LicenseeVer
        {
            get => (int) Versions.LicenseeVer;
            set => Versions.LicenseeVer = (EUnrealEngineObjectLicenseeUEVersion) value;
        }
        public ETexturePlatform Platform
        {
            get => Versions.Platform;
            set => Versions.Platform = value;
        }
        public abstract string Name { get; }

        public bool SupportPartialReads => Game switch
        {
            GAME_GameForPeace or GAME_Rennsport or GAME_DragonQuestXI => false,
            _ => true,
        };

        public override int ReadAt(long position, byte[] buffer, int offset, int count)
        {
            Position = position;
            CheckReadSize(count);

            return Read(buffer, offset, count);
        }

        public override Task<int> ReadAtAsync(long position, byte[] buffer, int offset, int count,
            CancellationToken cancellationToken = default)
        {
            Position = position;
            CheckReadSize(count);

            return ReadAsync(buffer, offset, count, cancellationToken);
        }

        public override ValueTask<int> ReadAtAsync(long position, Memory<byte> memory, CancellationToken cancellationToken = default)
        {
            Position = position;
            CheckReadSize(memory.Length);

            return ReadAsync(memory, cancellationToken);
        }

        public virtual byte[] ReadBytes(int length)
        {
            CheckReadSize(length);

            var result = new byte[length];
            Read(result, 0, length);
            return result;
        }

        public virtual byte[] ReadBytesAt(long position, int length)
        {
            var result = new byte[length];
            ReadAt(position, result, 0, length);
            return result;
        }

        public virtual unsafe void Serialize(byte* ptr, int length)
        {
            var bytes = ReadBytes(length);
            Unsafe.CopyBlockUnaligned(ref ptr[0], ref bytes[0], (uint) length);
        }

        public virtual T Peek<T>()
        {
            var size = Unsafe.SizeOf<T>();
            var saved = Position;
            var buffer = ArrayPool<byte>.Shared.Rent(size);
            Read(buffer, 0,  size);
            Position = saved;
            var result = Unsafe.ReadUnaligned<T>(ref buffer[0]);
            ArrayPool<byte>.Shared.Return(buffer);
            return result;
        }

        public virtual T Read<T>()
        {
            var size = Unsafe.SizeOf<T>();
            var buffer = ReadBytes(size);
            return Unsafe.ReadUnaligned<T>(ref buffer[0]);
        }

        public virtual T[] ReadArray<T>(int length)
        {
            var size = Unsafe.SizeOf<T>();
            var readLength = size * length;
            CheckReadSize(readLength);

            var buffer = ReadBytes(readLength);
            var result = new T[length];
            if (length > 0) Unsafe.CopyBlockUnaligned(ref Unsafe.As<T, byte>(ref result[0]), ref buffer[0], (uint)(readLength));
            return result;
        }

        public virtual void ReadArray<T>(T[] array)
        {
            if (array.Length == 0) return;
            var size = Unsafe.SizeOf<T>();
            var readLength = size * array.Length;
            CheckReadSize(readLength);

            var buffer = ReadBytes(readLength);
            Unsafe.CopyBlockUnaligned(ref Unsafe.As<T, byte>(ref array[0]), ref buffer[0], (uint)(readLength));
        }

        protected FArchive(VersionContainer? versions = null)
        {
            Versions = versions ?? new VersionContainer();
        }

        public override void Flush() { }
        public override bool CanRead { get; } = true;
        public override bool CanWrite { get; } = false;
        public override void SetLength(long value) { throw new InvalidOperationException(); }
        public override void Write(byte[] buffer, int offset, int count) { throw new InvalidOperationException(); }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void ReadArray<T>(T[] array, Func<T> getter)
        {
            // array is a reference type
            for (int i = 0; i < array.Length; i++)
            {
                array[i] = getter();
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T[] ReadArray<T>(int length, Func<T> getter)
        {
            if (length == 0) return [];

            var result = new T[length];
            ReadArray(result, getter);
            return result;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T[] ReadArray<T, TContext>(int length, TContext[] context, Func<TContext, T> getter)
        {
            if (length == 0) return [];
            var result = new T[length];
            for (int i = 0; i < length; i++)
            {
                result[i] = getter(context[i]);
            }
            return result;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void ForEach<T>(T[] array, Action<T> action)
        {
            for (int i = 0; i < array.Length; i++)
            {
                action(array[i]);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public virtual T[] ReadArray<T>(Func<T> getter)
        {
            var length = Read<int>();
            return ReadArray(length, getter);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public virtual T[] ReadArray<T>() where T : struct
        {
            var length = Read<int>();
            return length > 0 ? ReadArray<T>(length) : [];
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T[] ReadBulkArray<T>(int elementSize, int elementCount, Func<T> getter)
        {
            var pos = Position;
            T[] array = ReadArray(elementCount, getter);
            if (Game != GAME_HogwartsLegacy && Position != pos + array.Length * elementSize)
                throw new ParserException($"RawArray item size mismatch: expected {elementSize}, serialized {(Position - pos) / array.Length}");
            return array;
        }

        private bool HasBulkArraySizeHeader =>
            Ver >= EUnrealEngineObjectUE3Version.ADDED_BULKSERIALIZE_SANITY_CHECKING ||
            (Game == GAME_AvaGlobal && Ver >= EUnrealEngineObjectUE3Version.SHARED_SHADER_PARAMS);

        public T[] ReadBulkArray<T>() where T : struct
        {
            if (!HasBulkArraySizeHeader)
            {
                return ReadArray<T>();
            }

            var elementSize = Read<int>();
            var elementCount = Read<int>();
            if (elementCount == 0)
                return [];

            var pos = Position;
            T[] array = ReadArray<T>(elementCount);
            if (Position != pos + array.Length * elementSize)
                throw new ParserException($"RawArray item size mismatch: expected {elementSize}, serialized {(Position - pos) / array.Length}");
            return array;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T[] ReadBulkArray<T>(Func<T> getter)
        {
            if (!HasBulkArraySizeHeader)
            {
                return ReadArray(getter);
            }
            var elementSize = Read<int>();
            var elementCount = Read<int>();
            return ReadBulkArray(elementSize, elementCount, getter);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SkipBulkArrayData(int elementSize = -1)
        {
            if (HasBulkArraySizeHeader)
            {
                elementSize = Read<int>();
            }
            else if (elementSize < 0)
            {
                throw new ParserException($"element size must be provided for games without bulk array size header (Game={Game}, Ver={Ver})");
            }

            var elementCount = Read<int>();
            Position += elementSize * elementCount;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SkipMultipleBulkArrayData(int count)
        {
            for (var i = 0; i < count; i++)
            {
                SkipBulkArrayData();
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SkipFixedArray(int size = -1)
        {
            var num = Read<int>();
            Position += num * size;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SkipArray(Action skip)
        {
            var length = Read<int>();
            for (var i = 0; i < length; i++)
            {
                skip();
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SkipArray<T>()
        {
            var length = Read<int>();
            var size = Unsafe.SizeOf<T>();
            Position += length * size;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SkipArray<T>(int length)
        {
            var size = Unsafe.SizeOf<T>();
            Position += length * size;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SkipMultipleFixedArrays(int[] sizes)
        {
            foreach (var size in sizes)
            {
                SkipFixedArray(size);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SkipMultipleFixedArrays(int count, int size)
        {
            for (var i = 0; i < count; i++)
            {
                SkipFixedArray(size);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Dictionary<TKey, TValue> ReadMap<TKey, TValue>(int length, Func<(TKey, TValue)> getter) where TKey : notnull
        {
            var res = new Dictionary<TKey, TValue>(length);
            for (var i = 0; i < length; i++)
            {
                var (key, value) = getter();
                res[key] = value;
            }

            return res;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Dictionary<TKey, TValue> ReadMap<TKey, TValue>(int length, Func<TKey> keyGetter, Func<TValue> valueGetter) where TKey : notnull
        {
            var res = new Dictionary<TKey, TValue>(length);
            for (var i = 0; i < length; i++)
            {
                res[keyGetter()] = valueGetter();
            }

            return res;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Dictionary<TKey, TValue> ReadMap<TKey, TValue>(Func<TKey> keyGetter, Func<TValue> valueGetter) where TKey : notnull
        {
            var length = Read<int>();
            return ReadMap(length, keyGetter, valueGetter);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Dictionary<TKey, TValue> ReadMap<TKey, TValue>(Func<(TKey, TValue)> getter) where TKey : notnull
        {
            var length = Read<int>();
            return ReadMap(length, getter);
        }

        // TO-DO: Switch to TMultiMap class
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Dictionary<TKey, List<TValue>> ReadMultiMap<TKey, TValue>(int length, Func<TKey> keyGetter, Func<TValue> valueGetter) where TKey : notnull
        {
            var result = new Dictionary<TKey, List<TValue>>();
            for (var i = 0; i < length; i++)
            {
                var key = keyGetter();
                var value = valueGetter();

                if (result.TryGetValue(key, out var list))
                {
                    list.Add(value);
                }
                else
                {
                    result[key] = [value];
                }
            }

            return result;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Dictionary<TKey, List<TValue>> ReadMultiMap<TKey, TValue>(Func<TKey> keyGetter, Func<TValue> valueGetter) where TKey : notnull
        {
            var length = Read<int>();
            return ReadMultiMap(length, keyGetter, valueGetter);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public virtual bool ReadBoolean()
        {
            var i = Read<int>();
            return i switch
            {
                0 => false,
                1 => true,
                _ => throw new ParserException(this, $"Invalid bool value ({i})")
            };
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool ReadFlag()
        {
            var i = Read<byte>();
            return i switch
            {
                0 => false,
                1 => true,
                _ => throw new ParserException(this, $"Invalid bool value ({i})")
            };
        }

        public virtual uint ReadIntPacked()
        {
            uint value = 0;
            byte cnt = 0;
            bool more = true;
            while (more)
            {
                var nextByte = Read<byte>();               // Read next byte
                more = (nextByte & 1) != 0;                // Check 1 bit to see if there's more after this
                nextByte = (byte) (nextByte >> 1);         // Shift to get actual 7 bit value
                value += (uint) (nextByte << (7 * cnt++)); // Add to total value
            }

            return value;
        }

        public virtual unsafe void SerializeBits(void* v, long lengthBits)
        {
            Serialize((byte*) v, (int) ((lengthBits + 7) / 8));

            if (/*IsLoading &&*/ (lengthBits % 8) != 0)
            {
                ((byte*)v)[lengthBits / 8] &= (byte) ((1 << (int)(lengthBits & 7)) - 1);
            }
        }

        public int ReadCompactIndex()
        {
            byte b = Read<byte>();
            int sign = b & 0x80;
            int shift = 6;
            int r = b & 0x3F;

            if ((b & 0x40) != 0)
            {
                do
                {
                    b = Read<byte>();
                    r |= (b & 0x7F) << shift;
                    shift += 7;
                } while ((b & 0x80) != 0);
            }

            return sign != 0 ? -r : r;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int Read7BitEncodedInt()
        {
            int count = 0, shift = 0;
            byte b;
            do
            {
                if (shift == 5 * 7)  // 5 bytes max per Int32, shift += 7
                    throw new FormatException("Stream is corrupted");

                b = Read<byte>();
                count |= (b & 0x7F) << shift;
                shift += 7;
            } while ((b & 0x80) != 0);
            return count;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public virtual string ReadString()
        {
            var length = Read7BitEncodedInt();
            if (length <= 0)
                return string.Empty;

            unsafe
            {
                var ansiBytes = stackalloc byte[length];
                Serialize(ansiBytes, length);
                return new string((sbyte*) ansiBytes, 0, length);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SkipFString()
        {
            var length = Read<int>();
            if (length == int.MinValue)
                throw new ArgumentOutOfRangeException(nameof(length), "Archive is corrupted");

            var strlength = length >= 0 ? length : -length * sizeof(ushort);
            if (strlength > Length - Position)
            {
                throw new ParserException($"Invalid FString length '{length}'");
            }

            Position += strlength;
        }

        public virtual ReadOnlySpan<byte> ReadSpan(int length)
        {
            CheckReadSize(length);

            var result = new byte[length];
            Read(result, 0, length);
            return result;
        }

        public virtual string ReadFString()
        {
            // > 0 for ANSICHAR, < 0 for UCS2CHAR serialization
            var length = Read<int>();

            if (length == int.MinValue)
                throw new ArgumentOutOfRangeException(nameof(length), "Archive is corrupted");

            if (Math.Abs(length) > Length - Position)
            {
                throw new ParserException($"Invalid FString length '{length}'");
            }

            // if (length is < -512000 or > 512000)
            //     throw new ParserException($"Invalid FString length '{length}'");

            if (length == 0)
            {
                return string.Empty;
            }

            // 1 byte/char is removed because of null terminator ('\0')
            if (length < 0) // LoadUCS2Char, Unicode, 16-bit, fixed-width
            {
                unsafe
                {
                    length = -length;
                    var ucs2Length = length * sizeof(ushort);
                    var ucs2Bytes = ucs2Length <= 1024 ? stackalloc byte[ucs2Length] : new byte[ucs2Length];
                    fixed (byte* ucs2BytesPtr = ucs2Bytes)
                    {
                        Serialize(ucs2BytesPtr, ucs2Length);
#if !NO_STRING_NULL_TERMINATION_VALIDATION
                        if (ucs2Bytes[ucs2Length - 1] != 0 || ucs2Bytes[ucs2Length - 2] != 0)
                        {
                            throw new ParserException(this, "Serialized FString is not null terminated");
                        }
#endif
                        return new string((char*) ucs2BytesPtr, 0 , length - 1);
                    }
                }
            }

            unsafe
            {
                var ansiBytes = length <= 1024 ? stackalloc byte[length] : new byte[length];
                fixed (byte* ansiBytesPtr = ansiBytes)
                {
                    Serialize(ansiBytesPtr, length);
#if !NO_STRING_NULL_TERMINATION_VALIDATION
                    if (ansiBytes[length - 1] != 0)
                    {
                        throw new ParserException(this, "Serialized FString is not null terminated");
                    }
#endif
                    return new string((sbyte*) ansiBytesPtr, 0, length - 1);
                }
            }
        }

        public string ReadFUtf8String() => ReadFUtf8String(Read<int>());
        public string ReadFUtf8String(int length)
        {
            if (length == 0) return string.Empty;
            if (length < 0) throw new ParserException($"Negative Utf8String length '{length}'");
            if (length > Length - Position) throw new ParserException($"Invalid Utf8String length '{length}'");

            return Encoding.UTF8.GetString(ReadSpan(length));
        }

        public string ReadFAnsiString() => ReadFAnsiString(Read<int>());
        public virtual string ReadFAnsiString(int length)
        {
            if (length == 0) return string.Empty;
            if (length < 0) throw new ParserException($"Negative AnsiString length '{length}'");
            if (length > Length - Position) throw new ParserException($"Invalid AnsiString length '{length}'");

            return Encoding.Latin1.GetString(ReadSpan(length));
        }

        public string ReadNullAnsiString()
        {
            var bytes = new List<byte>();
            byte b;
            while ((b = Read<byte>()) != 0)
            {
                bytes.Add(b);
            }
            return Encoding.Latin1.GetString(bytes.ToArray());
        }

        public float ReadFReal() => Ver >= EUnrealEngineObjectUE5Version.LARGE_WORLD_COORDINATES ? (float)Read<double>() : Read<float>();

        public virtual FName ReadFName() => new(ReadFString());

        public virtual UObject? ReadUObject()
        {
            throw new InvalidOperationException("Generic FArchive can't read UObject's");
        }

        public void SerializeCompressedNew(Span<byte> dest, int length, string compressionFormatToDecodeOldV1Files, ECompressionFlags flags, bool bTreatBufferAsFileReader, out long outPartialReadLength)
        {
            // CompressionFormatToEncode can be changed freely without breaking loading of old files
            // CompressionFormatToDecodeOldV1Files must match what was used to encode old files, cannot change

            // Serialize package file tag used to determine endianess.
            var packageFileTag = new FCompressedChunkInfo(this);

            // v1 header did not store CompressionFormatToDecode
            //	assume it was CompressionFormatToDecodeOldV1Files (usually Zlib)
            var compressionFormatToDecode = compressionFormatToDecodeOldV1Files;
            var bWasByteSwapped = false;
            var bReadCompressionFormat = false;

            // FPackageFileSummary has int32 Tag == PACKAGE_FILE_TAG
            // this header does not otherwise match FPackageFileSummary in any way

            // low 32 bits of ARCHIVE_V2_HEADER_TAG are == PACKAGE_FILE_TAG
            const ulong ARCHIVE_V2_HEADER_TAG = PACKAGE_FILE_TAG | ((ulong) 0x22222222 << 32);

            if (packageFileTag.CompressedSize == PACKAGE_FILE_TAG || packageFileTag.CompressedSize == PACKAGE_FILE_TAG_LOS)
            {
                // v1 header, not swapped
            }
            else if (packageFileTag.CompressedSize == PACKAGE_FILE_TAG_SWAPPED ||
                     packageFileTag.CompressedSize == (long) BinaryPrimitives.ReverseEndianness((ulong)PACKAGE_FILE_TAG))
            {
                // v1 header, swapped
                bWasByteSwapped = true;
            }
            else if (packageFileTag.CompressedSize == (long) ARCHIVE_V2_HEADER_TAG ||
                     packageFileTag.CompressedSize == (long) BinaryPrimitives.ReverseEndianness(ARCHIVE_V2_HEADER_TAG))
            {
                // v2 header
                bWasByteSwapped = (packageFileTag.CompressedSize != (long) ARCHIVE_V2_HEADER_TAG);
                bReadCompressionFormat = true;

                compressionFormatToDecode = Read<byte>() switch
                {
                    0 => ReadFString(),
                    1 => nameof(CompressionMethod.None),
                    2 => nameof(CompressionMethod.Oodle),
                    3 => nameof(CompressionMethod.Zlib),
                    4 => nameof(CompressionMethod.Gzip),
                    5 => nameof(CompressionMethod.LZ4),
                    _ => throw new ParserException(this, $"Unknown CompressionFormatToDecode value: {compressionFormatToDecode}")
                };
            }
            else
            {
                throw new ParserException(this, "BulkData compressed header read error. This package may be corrupt!");
            }

            if (!bReadCompressionFormat)
            {
                // upgrade old flag method
                if (flags.HasFlag(COMPRESS_DeprecatedFormatFlagsMask))
                {
                    Log.Warning("Old style compression flags are being used with FAsyncCompressionChunk, please update any code using this!");
                    //compressionFormatToDecode = FCompression.GetCompressionFormatFromDeprecatedFlags(flags);
                    throw new NotImplementedException();
                }
            }

            // CompressionFormatToDecode came from disk, need to validate it :
            if (!Enum.TryParse(compressionFormatToDecode, out CompressionMethod compressionFormat))
            {
                throw new ParserException(this, "BulkData compressed header read error. This package may be corrupt!\nCompressionFormatToDecode not found : " + compressionFormatToDecode);
            }

            // Read in base summary, contains total sizes :
            var summary = new FCompressedChunkInfo(this);

            if (bWasByteSwapped)
            {
                if (Game < GAME_UE4_0)
                {
                    summary.CompressedSize = BinaryPrimitives.ReverseEndianness((uint) summary.CompressedSize);
                    summary.UncompressedSize = BinaryPrimitives.ReverseEndianness((uint) summary.UncompressedSize);
                    packageFileTag.UncompressedSize = BinaryPrimitives.ReverseEndianness((uint)packageFileTag.UncompressedSize);
                }
                else
                {
                    summary.CompressedSize = BinaryPrimitives.ReverseEndianness(summary.CompressedSize);
                    summary.UncompressedSize = BinaryPrimitives.ReverseEndianness(summary.UncompressedSize);
                    packageFileTag.UncompressedSize = BinaryPrimitives.ReverseEndianness(packageFileTag.UncompressedSize);
                }
            }

            // Handle change in compression chunk size in backward compatible way.
            var loadingCompressionChunkSize = packageFileTag.UncompressedSize;
            if (loadingCompressionChunkSize == PACKAGE_FILE_TAG)
            {
                loadingCompressionChunkSize = LOADING_COMPRESSION_CHUNK_SIZE;
            }

            Trace.Assert(loadingCompressionChunkSize > 0);

            // check Summary.UncompressedSize vs [V,Length] passed in
            // UncompressedSize smaller than length is okay
            Trace.Assert(summary.UncompressedSize <= length);
            Trace.Assert(summary.UncompressedSize >= 0);
            if (summary.UncompressedSize > length) throw new ParserException(this, $"Archive SerializedCompressed UncompressedSize ({summary.UncompressedSize}) > Length ({length})");
            outPartialReadLength = summary.UncompressedSize;

            // Figure out how many chunks there are going to be based on uncompressed size and compression chunk size.
            var totalChunkCount = (summary.UncompressedSize + loadingCompressionChunkSize - 1) / loadingCompressionChunkSize;

            // Allocate compression chunk infos and serialize them, keeping track of max size of compression chunks used.
            var compressionChunks = new FCompressedChunkInfo[totalChunkCount];
            long totalChunkCompressedSize = 0;
            long totalChunkUncompressedSize = 0;
            for (var chunkIndex = 0; chunkIndex < totalChunkCount; chunkIndex++)
            {
                compressionChunks[chunkIndex] = new FCompressedChunkInfo(this);
                if (bWasByteSwapped)
                {
                    if (Game < GAME_UE4_0)
                    {
                        compressionChunks[chunkIndex].CompressedSize = BinaryPrimitives.ReverseEndianness((uint)compressionChunks[chunkIndex].CompressedSize);
                        compressionChunks[chunkIndex].UncompressedSize = BinaryPrimitives.ReverseEndianness((uint)compressionChunks[chunkIndex].UncompressedSize);
                    }
                    else
                    {
                        compressionChunks[chunkIndex].CompressedSize = BinaryPrimitives.ReverseEndianness(compressionChunks[chunkIndex].CompressedSize);
                        compressionChunks[chunkIndex].UncompressedSize = BinaryPrimitives.ReverseEndianness(compressionChunks[chunkIndex].UncompressedSize);
                    }
                }

                totalChunkCompressedSize += compressionChunks[chunkIndex].CompressedSize;
                totalChunkUncompressedSize += compressionChunks[chunkIndex].UncompressedSize;
            }

            // verify the CompressionChunks[] sizes we read add up to the total we read
            if (totalChunkCompressedSize != summary.CompressedSize) throw new ParserException(this, $"Archive SerializedCompressed TotalChunkCompressedSize ({totalChunkCompressedSize}) != Summary.CompressedSize ({summary.CompressedSize})");
            if (totalChunkUncompressedSize != summary.UncompressedSize) throw new ParserException(this, $"Archive SerializedCompressed TotalChunkUncompressedSize ({totalChunkUncompressedSize}) != Summary.UnompressedSize ({summary.UncompressedSize})");

            // Set up destination pointer and allocate memory for compressed chunk[s] (one at a time).
            Trace.Assert(!bTreatBufferAsFileReader);
            var destPos = 0;

            // Iterate over all chunks, serialize them into memory and decompress them directly into the destination pointer
            for (var chunkIndex = 0; chunkIndex < totalChunkCount; chunkIndex++)
            {
                ref var chunk = ref compressionChunks[chunkIndex];
                var compressedBuffer = ReadSpan((int) chunk.CompressedSize);

                // Decompress into dest pointer directly.
                try
                {
                    Decompress(compressedBuffer, dest[destPos..(destPos + (int) chunk.UncompressedSize)], compressionFormat);
                }
                catch (Exception e)
                {
                    throw new ParserException(this, $"Failed to uncompress data in {Name}, CompressionFormatToDecode={compressionFormatToDecode}", e);
                }

                // And advance it by read amount.
                destPos += (int) chunk.UncompressedSize;
            }
        }

        public void CheckReadSize(int length)
        {
            if (length < 0)
            {
                throw new VersionException(this, "Read size is smaller than zero.");
            }
            if (Position + length > Length)
            {
                throw new VersionException(this, "Read size is bigger than remaining archive length.");
            }
        }

        public void DumpBytesToHex(int size, int maxBytesPerLine = 16) {
#if DEBUG
            var savePos = Position;
            var bytes = ReadBytes(size);
            Position = savePos;

            var sb = new StringBuilder();
            for (var i = 0; i < bytes.Length; i++) {
                if (i % maxBytesPerLine == 0) {
                    sb.Append($"{i+Position:X8} ");
                }
                sb.Append($"{bytes[i]:X2} ");
                if (i % maxBytesPerLine == maxBytesPerLine - 1) {
                    sb.AppendLine();
                }
            }
            Console.Write(sb.ToString()+"\n");
#endif
        }

        public void DumpBytesToFile(long size) {
#if DEBUG
            var savePos = Position;
            var bytes = ReadBytes(int.Min((int)size, (int) (Length - Position)));
            Position = savePos;
            var f = new FileInfo(Path.GetTempPath() + $"cue4parse_temp/{Name}_s{savePos}_size_{bytes.Length}.bin");
            f.Directory?.Create();

            using var fs = f.OpenWrite();
            fs.Write(bytes, 0, bytes.Length);
            fs.Close();
            Log.Information("Dumped {Name} to {Path}", Name, f.FullName);
            Process.Start("explorer.exe", $"/select,\"{f.FullName}\"");
#endif
        }

        public abstract object Clone();

        public struct FCompressedChunkInfo
        {
            public long CompressedSize, UncompressedSize;

            public FCompressedChunkInfo(FArchive Ar)
            {
                CompressedSize = Ar.Game < GAME_UE4_0 ? Ar.Read<uint>() : Ar.Read<long>();
                UncompressedSize = Ar.Game < GAME_UE4_0 ? Ar.Read<uint>() : Ar.Read<long>();
            }
        }
    }
}
