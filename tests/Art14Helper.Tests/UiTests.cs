using Art14Helper.Ui;
using Xunit;

namespace Art14Helper.Tests;

/// <summary>Settings pages, theme colors and the tray menu's bookkeeping.</summary>
public class UiTests
{
    [Theory]
    [InlineData("Home · 40–70%", "Home")]
    [InlineData("Auto: max on charger, 60 Hz on battery", "Auto")]
    [InlineData("60 Hz", "60 Hz")]
    public void QuickSettingsShowTheShortName(string item, string shown) => Assert.Equal(shown, SettingsPages.ShortName(item));

    [Fact]
    public void ShadeMovesTowardWhiteOrBlack()
    {
        var gray = Color.FromArgb(100, 100, 100);
        Assert.Equal(Color.FromArgb(255, 255, 255).ToArgb(), FluentTheme.Shade(gray, 1f).ToArgb());
        Assert.Equal(Color.FromArgb(0, 0, 0).ToArgb(), FluentTheme.Shade(gray, -1f).ToArgb());
        Assert.Equal(Color.FromArgb(116, 116, 116).ToArgb(), FluentTheme.Shade(gray, 0.1f).ToArgb());
    }

    [Fact]
    public void BatteryHealthIsFullChargeOverDesign()
        => Assert.Equal(102, new Art14Helper.Native.BatteryHealth(59673, 61104, 2).Percent);

    [Theory]
    [InlineData(61104, "100%+")]   // new, above its rating
    [InlineData(59673, "100%")]
    [InlineData(50000, "84%")]
    public void HealthAboveTheRatingShowsAs100Plus(int full, string shown)
        => Assert.Equal(shown, new Art14Helper.Native.BatteryHealth(59673, full, 2).Shown);

    [Fact]
    public void EachHardwareTileShowsItsOwnDetail()
    {
        var tiles = new StatusTilesPart(1f)
        {
            Tiles = [new StatusTile("a", "A", "1"), new StatusTile("b", "B", "2", "second"), new StatusTile("c", "C", "3", "third")],
            Bounds = new Rectangle(0, 0, 300, 84)
        };
        Assert.Null(tiles.Tip(new Point(50, 40)));
        Assert.Equal("second", tiles.Tip(new Point(150, 40)));
        Assert.Equal("third", tiles.Tip(new Point(299, 40)));
    }

    [Fact]
    public void LongDescriptionsWrapInsteadOfBeingCut()
    {
        static int Height(string text, int width) => new CardPart(null, [new RowSpec { Text = "Row", Secondary = text }], 1f).HeightFor(width);
        var longText = string.Join(' ', Enumerable.Repeat("words that need room", 12));
        Assert.Equal(Height("Short", 600), Height("Short", 300));
        Assert.True(Height(longText, 400) > Height("Short", 400));
        Assert.True(Height(longText, 300) >= Height(longText, 900));
        Assert.Equal(Height(longText, 100), Height(longText, 120));   // capped at three lines, then a tooltip
    }

    [Fact]
    public void HomeFindsTheGroupsTheMenusReallyHave()
    {
        var menu = new MenuModel();
        KeyboardLightMenu.Build(menu.AddSubMenu("Keyboard", "Backlight level, and when it turns off."));
        var pages = new SettingsPages(_ => { }, _ => { }, () => true, () => { },
            new DriversPage(() => Task.FromResult<IReadOnlyList<DriverComponent>>([])));
        pages.From(menu);
        Assert.Contains(pages.QuickSettings(), tile => tile.Title == "Keyboard light");
    }

    [Fact]
    public void TrayMenuFindsDescriptionsByIdAndPosition()
    {
        using var menu = new TrayMenu();
        menu.AddItem("Settings", () => { });
        menu.AddSeparator();
        var sub = menu.AddSubMenu("Keyboard", "Backlight level");
        var id = sub.AddItem("Auto", () => { }, tooltip: "Follows the room's light");

        Assert.Equal("Backlight level", menu.TipFor(menu.Handle, 2, isSubMenu: true));
        Assert.Equal("Follows the room's light", menu.TipFor(IntPtr.Zero, id, isSubMenu: false));
        Assert.Null(menu.TipFor(menu.Handle, 0, isSubMenu: true));
    }
}

public class QrCodeTests
{
    [Theory]
    [InlineData(0, 0, 0b101010000010010)]   // level M, mask 0: the standard's table
    [InlineData(1, 0, 0b111011111000100)]   // level L, mask 0
    public void FormatBitsMatchTheStandard(int level, int mask, int expected)
        => Assert.Equal(expected, Art14Helper.Ui.QrCode.FormatBits(level, mask));

    [Theory]
    [InlineData(1, 16)]
    [InlineData(2, 28)]
    [InlineData(3, 44)]
    [InlineData(4, 64)]
    [InlineData(5, 86)]
    [InlineData(10, 216)]
    public void DataCapacityAtLevelMMatchesTheStandard(int version, int codewords)
        => Assert.Equal(codewords, Art14Helper.Ui.QrCode.DataCodewords(version));

    [Theory]
    [InlineData(2, new[] { 6, 18 })]
    [InlineData(7, new[] { 6, 22, 38 })]
    [InlineData(10, new[] { 6, 28, 50 })]
    public void AlignmentPatternsSitWhereTheStandardSays(int version, int[] expected)
        => Assert.Equal(expected, Art14Helper.Ui.QrCode.AlignmentPositions(version));

    [Fact]
    public void ReedSolomonMatchesAKnownExample()
    {
        // The classic example: "HELLO WORLD" 1-M data codewords and their 10 error correction codewords.
        byte[] data = [32, 91, 11, 120, 209, 114, 220, 77, 67, 64, 236, 17, 236, 17, 236, 17];
        byte[] expected = [196, 35, 39, 119, 235, 215, 231, 226, 93, 23];
        var divisor = Art14Helper.Ui.QrCode.ReedSolomonDivisor(10);
        Assert.Equal(expected, Art14Helper.Ui.QrCode.ReedSolomonRemainder(data, divisor));
    }

    [Fact]
    public void ALinkFitsAndHasFinderPatterns()
    {
        var modules = Art14Helper.Ui.QrCode.Encode("http://192.168.100.200:54321/t/0123456789abcdef0123456789abcdef/");
        var size = modules.GetLength(0);
        Assert.True(size is >= 21 and <= 57 && (size - 17) % 4 == 0);
        foreach (var (x, y) in new[] { (0, 0), (size - 7, 0), (0, size - 7) })
        {
            Assert.True(modules[y, x] && modules[y + 6, x + 6] && modules[y + 3, x + 3]);   // corners and centre dark
            Assert.False(modules[y + 1, x + 1]);                                             // light ring
        }
        Assert.True(modules[size - 8, 8]);   // the always-dark module
    }
}
