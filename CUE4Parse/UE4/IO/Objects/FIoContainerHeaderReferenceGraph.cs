using CUE4Parse.UE4.Readers;

namespace CUE4Parse.UE4.IO.Objects;

public class FIoContainerHeaderReferenceGraph
{
    public readonly FPackageId[] PackageIds;
    public readonly byte[] PackageIndices;

    public FIoContainerHeaderReferenceGraph()
    {
        PackageIds = [];
        PackageIndices = [];
    }

    public FIoContainerHeaderReferenceGraph(FArchive Ar)
    {
        PackageIds = Ar.ReadArray<FPackageId>();
        PackageIndices = Ar.ReadArray<byte>();
    }
}
