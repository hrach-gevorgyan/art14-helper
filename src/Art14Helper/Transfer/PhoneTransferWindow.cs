using System.Runtime.InteropServices;

namespace Art14Helper;

/// <summary>
/// Phone transfer: a QR code the phone's camera opens as a page on this Wi-Fi, for sending
/// photos and files both ways without an app or an account. Until a phone connects the
/// window shows just the code; then it shows one timeline of what went either way, a place
/// to drop files for the phone, and where received files are. The transfer runs only while
/// this window is open: files from the phone go to Downloads\From phone, files for the phone
/// are read from where they are (nothing is copied).
/// </summary>
internal sealed partial class PhoneTransferWindow : PaintedWindow
{
    private const uint DropFiles = 0x0233, CopyData = 0x004A, CopyGlobalData = 0x0049;   // WM_*

    private readonly Surface _page;
    private readonly bool _tapAvailable;
    private readonly List<TransferEntry> _entries = [];
    private PhoneTransferServer? _server;
    private string? _problem;
    private bool _phoneSeen;
    private bool _showCode = true;
    // Code view
    private QrCardPart? _qr;
    private TextPart? _title;
    private TextPart? _hint;
    private TextPart? _ready;
    private TextPart? _privacy;
    private TextPart? _error;
    // List view
    private StatusPillPart? _pill;
    private LinkLinePart? _codeLink;
    private TimelinePart? _timeline;
    private DropZonePart? _drop;
    private LinkLinePart? _folder;
    private CardPart? _options;

    internal PhoneTransferWindow(bool tapAvailable)
    {
        _tapAvailable = tapAvailable;
        _page = AddSurface();
        var downloads = KnownFolders.Path(KnownFolders.Downloads)
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        TransferFirewall.Ensure();
        _server = PhoneTransferServer.Start(Path.Combine(downloads, T("From phone")), out _problem);
        if (_server is not null)
        {
            _server.PageOpened += () => UiThread.Post(PhoneConnected);
            _server.Received += path => UiThread.Post(() =>
            {
                _entries.Add(new TransferEntry(Path.GetFileName(path), toPhone: false, T("Received")));
                PhoneConnected();
                if (!IsForeground)
                    Popup.Show(PopupIcon.Done, T("File received from the phone"), Path.GetFileName(path));
            });
            _server.Downloaded += name => UiThread.Post(() =>
            {
                if (_entries.LastOrDefault(entry => entry.ToPhone && entry.Name == name) is { } entry)
                    entry.Status = T("Saved on the phone");
                Refresh();
            });
        }

        var (area, scale) = User32.MonitorAt(User32.CursorPosition);
        var size = new Size((int)(560 * scale), (int)((_tapAvailable ? 640 : 560) * scale));
        var bounds = new Rectangle(area.Left + (area.Width - size.Width) / 2, area.Top + (area.Height - size.Height) / 2, size.Width, size.Height);
        Open("Art14Helper.PhoneTransfer", T("Phone transfer"), User32.Caption | User32.SystemMenu | User32.MinimizeBox, bounds, scale);
        AcceptDroppedFiles();
        ShowAndActivate();
    }

    private void PhoneConnected()
    {
        var first = !_phoneSeen;
        _phoneSeen = true;
        if (first)
        {
            _showCode = false;   // the code did its job: show what's moving
            ScaleChanged();
        }
        else
            Refresh();
    }

    private bool IsForeground => User32.GetForegroundWindow() == Handle;

    /// <summary>
    /// In front of everything, after a phone tap. Windows keeps a background app from taking
    /// the foreground, and a tap isn't input on the laptop; but it is the user asking for this
    /// window, so it joins the foreground window's input for a moment, which Windows allows.
    /// </summary>
    internal void BringToFront()
    {
        if (!IsOpen)
            return;
        ShowAndActivate();
        if (IsForeground)
            return;
        var foreground = User32.GetForegroundWindow();
        var theirs = GetWindowThreadProcessId(foreground, IntPtr.Zero);
        var ours = GetCurrentThreadId();
        var attached = theirs != 0 && theirs != ours && AttachThreadInput(ours, theirs, 1) != 0;
        try
        {
            SetWindowPos(Handle, TopMost, 0, 0, 0, 0, NoMoveNoSize);   // over everything at once…
            SetWindowPos(Handle, NotTopMost, 0, 0, 0, 0, NoMoveNoSize);   // …without staying always on top
            BringWindowToTop(Handle);
            User32.SetForegroundWindow(Handle);
        }
        finally
        {
            if (attached)
                AttachThreadInput(ours, theirs, 0);
        }
    }

    private static readonly IntPtr TopMost = -1, NotTopMost = -2;
    private const uint NoMoveNoSize = 0x0001 | 0x0002;   // SWP_NOSIZE | SWP_NOMOVE

