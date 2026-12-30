using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Objects.UObject;

namespace CUE4Parse.UE4.Assets.Exports.FMod;

public class UFMODBankLookup : UObject
{
    public FPackageIndex? DataTable;
    public string? MasterBankPath;
    public string? MasterAssetsBankPath;
    public string? MasterStringsBankPath;

    public override void Deserialize(FAssetArchive Ar, long validPos)
    {
        base.Deserialize(Ar, validPos);

        DataTable = GetOrDefault<FPackageIndex>(nameof(DataTable));
        MasterBankPath = GetOrDefault<string>(nameof(MasterBankPath));
        MasterAssetsBankPath = GetOrDefault<string>(nameof(MasterAssetsBankPath));
        MasterStringsBankPath = GetOrDefault<string>(nameof(MasterStringsBankPath));
    }
}
