using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Art14Helper;

/// <summary>
/// The knuckle double-tap screenshot: the whole desktop (every monitor) as a PNG in
/// Windows' Screenshots folder, named Screenshot_yyyyMMdd_HHmmss.png like HONOR's own.
/// </summary>
internal static partial class KnuckleScreenshot
{
    /// <summary>One knock pattern can arrive as several reports; one screenshot per this window.</summary>
    private const int RepeatWindowMilliseconds = 800;
    private static long _lastTaken = -RepeatWindowMilliseconds;

    internal static void Take()
    {
        var now = Environment.TickCount64;
        if (now - Interlocked.Exchange(ref _lastTaken, now) < RepeatWindowMilliseconds)
            return;
        // A thread of its own: it switches to real pixels for the capture, and the
        // touchpad reader shouldn't wait for the PNG encoder.
        var worker = new Thread(Capture) { IsBackground = true, Name = "Knuckle screenshot" };
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
    }

    private static void Capture()
    {
        try
        {
            ScreenArea.UseRealPixels();
            var area = ScreenArea.AllMonitors();
            using var shot = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppArgb);
            using (var canvas = Graphics.FromImage(shot))
                canvas.CopyFromScreen(area.Location, Point.Empty, area.Size, CopyPixelOperation.SourceCopy);

            var folder = ScreenshotsFolder();
            var path = FreeName(folder, DateTime.Now);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            shot.Save(path, ImageFormat.Png);
            Log.Info($"Knuckle screenshot: {path}");
            // Also on the clipboard, as Windows' own screenshot keys do: ready to paste.
            var image = Clipboard.ImageData(shot);
            UiThread.Post(() => Popup.Show(PopupIcon.Screenshot,
                Clipboard.SetImage(image) ? T("Screenshot copied") : T("Screenshot saved"), WhereShown(folder)));
        }
        catch (Exception exception)
        {
            Log.Error("Knuckle screenshot not saved", exception);
        }
    }

    private static readonly Guid ScreenshotsId = new("B7BEDE81-DF94-4682-A7D8-57A52620B86F");   // FOLDERID_Screenshots

    /// <summary>
    /// Windows' own Screenshots folder, where Win+PrtScn saves: wherever the user or OneDrive
    /// moved it. Pictures\Screenshots when Windows doesn't say.
    /// </summary>
    private static string ScreenshotsFolder()
    {
        var fallback = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");
        var id = ScreenshotsId;
        if (SHGetKnownFolderPath(ref id, 0, IntPtr.Zero, out var pointer) != 0)
            return fallback;
        try
        {
            return Marshal.PtrToStringUni(pointer) is { Length: > 0 } path ? path : fallback;
        }
        finally
        {
            Marshal.FreeCoTaskMem(pointer);
        }
    }

    /// <summary>Where the popup says the file went: the usual words for the usual folder, else the folder itself.</summary>
    internal static string WhereShown(string folder)
    {
        var usual = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");
        if (string.Equals(Path.TrimEndingDirectorySeparator(folder), usual, StringComparison.OrdinalIgnoreCase))
            return T("In Pictures\\Screenshots");
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var shown = profile.Length > 3 && folder.StartsWith(profile + "\\", StringComparison.OrdinalIgnoreCase)
            ? folder[(profile.Length + 1)..]
            : folder;
        return T("In {0}", shown);
    }

    [LibraryImport(Libraries.Shell32)]
    private static partial int SHGetKnownFolderPath(ref Guid id, uint flags, IntPtr token, out IntPtr path);

    /// <summary>Screenshot_yyyyMMdd_HHmmss.png, with _2, _3 … added when that name is taken.</summary>
    internal static string FreeName(string folder, DateTime when, Func<string, bool>? exists = null)
    {
        exists ??= File.Exists;
        var stem = "Screenshot_" + when.ToString("yyyyMMdd_HHmmss", System.Globalization.CultureInfo.InvariantCulture);
        var path = Path.Combine(folder, stem + ".png");
        for (var copy = 2; exists(path); copy++)
            path = Path.Combine(folder, $"{stem}_{copy}.png");
        return path;
    }
}
