using System.Diagnostics;

namespace Art14Helper;

// TrayApp: keys the BIOS reports as WMI events. They arrive on the WMI event thread, which
// every firmware event shares, so anything slow is moved to the thread pool.
internal sealed partial class TrayApp
{
    private void OnBiosKey(BiosKey key)
    {
        if (_disposed)
            return;
        switch (key)
        {
            case BiosKey.Microphone:
                // F7: the audio engine and the BIOS LED both take a moment.
                _ = Task.Run(() =>
                {
                    if (_micMute.Toggle() is { } muted)
                        AnnounceMicrophone(muted);
                });
                break;
            case BiosKey.Camera:
                // F8: a registry write, and on the first press the privileged task starting.
                _ = Task.Run(() =>
                {
                    if (!CameraSwitch.IsSupported())
                    {
                        Log.Info("F8: no HONOR camera driver, the camera switch does nothing here");
                        Popup.Show(PopupIcon.Warning, T("Camera switch not available"), T("Needs HONOR's camera driver"));
                    }
                    else if (CameraSwitch.Toggle() is { } off)
                        Popup.Show(off ? PopupIcon.CameraOff : PopupIcon.Camera, off ? T("Camera off") : T("Camera on"), off ? T("Apps see black") : null);
                });
                break;
            case BiosKey.ScreenSnip:
                _ = Task.Run(OpenScreenSnip);
                break;
            case BiosKey.F10:
                _ = Task.Run(() => HotkeyActions.Run(AppSettings.F10Action, AppSettings.F10Command));
                break;
            case BiosKey.F11:
                _ = Task.Run(() => HotkeyActions.Run(AppSettings.F11Action, AppSettings.F11Command));
                break;
        }
    }

    // The key's LED hides under the keyboard and silence is easy to miss, so say it on screen.
    private static void AnnounceMicrophone(bool muted)
    {
        if (muted)
            Popup.Show(PopupIcon.MicrophoneOff, T("Microphone off"), T("Muted for all apps"));
        else
            Popup.Show(PopupIcon.Microphone, T("Microphone on"));
    }

    // The snip key: the same area selection as Win+Shift+S.
    private static void OpenScreenSnip()
    {
        try
        {
            Process.Start(new ProcessStartInfo("ms-screenclip:") { UseShellExecute = true })?.Dispose();
        }
        catch (Exception exception)
        {
            Log.Error("Screen snip not opened", exception);
        }
    }

    // Fn+Space: the firmware changed the light itself and reports the new level.
    private void OnLightChanged(KeyboardLight level)
    {
        if (_disposed)
            return;
        // Stored first: the Auto service decides from the stored mode (a mode change also
        // resets the firmware's Auto brightness, so it must send its level again).
        KeyboardLights.FirmwareChanged();
        AppSettings.CurrentLight = level;
        AppSettings.ChosenLight = level;
        _autoBacklight.Refresh();
        // Dim and Bright as a level bar, like the brightness flyout; Off and Auto in words.
        if (level is KeyboardLight.Dim or KeyboardLight.Bright)
            Popup.Show(PopupIcon.KeyboardLight, T("Keyboard light"), level: level == KeyboardLight.Dim ? 0.5f : 1f);
        else
            Popup.Show(level == KeyboardLight.Off ? PopupIcon.KeyboardLightOff : PopupIcon.KeyboardLight, T("Keyboard light"), level == KeyboardLight.Off ? T("Off") : T("Auto"));
        RefreshSettingsSoon();
    }

    // The magnetic camera's storage slot. Taking it out shows nothing: attaching it, a moment
    // later, is what the user wants confirmed. Putting it away says so.
    private void OnCameraStowed(bool stored)
    {
        if (_disposed)
            return;
        Log.Info(stored ? "Camera put into its slot" : "Camera taken out of its slot");
        if (stored)
            Popup.Show(PopupIcon.CameraOff, T("Camera stored"));
    }

    private bool? _cameraShownFacingAway;

    // Attached on top of the screen. With the F8 privacy switch on, apps get black frames, which
    // looks like a broken camera: that goes first. The camera also reconnects by itself a moment
    // after being attached facing away; such a quick return shows nothing unless the direction changed.
    private void OnCameraConnected(bool? facingAway, bool turned)
    {
        if (_disposed)
            return;
        Log.Info($"Camera {(turned ? "reconnected" : "connected")}, facing {(facingAway switch { true => "away", false => "the user", null => "unknown" })}");
        if (turned && facingAway == _cameraShownFacingAway)
            return;
        _cameraShownFacingAway = facingAway;
        var facing = facingAway switch
        {
            true => T("Facing away from you"),
            false => T("Facing you"),
            null => null
        };
        _ = Task.Run(() =>   // a registry read, off the UI thread
        {
            var privacy = CameraSwitch.IsSupported() && CameraSwitch.IsOff();
            var title = turned ? T("Camera turned around") : T("Camera connected");
            Popup.Show(privacy ? PopupIcon.CameraOff : PopupIcon.Camera, title, privacy ? T("Privacy is on: press F8") : facing);
        });
    }

    // Taken off: the user is holding it, and "Camera stored" follows when it goes away. Logged only.
    private void OnCameraDisconnected()
    {
        if (_disposed)
            return;
        Log.Info("Camera disconnected");
        _cameraShownFacingAway = null;
    }

    // The firmware switches the touchpad itself; the event carries the result.
    private void OnTouchpadSwitched(bool enabled) => Popup.Show(enabled ? PopupIcon.Touchpad : PopupIcon.TouchpadOff, enabled ? T("Touchpad on") : T("Touchpad off"));
}
