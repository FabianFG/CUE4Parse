using System.IO.MemoryMappedFiles;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using CUE4Parse.Utils;

namespace CUE4Parse.MappingsProvider.Usmap;

public static partial class UsmapGenerator
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void ReportDiagnostic([MarshalAs(UnmanagedType.LPUTF8Str)] string message);

    [LibraryImport(CUE4ParseNatives.LibraryName, StringMarshalling = StringMarshalling.Utf16)]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [return: MarshalAs(UnmanagedType.I1)]
    private static unsafe partial bool nGenerateUsmapFromMemory(byte* bytes, nuint size, string output, byte compression, ReportDiagnostic report);

    public static bool Generate(string executable, string output, EUsmapCompressionMethod compression)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executable);
        ArgumentException.ThrowIfNullOrWhiteSpace(output);

        try
        {
            using var file = File.OpenRead(executable);
            var size = file.Length;
            if (size == 0)
            {
                Log.Warning("UsmapGen cannot read the empty binary {Executable}", executable);
                return false;
            }

            using var mapping = MemoryMappedFile.CreateFromFile(file, null, 0, MemoryMappedFileAccess.Read, HandleInheritability.None, leaveOpen: true);
            using var view = mapping.CreateViewAccessor(0, size, MemoryMappedFileAccess.Read);
            unsafe
            {
                var handle = view.SafeMemoryMappedViewHandle;
                byte* bytes = null;
                handle.AcquirePointer(ref bytes);
                try
                {
                    return Generate(bytes + view.PointerOffset, (nuint) size, output, compression);
                }
                finally
                {
                    handle.ReleasePointer();
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or EntryPointNotFoundException or DllNotFoundException)
        {
            Log.Warning(ex, "UsmapGen could not process {Executable}", executable);
            return false;
        }
    }

    public static unsafe bool Generate(ReadOnlySpan<byte> binary, string output, EUsmapCompressionMethod compression)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(output);

        if (binary.IsEmpty)
            return false;

        fixed (byte* bytes = binary)
        {
            return Generate(bytes, (nuint) binary.Length, output, compression);
        }
    }

    private static unsafe bool Generate(byte* bytes, nuint size, string output, EUsmapCompressionMethod compression)
    {
        if (!OperatingSystem.IsWindows() || !CUE4ParseNatives.IsFeatureAvailable("UsmapGen\0"u8))
        {
            Log.Warning("Static mapping generation requires CUE4Parse-Natives built with UsmapGen");
            return false;
        }

        return nGenerateUsmapFromMemory(bytes, size, output, (byte) compression, LogDiagnostic);
    }

    private static void LogDiagnostic(string message) => Log.Warning("UsmapGen: {Message}", message);
}
