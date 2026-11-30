using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Assets.Objects;
using CUE4Parse.UE4.Assets.Utils;
using CUE4Parse.UE4.Exceptions;
using CUE4Parse.UE4.IO.Objects;
using CUE4Parse.UE4.Objects.UObject;
using CUE4Parse.UE4.Readers;
using CUE4Parse.UE4.Versions;

namespace CUE4Parse.UE4.Assets.Readers
{
    public class FAssetArchive : FArchive
    {
        private readonly Dictionary<PayloadType, Func<FByteBulkDataHeader?, FAssetArchive?>> _payloads;
        private FArchive _baseArchive;

        public readonly IPackage? Owner;
        public int AbsoluteOffset;

        // Bulk data map of the save realm this archive was created from. Only set for optional segments
        internal FBulkDataMapEntry[]? BulkDataMap;

        // UE6 (EZenPackageVersion.InlineBulkDataSection): inline bulk data payloads follow the export data of the
        // package chunk and the bulk data lookup table holds their offsets in the chunk
        internal bool InlineBulkDataSection;

        // Name map of the save realm this archive was created from. Only set for optional segments
        internal FNameEntrySerialized[]? RealmNameMap;

        // Package flags of the save realm this archive was created from. Only set for optional segments.
        internal EPackageFlags? RealmPackageFlags;

        // Ordinal of the save realm this archive was created from, base realm first. Raw package indices
        // carried by an export are local to the realm it was serialized from, so resolving them needs
        // this to pick the realm's own import and export tables.
        internal int RealmIndex;

        // The name map FNames carried by this archive must be resolved against. Unreal Engine resolves
        // them against the header the export was serialized from and always as package-local names
        // (see <c>FLinkerLoad::operator&lt;&lt;(FName&amp;)</c> using <c>HeaderData-&gt;NameMap</c>),
        // which is the optional segment's own map for its exports rather than the base package's.
        public FNameEntrySerialized[]? NameMap => RealmNameMap ?? Owner?.NameMap;

        public bool HasUnversionedProperties => Owner?.HasFlags(EPackageFlags.PKG_UnversionedProperties) ?? false;
        public bool IsFilterEditorOnly => RealmPackageFlags is { } realmFlags
            ? realmFlags.HasFlag(EPackageFlags.PKG_FilterEditorOnly)
            : Owner?.HasFlags(EPackageFlags.PKG_FilterEditorOnly) ?? false;
        public bool IsLoadingFromCookedPackage => Owner?.HasFlags(EPackageFlags.PKG_Cooked) ?? false;

        public FAssetArchive(FArchive baseArchive, IPackage? owner, int absoluteOffset = 0, Dictionary<PayloadType, Func<FByteBulkDataHeader?, FAssetArchive?>>? payloads = null) : base(baseArchive.Versions)
        {
            _payloads = payloads ?? new Dictionary<PayloadType, Func<FByteBulkDataHeader?, FAssetArchive?>>();
            _baseArchive = baseArchive;
            Owner = owner;
            AbsoluteOffset = absoluteOffset;
        }

        public void SetBaseArchive(FArchive newArchive)
        {
            _baseArchive = newArchive;
        }

