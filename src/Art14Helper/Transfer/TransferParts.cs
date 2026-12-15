namespace Art14Helper;

/// <summary>A small rounded label with a colored dot: "Waiting for the phone…", "Phone connected".</summary>
internal sealed class StatusPillPart(float scale) : Part
{
    internal string Text { get; set; } = "";

    internal bool Good { get; set; }

    private int S(float value) => (int)Math.Round(value * scale);

    /// <summary>The width the pill needs for its text.</summary>
    internal int Width => UiFont.Text(13, scale).Measure(Text).Width + S(36);

    internal override int HeightFor(int width) => S(28);

    internal override void Paint(Canvas canvas)
    {
        if (Text.Length == 0)
            return;
        var width = Math.Min(Width, Bounds.Width);
        var box = new Rectangle(Bounds.X, Bounds.Y + (Bounds.Height - S(28)) / 2, width, S(28));
        canvas.Fill(box, FluentTheme.Card, S(14));
        canvas.Outline(box, FluentTheme.Divider, S(14));
        var dot = S(8);
        canvas.Circle(new RectangleF(box.X + S(12), box.Y + (box.Height - dot) / 2f, dot, dot), Good ? FluentTheme.Success : FluentTheme.TextTertiary);
        canvas.Text(Text, UiFont.Text(13, scale), new Rectangle(box.X + S(26), box.Y, box.Width - S(34), box.Height), FluentTheme.TextSecondary,
            TextLayout.Middle | TextLayout.Ellipsis);
    }
}

/// <summary>The QR code on its white square inside a card, with a caption under it.</summary>
internal sealed class QrCardPart(string? text, string caption, float scale) : Part
{
    private readonly bool[,]? _modules = text is null ? null : QrCode.Encode(text);

    private int S(float value) => (int)Math.Round(value * scale);

    internal override int HeightFor(int width) => caption.Length == 0 ? width : width + S(44);

    internal override void Paint(Canvas canvas)
    {
        canvas.Fill(Bounds, FluentTheme.Card, S(8));
        canvas.Outline(Bounds, FluentTheme.Stroke, S(8));
        var inner = Bounds.Width - S(32);
        var square = new Rectangle(Bounds.X + S(16), Bounds.Y + S(16), inner, inner);
        if (_modules is not null)
        {
            var count = _modules.GetLength(0) + 8;   // four light modules around it
            var module = Math.Max(1, inner / count);
            var side = module * count;
            var x0 = square.X + (inner - side) / 2;
            var y0 = square.Y + (inner - side) / 2;
            canvas.Fill(new Rectangle(x0, y0, side, side), Color.White, S(6));   // QR readers want dark on light, in dark mode too
            for (var row = 0; row < _modules.GetLength(0); row++)
                for (var column = 0; column < _modules.GetLength(1); column++)
                    if (_modules[row, column])
                        canvas.Fill(new Rectangle(x0 + (column + 4) * module, y0 + (row + 4) * module, module, module), Color.Black);
        }
        canvas.Text(caption, UiFont.Text(13, scale), new Rectangle(Bounds.X + S(8), square.Bottom + S(6), Bounds.Width - S(16), S(28)),
            FluentTheme.TextSecondary, TextLayout.Center | TextLayout.Middle | TextLayout.Ellipsis);
    }
}

/// <summary>One line with an icon, a text and a link on the right ("Received: 3 files · Open folder").</summary>
internal sealed class LinkLinePart(string glyph, string action, Action onAction, float scale) : Part
{
    private bool _hover;

    internal string Text { get; set; } = "";

    private int S(float value) => (int)Math.Round(value * scale);

    private Rectangle ActionBounds
    {
        get
        {
            var width = UiFont.Text(13, scale).Measure(action).Width + S(20);
            return new Rectangle(Bounds.Right - width, Bounds.Y + (Bounds.Height - S(28)) / 2, width, S(28));
        }
    }

    internal override int HeightFor(int width) => S(32);

    internal override bool IsClickable(Point at) => ActionBounds.Contains(at);

    internal override int FocusStops => 1;

    internal override Rectangle FocusBounds(int stop) => ActionBounds;

    internal override void Activate(int stop) => onAction();

    internal override void Hover(Point? at)
    {
        var over = at is { } point && ActionBounds.Contains(point);
        if (over == _hover)
            return;
        _hover = over;
        Redraw();
    }

    internal override void Release(Point at, bool click)
    {
        if (click && ActionBounds.Contains(at))
            onAction();
    }

    internal override void Paint(Canvas canvas)
    {
        canvas.Text(glyph, UiFont.Icons(14, scale), new Rectangle(Bounds.X, Bounds.Y, S(20), Bounds.Height), FluentTheme.TextSecondary,
            TextLayout.Center | TextLayout.Middle);
        var button = ActionBounds;
        canvas.Text(Text, UiFont.Text(13, scale), new Rectangle(Bounds.X + S(28), Bounds.Y, button.Left - Bounds.X - S(36), Bounds.Height),
            FluentTheme.TextSecondary, TextLayout.Middle | TextLayout.Ellipsis);
        if (_hover)
            canvas.Fill(button, FluentTheme.AccentFill, S(4));
        canvas.Text(action, UiFont.Text(13, scale), button, FluentTheme.Accent, TextLayout.Center | TextLayout.Middle);
    }
}


