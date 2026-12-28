using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Objects.UObject;
using CUE4Parse.UE4.Versions;

namespace CUE4Parse.UE4.Assets.Exports.Animation;

public class UAnimBoneCompressionSettings : UObject
{
    public FPackageIndex[] Codecs = []; // UAnimBoneCompressionCodec[]

    public override void Deserialize(FAssetArchive Ar, long validPos)
    {
        base.Deserialize(Ar, validPos);
        Codecs = Get<FPackageIndex[]>(nameof(Codecs));
    }

    public UAnimBoneCompressionCodec? GetCodec(string ddcHandle, EGame game)
    {
        var codecMatch = GetCodec(ddcHandle);

        if (codecMatch == null && game is EGame.GAME_DeltaForceMobile && ddcHandle == "AnimBoneCompressionCodec_ACLCustom_1")
            codecMatch = GetCodec("AnimBoneCompressionCodec_ACLCustom_0");

        return codecMatch;
    }

    public UAnimBoneCompressionCodec? GetCodec(string ddcHandle)
    {
        foreach (var codec in Codecs)
        {
            if (codec.Load<UAnimBoneCompressionCodec>()?.GetCodec(ddcHandle) is { } match)
                return match;
        }

        return null;
    }
}