        /// <summary>
        /// Carries the save realm context over to an archive that wraps this one. Archives created
        /// while deserializing an export (Chaos, FastGeo, ...) serialize bytes of the realm their
        /// parent archive was created from, so they must resolve names and bulk data the same way.
        /// </summary>
        internal void CopyRealmContextFrom(FAssetArchive other)
        {
            RealmPackageFlags = other.RealmPackageFlags;
            RealmNameMap = other.RealmNameMap;
            BulkDataMap = other.BulkDataMap;
            InlineBulkDataSection = other.InlineBulkDataSection;
            RealmIndex = other.RealmIndex;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override FName ReadFName()
        {
            var nameIndex = Read<int>();
            var extraIndex = 0;
            if (Ver >= EUnrealEngineObjectUE3Version.FNAME_CHANGE_NAME_SPLIT)
            {
                extraIndex = Read<int>();
            }
#if !NO_FNAME_VALIDATION
            var nameMap = NameMap!;
            if (nameIndex < 0 || nameIndex >= nameMap.Length)
            {
                throw new ParserException(this, $"FName could not be read, requested index {nameIndex}, name map size {nameMap.Length}");
            }
#endif
            return new FName(NameMap![nameIndex], nameIndex, extraIndex);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SkipFName() => Position += Ver >= EUnrealEngineObjectUE3Version.FNAME_CHANGE_NAME_SPLIT ? 2 * sizeof(int) : sizeof(int);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public virtual bool TestReadFName()
        {
            if (HasUnversionedProperties) return false;
            var savedPos = Position;
            if (Position + 2 * sizeof(int) >= Length) return false;
            var nameIndex = Read<int>();
            var index = Read<int>();
            Position = savedPos;
            return nameIndex >= 0 && nameIndex < NameMap!.Length && index is >= 0 and < 256;
        }

        // TODO not really optimal, there should be TryReadObject functions etc
        public virtual Lazy<T?> ReadObject<T>() where T : UObject
        {
            var index = new FPackageIndex(this);
            var resolved = index.ResolvedObject;
            return new Lazy<T?>(() =>
            {
                if (resolved == null)
                {
                    if (index.IsNull)
                    {
                        // Silent this as it is expected to not have an object
                        return null;
                    }
                    Log.Warning("Failed to resolve index {Index}", index);
                    return null;
                }

                if (Owner?.Provider == null)
                {
                    Log.Warning("Can't load object {Resolved} without a file provider", resolved.Name);
                    return null;
                }

                if (!resolved.TryLoad(out var obj))
                {
                    Log.Warning("Failed to load object {Obj}", resolved.Name);
                    return null;
                }

                if (obj is T cast)
                {
                    return cast;
                }
                Log.Warning("Object has unexpected type {ObjType}, expected type {Type}", obj.GetType().Name, typeof(T).Name);

                return null;
            });
        }

        public override UObject? ReadUObject() => ReadObject<UObject>().Value;

        public bool TryGetPayload(PayloadType type, [MaybeNullWhen(false)] out FAssetArchive ar, FByteBulkDataHeader? header = null)
        {
            try
            {
                ar = GetPayload(type, header);
            }
            catch
            {
                ar = null;
            }
            return ar != null;
        }

        public FAssetArchive GetPayload(PayloadType type, FByteBulkDataHeader? header = null)
        {
            _payloads.TryGetValue(type, out var ret);
            var reader = ret?.Invoke(header);
            return reader ?? throw new ParserException(this, $"Requested payload of type {type} was not found");
        }

        public void AddPayload(PayloadType type, FAssetArchive payload)
        {
            if (_payloads.ContainsKey(type))
            {
                throw new ParserException(this, $"Can't add a payload that is already attached of type {type}");
            }

            _payloads[type] = _ => payload;
        }

        public void AddPayload(PayloadType type, int absoluteOffset, Func<FByteBulkDataHeader?, FArchive?> payload)
        {
            if (_payloads.ContainsKey(type))
            {
                throw new ParserException(this, $"Can't add a payload that is already attached of type {type}");
            }

            _payloads[type] = header =>
            {
                var rawAr = payload.Invoke(header);
                return rawAr == null ? null : new FAssetArchive(rawAr, Owner, absoluteOffset);
            };
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int Read(byte[] buffer, int offset, int count)
            => _baseArchive.Read(buffer, offset, count);

        public override int ReadAt(long position, byte[] buffer, int offset, int count)
            => _baseArchive.ReadAt(position, buffer, offset, count);
        public override Task<int> ReadAtAsync(long position, byte[] buffer, int offset, int count, CancellationToken cancellationToken = default)
            => _baseArchive.ReadAtAsync(position, buffer, offset, count, cancellationToken);
        public override ValueTask<int> ReadAtAsync(long position, Memory<byte> memory, CancellationToken cancellationToken = default)
            => _baseArchive.ReadAtAsync(position, memory, cancellationToken);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override long Seek(long offset, SeekOrigin origin)
            => _baseArchive.Seek(offset, origin);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public long SeekAbsolute(long offset, SeekOrigin origin)
            => _baseArchive.Seek(offset - AbsoluteOffset, origin);

        public override bool CanSeek => _baseArchive.CanSeek;
        public override long Length => _baseArchive.Length;
        public long AbsolutePosition => AbsoluteOffset + Position;
        public override long Position
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _baseArchive.Position;
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set => _baseArchive.Position = value;
        }

        public override string Name => _baseArchive.Name;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override T Read<T>()
            => _baseArchive.Read<T>();

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override byte[] ReadBytes(int length)
            => _baseArchive.ReadBytes(length);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override unsafe void Serialize(byte* ptr, int length)
            => _baseArchive.Serialize(ptr, length);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override T[] ReadArray<T>(int length)
            => _baseArchive.ReadArray<T>(length);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override void ReadArray<T>(T[] array)
            => _baseArchive.ReadArray(array);

        // For performance reasons we carry over the payloads dict to the cloned instance
        // Shouldn't be a big deal since we add the payloads during package initialization phase, not during object serialization
        public override object Clone() => new FAssetArchive((FArchive) _baseArchive.Clone(), Owner, AbsoluteOffset, _payloads) { BulkDataMap = BulkDataMap, InlineBulkDataSection = InlineBulkDataSection, RealmNameMap = RealmNameMap, RealmIndex = RealmIndex, RealmPackageFlags = RealmPackageFlags };
    }
}
