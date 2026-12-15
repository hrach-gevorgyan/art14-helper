using System.Runtime.InteropServices;

namespace Art14Helper.Native;

/// <summary>Windows' own folders where the user (or OneDrive) put them, not where they usually are.</summary>
internal static partial class KnownFolders
{
    internal static readonly Guid Screenshots = new("B7BEDE81-DF94-4682-A7D8-57A52620B86F");   // FOLDERID_Screenshots
    internal static readonly Guid Downloads = new("374DE290-123F-4565-9164-39C4925E467B");     // FOLDERID_Downloads

    /// <summary>The folder's path, or null when Windows doesn't say.</summary>
    internal static string? Path(Guid folder)
    {
        if (SHGetKnownFolderPath(ref folder, 0, IntPtr.Zero, out var pointer) != 0)
            return null;
        try
        {
            return Marshal.PtrToStringUni(pointer) is { Length: > 0 } path ? path : null;
        }
        finally
        {
            Marshal.FreeCoTaskMem(pointer);
        }
    }

    [LibraryImport(Libraries.Shell32)]
    private static partial int SHGetKnownFolderPath(ref Guid id, uint flags, IntPtr token, out IntPtr path);
}
