using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Objects.UObject;
using CUE4Parse.UE4.Versions;

namespace CUE4Parse.UE4.Assets.Exports.Animation
{
    public class UAnimBoneCompressionSettings : UObject
    {
        public FPackageIndex[] Codecs; // UAnimBoneCompressionCodec[]

        public override void Deserialize(FAssetArchive Ar, long validPos)
        {
            base.Deserialize(Ar, validPos);
            Codecs = Get<FPackageIndex[]>(nameof(Codecs));
        }

        public UAnimBoneCompressionCodec? GetCodec(string ddcHandle)
        {
            UAnimBoneCompressionCodec? codecMatch = null;
            foreach (var codec_ in Codecs)
            {
                var codec = codec_.Load<UAnimBoneCompressionCodec>();
                if (codec != null)
                {
                    codecMatch = codec.GetCodec(ddcHandle);

                    if (codecMatch != null)
                    {
                        break; // Found our match
                    }
                }
            }

            if (codecMatch == null && Owner?.Provider?.Versions.Game is EGame.GAME_DeltaForceMobile)
            {
                // clips keep the codec name of an older settings asset (ACLCustom_1 vs ACLCustom_0)
                static string StripNumberSuffix(string handle) => handle.TrimEnd("0123456789".ToCharArray());
                var ddcHandleNoSuffix = StripNumberSuffix(ddcHandle);
                foreach (var codec in Codecs)
                    if (codec.Load<UAnimBoneCompressionCodec>() is { } candidate && StripNumberSuffix(candidate.GetCodecDDCHandle()) == ddcHandleNoSuffix)
                        return candidate;
            }

            return codecMatch;
        }
    }
}