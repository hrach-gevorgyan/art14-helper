using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Art14Helper;

/// <summary>
/// A phone touching the palm rest's NFC spot. The spot is a tag the laptop reaches over I2C
/// through HONOR's driver (\\.\SPBNFCDRIVER); its "wait for a tap" request completes when a
/// phone's field powers the tag. Read-only: nothing is ever written to the tag. One thread
/// waits on it (no polling) and opens the device again when it goes away, for example in sleep.
/// </summary>
internal sealed partial class NfcTap : IDisposable
{
    private const string DevicePath = @"\\.\SPBNFCDRIVER";
    private const uint IoctlOpen = 0x04001C00, IoctlClose = 0x04001C04, IoctlWaitTap = 0x04001C20;
    private const uint GenericRead = 0x80000000, GenericWrite = 0x40000000, ShareReadWrite = 3, OpenExisting = 3, Overlapped = 0x40000000;
    private const int ErrorIoPending = 997, WaitTimeout = 258;
    private const long DebounceMs = 2000;   // one touch can wake the tag several times

    private readonly Action _onTap;
    private readonly ManualResetEvent _stopped = new(false);
    private readonly Lock _gate = new();
    private readonly Thread _thread;
    private SafeFileHandle? _device;
    private long _lastTap = -DebounceMs;

    internal NfcTap(Action onTap)
    {
        _onTap = onTap;
        _thread = new Thread(Run) { IsBackground = true, Name = "NFC tap" };
        _thread.Start();
    }

    /// <summary>Whether this laptop has HONOR's NFC tag driver.</summary>
    internal static bool IsPresent()
    {
        using var device = CreateFileW(DevicePath, GenericRead, ShareReadWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
        return !device.IsInvalid;
    }

    private void Run()
    {
        var logged = false;
        while (!_stopped.WaitOne(0))
        {
            var device = CreateFileW(DevicePath, GenericRead | GenericWrite, ShareReadWrite, IntPtr.Zero, OpenExisting, Overlapped, IntPtr.Zero);
            if (device.IsInvalid)
            {
                device.Dispose();
                if (!logged)
                    Log.Info($"NFC tap: device not available (error {Marshal.GetLastPInvokeError()}), trying again later");
                logged = true;
                _stopped.WaitOne(60_000);
                continue;
            }
            lock (_gate)
                _device = device;
            try
            {
                if (Request(device, IoctlOpen, 5000) != 0)
                {
                    _stopped.WaitOne(30_000);
                    continue;
                }
                Log.Info("NFC tap: listening");
                logged = false;
                while (!_stopped.WaitOne(0))
                {
                    var result = Request(device, IoctlWaitTap, uint.MaxValue);
                    if (result != 0)
                    {
                        if (!_stopped.WaitOne(0))
                            Log.Info($"NFC tap: wait ended with error {result}, opening again");
                        break;
                    }
                    var now = Environment.TickCount64;
                    if (now - Interlocked.Exchange(ref _lastTap, now) >= DebounceMs)
                    {
                        Log.Info("NFC tap: phone tapped");
                        _onTap();
                    }
                }
                Request(device, IoctlClose, 2000);
            }
            finally
            {
                lock (_gate)
                    _device = null;
                device.Dispose();
            }
            _stopped.WaitOne(3000);   // the device went away (sleep): a moment before opening it again
        }
    }

    /// <summary>Sends one request and waits for it; 0 when done, else the Win32 error.</summary>
    private static unsafe int Request(SafeFileHandle device, uint code, uint waitMs)
    {
        using var done = new ManualResetEvent(false);
        var overlapped = new NativeOverlapped { EventHandle = done.SafeWaitHandle.DangerousGetHandle() };
        if (DeviceIoControl(device, code, IntPtr.Zero, 0, IntPtr.Zero, 0, IntPtr.Zero, &overlapped) != 0)
            return 0;
        var error = Marshal.GetLastPInvokeError();
        if (error != ErrorIoPending)
            return error;
        if (GetOverlappedResultEx(device, &overlapped, out _, waitMs, 0) != 0)
            return 0;
        error = Marshal.GetLastPInvokeError();
        // Timed out or cancelled: the request must be finished before its OVERLAPPED goes away.
        CancelIoEx(device, &overlapped);
        GetOverlappedResultEx(device, &overlapped, out _, uint.MaxValue, 0);
        return error == WaitTimeout ? WaitTimeout : error;
    }

    public void Dispose()
    {
        _stopped.Set();
        lock (_gate)
        {
            if (_device is { IsInvalid: false } device)
                CancelIoEx(device, IntPtr.Zero);   // ends the pending wait
        }
        _thread.Join(3000);
        _stopped.Dispose();
    }

    [LibraryImport(Libraries.Kernel32, EntryPoint = "CreateFileW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

    [LibraryImport(Libraries.Kernel32, SetLastError = true)]
    private static unsafe partial int DeviceIoControl(SafeFileHandle device, uint code, IntPtr input, int inputLength, IntPtr output, int outputLength, IntPtr returned, NativeOverlapped* overlapped);

    [LibraryImport(Libraries.Kernel32, SetLastError = true)]
    private static unsafe partial int GetOverlappedResultEx(SafeFileHandle device, NativeOverlapped* overlapped, out int transferred, uint waitMs, int alertable);

    [LibraryImport(Libraries.Kernel32, SetLastError = true)]
    private static unsafe partial int CancelIoEx(SafeFileHandle device, NativeOverlapped* overlapped);

    [LibraryImport(Libraries.Kernel32, SetLastError = true)]
    private static partial int CancelIoEx(SafeFileHandle device, IntPtr overlapped);
}
