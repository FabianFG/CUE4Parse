using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Readers;

namespace CUE4Parse.UE4.Versions;

public static class FRelativeBodyAnimAttributesCustomVersion
{
    public enum Type
    {
        BeforeCustomVersionWasAdded = 0,
        // Fixed layout serialization to replace tagged properties
        CompactBinarySerialization,

        // -----<new versions can be added above this line>-----
        VersionPlusOne,
        LatestVersion = VersionPlusOne - 1
    }

    public static readonly FGuid GUID = new(0x79CBE608, 0x42A09613, 0xA1E600AD, 0xAF88672E);

    public static Type Get(FArchive Ar)
    {
        var ver = Ar.CustomVer(GUID);
        if (ver >= 0)
            return (Type) ver;

        return Type.LatestVersion;
    }
}