    [LibraryImport(Libraries.User32)]
    private static partial uint GetWindowThreadProcessId(IntPtr window, IntPtr process);

    [LibraryImport(Libraries.Kernel32)]
    private static partial uint GetCurrentThreadId();

    [LibraryImport(Libraries.User32)]
    private static partial int AttachThreadInput(uint from, uint to, int attach);

    [LibraryImport(Libraries.User32)]
    private static partial int BringWindowToTop(IntPtr window);

    [LibraryImport(Libraries.User32)]
    private static partial int SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    protected override void ScaleChanged()
    {
        _page.Clear();
        _qr = null; _title = _hint = _ready = _privacy = _error = null;
        _pill = null; _codeLink = null; _timeline = null; _drop = null; _folder = null;
        if (_server is null)
        {
            _page.Add(_title = new TextPart(T("Phone transfer"), UiFont.Strong(20, Scale), FluentTheme.Text));
            _page.Add(_error = new TextPart(_problem ?? "", UiFont.Text(14, Scale), FluentTheme.Danger, wrap: true));
        }
        else if (_showCode)
        {
            _page.Add(_qr = new QrCardPart(_server.Url, "", Scale));
            _page.Add(_title = new TextPart(T("Scan with your phone's camera"), UiFont.Strong(20, Scale), FluentTheme.Text));
            _page.Add(_hint = new TextPart(T("The phone and this laptop must be on the same Wi-Fi."), UiFont.Text(14, Scale), FluentTheme.TextSecondary));
            _page.Add(_ready = new TextPart("", UiFont.Text(13, Scale), FluentTheme.Accent));
            _page.Add(_privacy = new TextPart(T("Only a phone that scans this code can connect. The link ends when you close this window."),
                UiFont.Text(12, Scale), FluentTheme.TextTertiary, wrap: true));
            if (_phoneSeen)
                _page.Add(_codeLink = new LinkLinePart("", T("Back to the list"), () => ShowCode(false), Scale));
        }
        else
        {
            _page.Add(_pill = new StatusPillPart(Scale));
            _page.Add(_codeLink = new LinkLinePart("", T("Show the code"), () => ShowCode(true), Scale));
            _page.Add(_timeline = new TimelinePart(T("Nothing sent yet. Send from the phone, or drop files below."), Scale));
            _page.Add(_drop = new DropZonePart(T("Drop files here to send them to the phone"), T("Choose files…"), AddFiles, Scale));
            _page.Add(_folder = new LinkLinePart("", T("Open folder"), OpenFolder, Scale)
            {
                Text = T("Files from the phone are saved in Downloads\\From phone.")
            });
        }
        _options = _tapAvailable ? new CardPart(null, OptionRows(), Scale) : null;
        if (_options is not null)
            _page.Add(_options);
        Refresh();
    }

    private void ShowCode(bool show)
    {
        _showCode = show;
        ScaleChanged();
    }

    private List<RowSpec> OptionRows() =>
    [
        new RowSpec
        {
            Text = T("Open when a phone taps the palm rest"),
            Secondary = T("Touch the phone to the NFC mark next to the touchpad and this window opens."),
            Kind = RowKind.Toggle,
            Checked = AppSettings.PhoneTapOpensTransfer,
            OnClick = () =>
            {
                AppSettings.PhoneTapOpensTransfer = !AppSettings.PhoneTapOpensTransfer;
                if (_options is not null)
                    _options.Rows = OptionRows();
            }
        }
    ];

    private void Refresh()
    {
        if (_pill is not null)
        {
            _pill.Good = true;
            _pill.Text = T("Phone connected");
        }
        if (_timeline is not null)
            _timeline.Entries = [.. _entries];
        if (_ready is not null)
        {
            var waiting = _entries.Count(entry => entry.ToPhone);
            _ready.Text = waiting == 0 ? "" : T("{0} file(s) ready for the phone", waiting);
        }
        Layout();
        Invalidate();
    }

