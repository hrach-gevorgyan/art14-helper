using Xunit;

namespace Art14Helper.Tests;

/// <summary>Charge windows, keyboard light codes and BIOS key events.</summary>
public class FeatureTests
{
    // The feature enums are internal, so test data passes their names.

    [Theory]
    [InlineData("Home", 40, 70)]
    [InlineData("Office", 70, 90)]
    [InlineData("Travel", 95, 100)]
    [InlineData("Off", 0, 100)]
    public void ChargeLimitsRoundTripThroughTheirWindow(string name, int start, int end)
    {
        var limit = Enum.Parse<ChargeLimit>(name);
        Assert.Equal((start, end), ChargeLimits.Range(limit));
        Assert.Equal(limit, ChargeLimits.FromRange(start, end));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(50, 80)]
    [InlineData(40, null)]
    public void ForeignWindowsHaveNoLimit(int? start, int? end)
        => Assert.Null(ChargeLimits.FromRange(start, end));

    [Theory]
    [InlineData(0x02, "Off")]
    [InlineData(0x03, "Dim")]
    [InlineData(0x04, "Bright")]
    [InlineData(0x10, "Auto")]
    public void DecodesLightModeBytes(int code, string expected)
        => Assert.Equal(Enum.Parse<KeyboardLight>(expected), KeyboardLights.FromModeByte(code));

    [Fact]
    public void LightModeBytesRoundTrip()
    {
        foreach (var light in Enum.GetValues<KeyboardLight>())
            Assert.Equal(light, KeyboardLights.FromModeByte(KeyboardLights.ModeByte(light)));
        Assert.Null(KeyboardLights.FromModeByte(0x07));
        Assert.Null(KeyboardLights.FromModeByte(null));
    }

    [Theory]
    [InlineData(0x287u, "Microphone")]
    [InlineData(0x288u, "Camera")]
    [InlineData(0x28Au, "F10")]
    [InlineData(0x28Bu, "F11")]
    [InlineData(0x28Eu, "ScreenSnip")]
    public void MapsKeyCodes(uint code, string expected)
    {
        using var keys = new BiosKeys(() => false);
        BiosKey? seen = null;
        keys.KeyPressed += key => seen = key;
        keys.Dispatch(code);
        Assert.Equal(Enum.Parse<BiosKey>(expected), seen);
    }

    [Fact]
    public void ReportsTouchpadAndLightEvents()
    {
        var ignoreLight = false;
        using var keys = new BiosKeys(() => ignoreLight);
        var touchpad = new List<bool>();
        var lights = new List<KeyboardLight>();
        keys.TouchpadSwitched += touchpad.Add;
        keys.LightChanged += lights.Add;

        keys.Dispatch(0x283);
        keys.Dispatch(0x2A3);
        keys.Dispatch(0x2B3);
        ignoreLight = true;   // right after wake
        keys.Dispatch(0x2B1);

        Assert.Equal([true, false], touchpad);
        Assert.Equal([KeyboardLight.Bright], lights);
    }

    [Fact]
    public void ReportsCameraSlotChangesOnly()
    {
        using var keys = new BiosKeys(() => false);
        var stored = new List<bool>();
        keys.CameraStowed += stored.Add;

        keys.Dispatch(0x2E0);   // taken out of the slot
        keys.Dispatch(0x2E0);   // repeated: no change
        keys.Dispatch(0x2E2);   // turned to face the user: reported by the USB reconnect instead
        keys.Dispatch(0x2E1);   // put into the slot
        keys.Dispatch(0x2E1);   // re-announced: no change
        keys.Dispatch(0x2E0);

        Assert.Equal([false, true, false], stored);
    }

    [Theory]
    [InlineData(new byte[] { 0, 1, 0 }, false)]
    [InlineData(new byte[] { 0, 1, 1 }, true)]
    [InlineData(new byte[] { 0, 1, 7 }, null)]
    [InlineData(new byte[] { 0, 1 }, null)]
    public void CameraDirectionComesFromTheThirdReplyByte(byte[] reply, bool? facingAway)
        => Assert.Equal(facingAway, CameraWatch.FacingAwayFrom(reply));

    [Theory]
    [InlineData(@"\\?\USB#VID_3277&PID_00A8#6&1f756ef5&0&4#{a5dcbf10-6530-11d2-901f-00c04fb951ed}", true)]
    [InlineData(@"\\?\usb#vid_3277&pid_00a8#x#{a5dcbf10-6530-11d2-901f-00c04fb951ed}", true)]
    [InlineData(@"\\?\USB#VID_046D&PID_0825#y#{a5dcbf10-6530-11d2-901f-00c04fb951ed}", false)]
    public void RecognisesTheMagneticCamera(string path, bool expected)
        => Assert.Equal(expected, CameraWatch.IsCameraPath(path));

