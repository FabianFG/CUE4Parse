namespace CUE4Parse.UE4.IO.Objects;

public struct FIoContainerHeaderRefOnlyPackages
{
    public FPackageId[] PackageIds;
    public FIoContainerHeaderReferenceGraph SoftPackageReferences;

    public FIoContainerHeaderRefOnlyPackages()
    {
        PackageIds = [];
        SoftPackageReferences = new FIoContainerHeaderReferenceGraph();
    }
}
