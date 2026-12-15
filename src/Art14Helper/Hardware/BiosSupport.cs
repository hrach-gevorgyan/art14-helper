namespace Art14Helper;

/// <summary>
/// Which BIOS features this laptop has. The Art 14 (MRA) is the model every command was measured
/// on, so there everything is assumed, as before. Another HONOR model is treated with care: a
/// feature appears only once the BIOS answered its read command with a value that makes sense,
/// and the app writes nothing to the BIOS or the screen colors until the user picks something.
/// </summary>
internal static class BiosSupport
{
    /// <summary>This laptop is the MagicBook Art 14 the app was made on.</summary>
    internal static bool IsArt14 { get; } = IsArt14Model(MachineProfile.ProductName);

    /// <summary>HONOR names the Art 14's models MRA-XXX (and variants like MRA-W5651).</summary>
    internal static bool IsArt14Model(string? product)
        => product?.Trim().StartsWith("MRA-", StringComparison.OrdinalIgnoreCase) == true;

    // -1 not known yet (no admin rights, or the BIOS interface not up yet), 0 no, 1 yes.
    private static volatile int _charge = -1, _light = -1;

    internal static bool ChargeLimit => IsArt14 || _charge == 1;

    internal static bool KeyboardLight => IsArt14 || _light == 1;

    /// <summary>
    /// Asks the BIOS (at start and after wake) about the features another model may lack. A
    /// feature found stays found; one not found is asked again next time, as the BIOS interface
    /// can come up late after boot.
    /// </summary>
    internal static void Probe()
    {
        if (IsArt14 || !Privileged.IsElevated || (_charge == 1 && _light == 1))
            return;
        var charge = ChargeLimits.Read();
        var light = KeyboardLights.ReadMode();
        var was = (_charge, _light);
        if (_charge != 1)
            _charge = IsChargeWindow(charge) ? 1 : 0;
        if (_light != 1)
            _light = light is not null ? 1 : 0;
        if (was != (_charge, _light))
            Log.Info($"Model {MachineProfile.ProductName} (not the Art 14): charge limit {Answer(_charge, charge)}, keyboard light {Answer(_light, light)}");
    }

    private static string Answer(int known, object? read) => known == 1 ? $"supported ({read})" : "not found";

    /// <summary>A charge window the EC could really hold: start and end as percentages, start not above end.</summary>
    internal static bool IsChargeWindow((int? Start, int? End) window)
        => window is ({ } start, { } end) && start >= 0 && end <= 100 && start <= end;
}