    [Fact]
    public void PopupAppearsVisibleFirstThenGlidesIntoPlace()
    {
        var (below, opacity) = Art14Helper.Ui.LayeredWindow.AppearFrame(16, 0);
        Assert.Equal((16, (byte)0), (below, opacity));                       // starts the full rise below, invisible

        (below, opacity) = Art14Helper.Ui.LayeredWindow.AppearFrame(16, Art14Helper.Ui.LayeredWindow.FadeInMs);
        Assert.Equal(255, opacity);                                          // fully visible early…
        Assert.InRange(below, 1, 3);                                         // …while still gliding the last pixels

        (below, opacity) = Art14Helper.Ui.LayeredWindow.AppearFrame(16, Art14Helper.Ui.LayeredWindow.RiseMs);
        Assert.Equal((0, (byte)255), (below, opacity));                      // at rest
        Assert.Equal((0, (byte)255), Art14Helper.Ui.LayeredWindow.AppearFrame(16, 5_000));   // a late timer overshoots nothing
    }

    [Fact]
    public void PopupSinksAsItFadesOut()
    {
        Assert.Equal((0, (byte)255), Art14Helper.Ui.LayeredWindow.LeaveFrame(16, 0));
        var (below, opacity) = Art14Helper.Ui.LayeredWindow.LeaveFrame(16, Art14Helper.Ui.LayeredWindow.FadeOutMs / 2);
        Assert.InRange(opacity, 200, 240);                                   // gentle at first
        Assert.InRange(below, 0, 2);
        Assert.Equal((8, (byte)0), Art14Helper.Ui.LayeredWindow.LeaveFrame(16, Art14Helper.Ui.LayeredWindow.FadeOutMs));   // half the rise, gone
    }

    [Fact]
    public void SpatialSoundIsFoundByItsDriversWithoutPcManagerSettings()
    {
        var store = Directory.CreateTempSubdirectory("art14-driverstore-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(store, "realtek.inf_amd64_0001"));
            Assert.False(SpatialAudioController.HasEffectDriver(store));
            Directory.CreateDirectory(Path.Combine(store, "HonorApoExtension.inf_amd64_3779e9856515d9ab"));
            Assert.True(SpatialAudioController.HasEffectDriver(store));
            Assert.False(SpatialAudioController.HasEffectDriver(Path.Combine(store, "missing")));
        }
        finally
        {
            Directory.Delete(store, recursive: true);
        }
    }

    [Fact]
    public void RepeatedPressesCountOncePerBurst()
    {
        using var keys = new BiosKeys(() => false);
        Assert.True(keys.IsFirstOfBurst(BiosKey.Camera, 1_000));
        Assert.False(keys.IsFirstOfBurst(BiosKey.Camera, 1_300));
        Assert.False(keys.IsFirstOfBurst(BiosKey.Camera, 1_650));   // still within 400 ms of the last repeat
        Assert.True(keys.IsFirstOfBurst(BiosKey.Camera, 2_100));
        Assert.True(keys.IsFirstOfBurst(BiosKey.Microphone, 2_150)); // each key has its own window
    }
}

public class TouchscreenTests
{
    private static readonly string[] Touch = [@"HID\VID_2808&PID_5662&REV_0001&Col01", "HID_DEVICE_UP:000D_U:0004", "HID_DEVICE"];
    private static readonly string[] Pen = [@"HID\VID_2808&PID_5662&REV_0001&Col02", "HID_DEVICE_UP:000D_U:0002", "HID_DEVICE"];

    [Theory]
    [InlineData("HID-совместимый сенсорный экран", @"HID\VID_2808&PID_5662&COL01\5&1", true, true)]    // translated name, other maker: by its hardware ID
    [InlineData("HID-compliant touch screen", @"HID\VID_1111&PID_2222&COL01\5&1", false, true)]       // English name
    [InlineData("HID-совместимый сенсорный экран", @"HID\FTSC1000&COL01\5&1", false, true)]          // the Art 14's touch screen
    [InlineData("HID-совместимое перо", @"HID\VID_2808&PID_5662&COL02\5&1", false, false)]            // the pen collection of the same panel
    public void RecognisesTouchScreensInAnyLanguage(string name, string instanceId, bool touchIds, bool expected)
        => Assert.Equal(expected, TouchscreenControl.IsTouchScreen(name, instanceId, () => touchIds ? Touch : Pen));
}

public class OtherModelTests
{
    [Fact]
    public void ConsoleToolOutputIsReadInTheConsoleCodePage()
    {
        Assert.Equal("", SystemTool.ConsoleText([]));
        Assert.Equal("Done.\r\n", SystemTool.ConsoleText("Done.\r\n"u8));
        // Whatever the console code page, every byte becomes one character (no UTF-8 replacement marks).
        var text = SystemTool.ConsoleText([0x8E, 0xE8, 0xA8, 0xA1, 0xAA, 0xA0]);   // "Ошибка" in code page 866
        Assert.Equal(6, text.Length);
        Assert.DoesNotContain('\uFFFD', text);
    }

