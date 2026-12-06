using System.Runtime.InteropServices;

namespace CUE4Parse.UE4.IO.Objects;

[StructLayout(LayoutKind.Sequential)]
public readonly struct FCellExportMapEntry
{
    public const int Size = 40;

    public readonly ulong CookedSerialOffset;
    public readonly ulong CookedSerialLayoutSize;
    public readonly ulong CookedSerialSize;
    public readonly FMappedName CppClassInfo;
    public readonly ulong PublicExportHash;
}
