namespace Art14Helper;

/// <summary>What the top row of keys does without Fn.</summary>
internal enum FnKeyMode
{
    /// <summary>F1-F12 work as F-keys (F5 reloads a page). BIOS value 1.</summary>
    Standard = 1,

    /// <summary>Keys change volume, brightness and so on (F5 = volume). BIOS value 2.</summary>
    Media = 2
}

/// <summary>
/// Fn lock. PC Manager (MBAMessageCenter.exe, OnRecvFnSet) calls BIOS WMI
/// with 0x10704 for standard keys and 0x20704 for media keys. Verified on the
/// Art 14: after 0x10704 F5 reloads the page, after 0x20704 F5 changes volume.
/// Tapping Fn switches the mode in firmware as well (LED on = standard).
/// </summary>
internal static class FnLockController
{
    private const ulong SetCommand = 0x0704;
    private const ulong ReadCommand = 0x0604;   // 04 06: AML GFRS, reads the EC's Fn state

    internal static void SetMode(FnKeyMode mode)
        => Bios.Run(SetCommand | ((ulong)mode << 16));

    /// <summary>
    /// What the top row does right now, also after a tap on Fn (which the firmware doesn't
    /// announce). Null without admin rights or when the BIOS doesn't answer.
    /// </summary>
    internal static FnKeyMode? ReadMode()
        => Bios.TryRun(ReadCommand, out var reply) ? FromReply(reply) : null;

    /// <summary>Reply byte 1: 1 standard F-keys, 2 media keys (the same values as the set command).</summary>
    internal static FnKeyMode? FromReply(byte[] reply) => Bios.Byte(reply, 1) switch
    {
        1 => FnKeyMode.Standard,
        2 => FnKeyMode.Media,
        _ => null
    };

    /// <summary>
    /// Takes the keyboard's real mode into the settings, so the menu shows the truth and the
    /// next start puts back what the user last chose, by key or in the app.
    /// </summary>
    internal static void Sync()
    {
        if (ReadMode() is { } mode && AppSettings.FnMode != mode)
        {
            Log.Info($"Fn lock is {mode} (switched with the Fn key)");
            AppSettings.FnMode = mode;
        }
    }
}