/// <summary>One transfer in the timeline: a file, which way it went, and where it stands.</summary>
internal sealed class TransferEntry(string name, bool toPhone, string status)
{
    internal string Name { get; } = name;

    internal bool ToPhone { get; } = toPhone;

    internal string Status { get; set; } = status;
}

/// <summary>
/// Everything that went either way, newest first, in one card: an arrow (up to the phone,
/// down from it), the file name and where it stands. Empty, it says how to start.
/// </summary>
internal sealed class TimelinePart(string emptyText, float scale) : Part
{
    internal IReadOnlyList<TransferEntry> Entries { get; set; } = [];

    private int S(float value) => (int)Math.Round(value * scale);

    private int RowHeight => S(44);

    internal override int HeightFor(int width) => S(16) + 5 * RowHeight;

    internal override void Paint(Canvas canvas)
    {
        canvas.Fill(Bounds, FluentTheme.Card, S(8));
        canvas.Outline(Bounds, FluentTheme.Stroke, S(8));
        if (Entries.Count == 0)
        {
            var font = UiFont.Text(14, scale);
            var inner = Rectangle.Inflate(Bounds, -S(24), 0);
            var height = font.Measure(emptyText, inner.Width).Height;
            canvas.Text(emptyText, font, new Rectangle(inner.X, Bounds.Y + (Bounds.Height - height) / 2, inner.Width, height + S(2)),
                FluentTheme.TextTertiary, TextLayout.Center | TextLayout.Wrap);
            return;
        }

        var fits = Math.Max(1, (Bounds.Height - S(16)) / RowHeight);
        var newest = Entries.Reverse().Take(fits).ToList();
        for (var i = 0; i < newest.Count; i++)
        {
            var entry = newest[i];
            var row = new Rectangle(Bounds.X + S(14), Bounds.Y + S(8) + i * RowHeight, Bounds.Width - S(28), RowHeight);
            if (i > 0)
                canvas.Line(row.X, row.Y, row.Right, row.Y, FluentTheme.Divider);
            var circle = new RectangleF(row.X, row.Y + (row.Height - S(28)) / 2f, S(28), S(28));
            canvas.Circle(circle, FluentTheme.AccentFill);
            canvas.Text(entry.ToPhone ? "" : "", UiFont.Icons(13, scale), Rectangle.Round(circle), FluentTheme.Accent,
                TextLayout.Center | TextLayout.Middle);   // up to the phone, down from it
            var statusWidth = Math.Min(UiFont.Text(13, scale).Measure(entry.Status).Width, row.Width / 2);
            canvas.Text(entry.Name, UiFont.Text(14, scale), new Rectangle(row.X + S(40), row.Y, row.Width - S(52) - statusWidth, row.Height),
                FluentTheme.Text, TextLayout.Middle | TextLayout.Ellipsis);
            canvas.Text(entry.Status, UiFont.Text(13, scale), new Rectangle(row.Right - statusWidth, row.Y, statusWidth, row.Height),
                FluentTheme.TextSecondary, TextLayout.Middle | TextLayout.Right | TextLayout.Ellipsis);
        }
        if (Entries.Count > newest.Count)
            canvas.Text($"+{Entries.Count - newest.Count}", UiFont.Text(12, scale),
                new Rectangle(Bounds.X, Bounds.Bottom - S(18), Bounds.Width - S(14), S(16)), FluentTheme.TextTertiary, TextLayout.Right | TextLayout.Middle);
    }
}

/// <summary>A dashed place to drop files, with a link to choose them instead.</summary>
internal sealed class DropZonePart(string text, string action, Action onAction, float scale) : Part
{
    private bool _hover;

    private int S(float value) => (int)Math.Round(value * scale);

    private Rectangle ActionBounds
    {
        get
        {
            var width = UiFont.Text(13, scale).Measure(action).Width + S(20);
            return new Rectangle(Bounds.X + (Bounds.Width - width) / 2, Bounds.Y + S(40), width, S(28));
        }
    }

    internal override int HeightFor(int width) => S(80);

    internal override bool IsClickable(Point at) => ActionBounds.Contains(at);

    internal override int FocusStops => 1;

    internal override Rectangle FocusBounds(int stop) => ActionBounds;

    internal override void Activate(int stop) => onAction();

    internal override void Hover(Point? at)
    {
        var over = at is { } point && ActionBounds.Contains(point);
        if (over == _hover)
            return;
        _hover = over;
        Redraw();
    }

    internal override void Release(Point at, bool click)
    {
        if (click && ActionBounds.Contains(at))
            onAction();
    }

    internal override void Paint(Canvas canvas)
    {
        canvas.DashedOutline(Bounds, FluentTheme.ControlStroke, S(8), Math.Max(1f, scale));
        canvas.Text("  " + text, UiFont.Text(14, scale), new Rectangle(Bounds.X + S(12), Bounds.Y + S(10), Bounds.Width - S(24), S(28)),
            FluentTheme.TextSecondary, TextLayout.Center | TextLayout.Middle | TextLayout.Ellipsis);
        var button = ActionBounds;
        if (_hover)
            canvas.Fill(button, FluentTheme.AccentFill, S(4));
        canvas.Text(action, UiFont.Text(13, scale), button, FluentTheme.Accent, TextLayout.Center | TextLayout.Middle);
    }
}