    protected override void Layout()
    {
        var client = ClientSize;
        _page.Area = new Rectangle(Point.Empty, client);
        var left = S(28);
        var width = client.Width - 2 * left;
        var y = S(24);
        void Centered(TextPart? part, int height, int gap)
        {
            if (part is null)
                return;
            part.Bounds = new Rectangle(left, y, width, height);
            y += height + gap;
        }

        if (_error is not null)
        {
            Centered(_title, S(32), S(12));
            _error.Bounds = new Rectangle(left, y, width, _error.HeightFor(width));
            y = _error.Bounds.Bottom + S(20);
        }
        else if (_qr is not null)
        {
            var qr = S(240);
            _qr.Bounds = new Rectangle((client.Width - qr) / 2, y, qr, qr);
            y += qr + S(20);
            Centered(_title, S(30), S(2));
            Centered(_hint, S(22), S(6));
            Centered(_ready, (_ready?.Text.Length ?? 0) > 0 ? S(20) : 0, S(6));
            if (_privacy is not null)
            {
                var narrow = Math.Min(width, S(420));
                _privacy.Bounds = new Rectangle((client.Width - narrow) / 2, y, narrow, _privacy.HeightFor(narrow));
                y = _privacy.Bounds.Bottom + S(12);
            }
            if (_codeLink is not null)
            {
                var linkWidth = S(200);
                _codeLink.Bounds = new Rectangle((client.Width - linkWidth) / 2, y, linkWidth, _codeLink.HeightFor(linkWidth));
                y = _codeLink.Bounds.Bottom + S(8);
            }
            y += S(8);
        }
        else
        {
            if (_pill is not null)
                _pill.Bounds = new Rectangle(left, y, Math.Min(_pill.Width, width / 2), S(32));
            if (_codeLink is not null)
                _codeLink.Bounds = new Rectangle(left + width / 2, y, width / 2, S(32));
            y += S(44);
            if (_timeline is not null)
            {
                _timeline.Bounds = new Rectangle(left, y, width, _timeline.HeightFor(width));
                y = _timeline.Bounds.Bottom + S(12);
            }
            if (_drop is not null)
            {
                _drop.Bounds = new Rectangle(left, y, width, _drop.HeightFor(width));
                y = _drop.Bounds.Bottom + S(8);
            }
            if (_folder is not null)
            {
                _folder.Bounds = new Rectangle(left, y, width, _folder.HeightFor(width));
                y = _folder.Bounds.Bottom + S(16);
            }
        }
        if (_options is not null)
        {
            _options.Bounds = new Rectangle(left, y, width, _options.HeightFor(width));
            y = _options.Bounds.Bottom + S(24);
        }

        // Taller content than the window (a larger font, a longer translation): grow, keeping the top.
        if (client.Height < y && User32.WindowBounds(Handle) is { IsEmpty: false } window)
            User32.Move(Handle, new Rectangle(window.X, window.Y, window.Width, window.Height + y - client.Height));
    }

    protected override bool KeyPressed(int key)
    {
        if (key != User32.KeyEscape)
            return false;
        Close();
        return true;
    }

    private void AddFiles() => Offer(CommonDialogs.AskForFiles(Handle, T("Send to the phone")));

    private void Offer(IReadOnlyCollection<string> files)
    {
        if (_server is null || files.Count == 0)
            return;
        _server.Offer(files);
        foreach (var file in files.Where(File.Exists))
            _entries.Add(new TransferEntry(Path.GetFileName(file), toPhone: true, T("Ready on the phone")));
        Refresh();
    }

    private void OpenFolder()
    {
        if (_server is null)
            return;
        Directory.CreateDirectory(_server.ReceiveFolder);
        Shell.Open(_server.ReceiveFolder);
    }

    // ---- Drag and drop ----

    /// <summary>
    /// Files dropped from Explorer. The app runs with admin rights and Explorer without, so
    /// Windows filters the drop messages unless the window lets them through.
    /// </summary>
    private void AcceptDroppedFiles()
    {
        foreach (var message in new[] { DropFiles, CopyData, CopyGlobalData })
            ChangeWindowMessageFilterEx(Handle, message, 1, IntPtr.Zero);
        DragAcceptFiles(Handle, 1);
    }

    protected override unsafe nint? Receive(uint message, nint wParam, nint lParam)
    {
        if (message == DropFiles)
        {
            var files = new List<string>();
            var count = DragQueryFileW(wParam, uint.MaxValue, null, 0);
            for (uint i = 0; i < count; i++)
            {
                var length = DragQueryFileW(wParam, i, null, 0);
                var buffer = new char[length + 1];
                fixed (char* text = buffer)
                    DragQueryFileW(wParam, i, text, (uint)buffer.Length);
                var path = new string(buffer, 0, (int)length);
                if (File.Exists(path))
                    files.Add(path);
            }
            DragFinish(wParam);
            Offer(files);
            return 0;
        }
        if (message == WindowMessage.Destroy)
        {
            _server?.Dispose();
            _server = null;
        }
        return base.Receive(message, wParam, lParam);
    }

    [LibraryImport(Libraries.Shell32)]
    private static partial void DragAcceptFiles(IntPtr window, int accept);

    [LibraryImport(Libraries.Shell32)]
    private static unsafe partial uint DragQueryFileW(IntPtr drop, uint index, char* file, uint length);

    [LibraryImport(Libraries.Shell32)]
    private static partial void DragFinish(IntPtr drop);

    [LibraryImport(Libraries.User32)]
    private static partial int ChangeWindowMessageFilterEx(IntPtr window, uint message, uint action, IntPtr filter);
}
