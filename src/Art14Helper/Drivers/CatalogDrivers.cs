using System.Security.Cryptography;

namespace Art14Helper;

/// <summary>
/// One driver from Microsoft's Update Catalog that a clean Windows may lack. Pinned: the exact
/// file (its address on Microsoft's download server and its SHA-256) was checked on the Art 14,
/// so nothing is searched or guessed at install time.
/// </summary>
internal sealed record CatalogDriver(
    string Name,          // English, translated on screen (N-marked)
    string Purpose,       // English, translated on screen (N-marked)
    string HardwareId,    // the component it drives, e.g. SWC\AWDZAPO
    string Version,
    string Url,
    string Sha256,
    long Size,
    string Inf);          // the .inf in the package to install; others in it are left alone

/// <summary>
/// Drivers Windows Update can leave out after a clean install, from Microsoft's Update Catalog.
/// On the Art 14 it installs HONOR's audio extensions but may give their effect components
/// only Windows' generic placeholder driver: then spatial sound does nothing. Only for the
/// Art 14, as the packages carry tuning for its speakers.
/// </summary>
internal static class CatalogDrivers
{
    /// <summary>Microsoft's download server for catalog files; nothing else is fetched.</summary>
    internal const string DownloadHost = "catalog.s.download.windowsupdate.com";

    internal static readonly CatalogDriver[] Known =
    [
        new(N("Awinic sound effects"), N("Needed for spatial sound"), @"SWC\AWDZAPO", "9.0.620.72",
            "https://catalog.s.download.windowsupdate.com/d/msdownload/update/driver/drvs/2024/04/226b75e0-f7e2-4013-84a3-1eadc3856a05_69b5ee2d05067ef706060af91d6ac0335008fe69.cab",
            "07db35ef494c85450b33ce23f6658d484a925d22ab47c210d85f05c191e1b05f", 2_334_237, "AwinicSKTuneApo.inf"),
        new(N("HONOR sound effects"), N("Needed for spatial sound"), @"SWC\VEN_152D", "1.17.10.3",
            "https://catalog.s.download.windowsupdate.com/c/msdownload/update/driver/drvs/2024/04/4275a99d-4892-4696-811b-c41bc0dc8666_88bb982407a0e44e54f6810b76f091f63a910651.cab",
            "ebe81d256e9b7a22a48d528ee39c75a563bab5fed825e721cb3bc3fd27cd717c", 5_060_292, "HonorAlgoApo.inf")
    ];

    /// <summary>The known drivers this laptop needs now: their component is there with only a placeholder driver.</summary>
    internal static List<CatalogDriver> Missing()
    {
        if (!BiosSupport.IsArt14)
            return [];
        try
        {
            var components = Devices.ListPresent()
                .Where(device => device.InstanceId.StartsWith(@"SWD\", StringComparison.OrdinalIgnoreCase))
                .Select(device => ((IReadOnlyCollection<string>)Devices.HardwareIds(device.InstanceId), device.DriverProvider));
            return Missing(components);
        }
        catch (Exception exception)
        {
            Log.Error("Missing catalog drivers not checked", exception);
            return [];
        }
    }

    /// <summary>
    /// A driver is missing when a component with its hardware ID is present and none of them
    /// has a real driver: no driver at all, or Windows' generic one (provider Microsoft).
    /// </summary>
    internal static List<CatalogDriver> Missing(IEnumerable<(IReadOnlyCollection<string> HardwareIds, string? Provider)> components)
    {
        var list = components.ToList();
        return Known.Where(driver =>
        {
            var matching = list.Where(c => c.HardwareIds.Contains(driver.HardwareId, StringComparer.OrdinalIgnoreCase)).ToList();
            return matching.Count > 0 && matching.All(c => IsPlaceholder(c.Provider));
        }).ToList();
    }

    private static bool IsPlaceholder(string? provider)
        => string.IsNullOrWhiteSpace(provider) || provider.Contains("Microsoft", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Downloads the package from Microsoft, checks its SHA-256 and Microsoft's signature, unpacks
    /// it and installs its driver (through UAC when the app runs without admin rights).
    /// </summary>
    internal static async Task<DriverBackupResult> InstallAsync(CatalogDriver driver, IProgress<int>? progress, CancellationToken token)
    {
        var url = new Uri(driver.Url);
        if (url.Scheme != Uri.UriSchemeHttps || !url.Host.Equals(DownloadHost, StringComparison.OrdinalIgnoreCase))
            throw Shown(m => new InvalidDataException(m), N("This driver isn't on Microsoft's download server."));

        var work = AppFolders.NewWorkFolder("catalog");
        try
        {
            var inf = await PrepareAsync(driver, url, work, progress, token);
            var result = await DriverBackup.RestoreAsync(inf, token);
            if (result.Done)
                Log.Info($"Installed {driver.Name} {driver.Version} from Microsoft's catalog");
            return result;
        }
        finally
        {
            try
            {
                Directory.Delete(work, recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Log.Error("Catalog driver work folder not removed", exception);
            }
        }
    }

    /// <summary>Download, SHA-256, Microsoft's signature, unpack: the path of the .inf to install.</summary>
    internal static async Task<string> PrepareAsync(CatalogDriver driver, Uri url, string work, IProgress<int>? progress, CancellationToken token)
    {
        var cab = Path.Combine(work, "package.cab");
        Log.Info($"Downloading {driver.Name} {driver.Version} from {url.Host}");
        await DownloadAsync(url, cab, driver.Size, progress, token);

        await using (var file = File.OpenRead(cab))
        {
            var actual = Convert.ToHexString(await SHA256.HashDataAsync(file, token));
            if (!actual.Equals(driver.Sha256, StringComparison.OrdinalIgnoreCase))
                throw Shown(m => new InvalidDataException(m), N("The download is damaged: its SHA-256 differs from the checked one."));
        }
        if (!Authenticode.HasValidSignature(cab))
            throw Shown(m => new InvalidDataException(m), N("Windows doesn't trust this driver's signature, so it wasn't installed."));

        var files = Directory.CreateDirectory(Path.Combine(work, "files")).FullName;
        var unpack = SystemTool.Run("expand.exe", "-F:*", cab, files);
        var inf = Path.Combine(files, driver.Inf);
        if (unpack.ExitCode != 0 || !File.Exists(inf))
            throw Shown(m => new InvalidDataException(m), N("Windows couldn't unpack the driver: {0}"), unpack.Tail());
        return inf;
    }

    private static async Task DownloadAsync(Uri url, string path, long expected, IProgress<int>? progress, CancellationToken token)
    {
        using var response = await DriverHttp.Client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token);
        response.EnsureSuccessStatusCode();
        // Microsoft's server answers directly; a redirect elsewhere isn't followed into an install.
        if (response.RequestMessage?.RequestUri is { } final && !final.Host.Equals(DownloadHost, StringComparison.OrdinalIgnoreCase))
            throw Shown(m => new InvalidDataException(m), N("This driver isn't on Microsoft's download server."));
        await using var source = await response.Content.ReadAsStreamAsync(token);
        await using var target = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16, useAsync: true);
        var chunk = new byte[1 << 16];
        long received = 0;
        for (int count; (count = await source.ReadAsync(chunk, token)) > 0;)
        {
            await target.WriteAsync(chunk.AsMemory(0, count), token);
            received += count;
            progress?.Report((int)Math.Min(100, received * 100 / Math.Max(expected, 1)));
        }
    }
}