    [Fact]
    public void ScreenshotPopupNamesTheRealFolder()
    {
        var pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Assert.Equal(@"In Pictures\Screenshots", KnuckleScreenshot.WhereShown(Path.Combine(pictures, "Screenshots")));
        Assert.Equal(@"In OneDrive\Pictures\Screenshots", KnuckleScreenshot.WhereShown(Path.Combine(profile, "OneDrive", "Pictures", "Screenshots")));
        Assert.Equal(@"In D:\Shots", KnuckleScreenshot.WhereShown(@"D:\Shots"));
    }
}

public class BiosSupportTests
{
    [Theory]
    [InlineData("MRA-XXX", true)]
    [InlineData(" mra-w5651 ", true)]
    [InlineData("BRI-721", false)]
    [InlineData("DRB-P", false)]
    [InlineData("HONOR", false)]
    [InlineData(null, false)]
    public void KnowsTheArt14ByItsModelName(string? product, bool expected)
        => Assert.Equal(expected, BiosSupport.IsArt14Model(product));

    [Theory]
    [InlineData(40, 70, true)]
    [InlineData(0, 100, true)]
    [InlineData(0, 0, true)]
    [InlineData(70, 40, false)]
    [InlineData(0, 255, false)]
    [InlineData(null, 70, false)]
    [InlineData(40, null, false)]
    public void TrustsOnlyAPlausibleChargeWindow(int? start, int? end, bool expected)
        => Assert.Equal(expected, BiosSupport.IsChargeWindow((start, end)));
}

public class SoundEngineTests
{
    private const string Awinic = @"SWD\DRIVERENUM\{6531BD29-0C76-40E1-AFC8-9C9E0432BFBF}#AWINICAPO&6&350B879B&0";
    private const string Honor = @"SWD\DRIVERENUM\{373017BC-6643-4157-8C5B-37E24F7CAA18}#HONORAPO&6&350B879B&0";
    private const string Realtek = @"SWD\DRIVERENUM\{C3A63EDD-2D27-4B66-B155-5E94B43D926A}#REALTEKAPO&6&350B879B&0";

    [Fact]
    public void PlaceholderDriversMeanNoEngine()
        => Assert.False(SpatialAudioController.EngineInstalled([(Awinic, "Microsoft"), (Honor, "Microsoft"), (Realtek, "Realtek")]));

    [Fact]
    public void ARealEffectDriverIsAnEngine()
        => Assert.True(SpatialAudioController.EngineInstalled([(Awinic, "Awinic"), (Honor, "Microsoft")]));

    [Fact]
    public void WithoutEffectComponentsTheSwitchStays()
        => Assert.True(SpatialAudioController.EngineInstalled([(Realtek, "Realtek")]));

    [Fact]
    public void AComponentWithoutDriverIsNoEngine()
        => Assert.False(SpatialAudioController.EngineInstalled([(Awinic, null)]));
}

public class CatalogDriverTests
{
    private static IReadOnlyCollection<string> Ids(params string[] ids) => ids;

    [Fact]
    public void APlaceholderComponentNeedsItsDriver()
    {
        var missing = CatalogDrivers.Missing(
        [
            (Ids(@"SWC\AWDZAPO", @"SWC\Generic"), "Microsoft"),
            (Ids(@"SWC\VEN_152D", @"SWC\Generic"), "Honor"),
            (Ids(@"SWC\VEN_152D", @"SWC\Generic"), "Microsoft")
        ]);
        Assert.Equal([@"SWC\AWDZAPO"], missing.Select(driver => driver.HardwareId));
    }

    [Fact]
    public void NothingIsMissingWithoutTheComponent()
        => Assert.Empty(CatalogDrivers.Missing([(Ids(@"SWC\VEN_10EC&AID_0001"), "Microsoft")]));

    [Fact]
    public void ADriverlessComponentNeedsItsDriver()
        => Assert.Single(CatalogDrivers.Missing([(Ids(@"SWC\VEN_152D"), null)]));

    [Fact]
    public void PinnedPackagesComeFromMicrosoftWithAChecksum()
    {
        foreach (var driver in CatalogDrivers.Known)
        {
            var url = new Uri(driver.Url);
            Assert.Equal(Uri.UriSchemeHttps, url.Scheme);
            Assert.Equal(CatalogDrivers.DownloadHost, url.Host);
            Assert.Matches("^[0-9a-f]{64}$", driver.Sha256);
            Assert.EndsWith(".inf", driver.Inf);
            Assert.True(driver.Size > 0);
        }
    }
}

public class FnLockReadTests
{
    [Theory]
    [InlineData(new byte[] { 0, 1 }, "Standard")]
    [InlineData(new byte[] { 0, 2 }, "Media")]
    [InlineData(new byte[] { 0, 0 }, null)]
    [InlineData(new byte[] { 0 }, null)]
    public void ReadsTheTopRowModeFromByteOne(byte[] reply, string? expected)
        => Assert.Equal(expected is null ? null : Enum.Parse<FnKeyMode>(expected), FnLockController.FromReply(reply));
}
