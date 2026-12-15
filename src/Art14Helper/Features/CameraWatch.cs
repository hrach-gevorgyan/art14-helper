namespace Art14Helper;

/// <summary>
/// The magnetic camera on top of the screen. Attached, it is a USB camera (3277:00A8); taken
/// off, the device goes away. Turning it around while attached reconnects it in about a second,
/// so a removal is only believed when nothing comes back within <see cref="FlipWindowMs"/>: a
/// quick return is the camera turned, not unplugged. Which way it faces comes from the BIOS
/// (06 37: [status, out of the slot, facing away]). Runs on the UI thread.
/// </summary>
internal sealed class CameraWatch : IDisposable
{
    private const string CameraId = "VID_3277&PID_00A8";
    internal const int FlipWindowMs = 2500;

    private readonly UiTimer _removal;
    private bool _connected;

    /// <summary>Attached (or turned around: <c>turned</c> true); <c>facingAway</c> null when the BIOS didn't say.</summary>
    internal event Action<bool? /*facingAway*/, bool /*turned*/>? Connected;

    internal event Action? Disconnected;

    internal CameraWatch()
    {
        _removal = new UiTimer((uint)FlipWindowMs, () =>
        {
            _removal?.Stop();
            _connected = false;
            Disconnected?.Invoke();
        });
        _connected = IsPresent();
    }

    /// <summary>Whether a USB device path is the magnetic camera's.</summary>
    internal static bool IsCameraPath(string path) => path.Contains(CameraId, StringComparison.OrdinalIgnoreCase);

    private static bool IsPresent()
    {
        try
        {
            return Devices.ListPresent().Any(device => device.InstanceId.StartsWith(@"USB\" + CameraId + @"\", StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception exception)
        {
            Log.Error("Camera presence not read", exception);
            return false;
        }
    }

    /// <summary>A USB change for the camera's path.</summary>
    internal void Changed(bool arrived)
    {
        if (!arrived)
        {
            if (_connected)
                _removal.Start();   // gone for good only if it doesn't come straight back
            return;
        }
        var turned = _removal.Running;
        _removal.Stop();
        if (_connected && !turned)
            return;   // the same arrival reported twice
        _connected = true;
        _ = Task.Run(() =>
        {
            var facingAway = FacingAway();
            UiThread.Post(() => Connected?.Invoke(facingAway, turned));
        });
    }

    /// <summary>True when the lens faces away from the user (toward the back of the screen); null when unknown.</summary>
    internal static bool? FacingAway()
    {
        if (!Bios.TryRun(Bios.Command(0x06, 0x37), out var reply) || reply.Length < 3)
            return null;
        return FacingAwayFrom(reply);
    }

    /// <summary>The reply's third byte: 0 the lens faces the user, 1 it faces away.</summary>
    internal static bool? FacingAwayFrom(byte[] reply) => reply.Length >= 3 && reply[2] <= 1 ? reply[2] == 1 : null;

    public void Dispose() => _removal.Dispose();
}
