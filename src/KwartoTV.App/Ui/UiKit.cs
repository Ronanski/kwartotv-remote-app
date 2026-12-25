using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KwartoTV.Core;

namespace KwartoTV.App.Ui;

/// <summary>
/// Builds the cards and rows used on the Home, Library and Settings screens, from one set of measures so everything
/// lines up: 64 px page margins, 16:9 cards 288 × 162 with 20 px between them, and one type scale (display 44,
/// heading 22, body 18, caption 15). Text is sentence case; icons come from one icon font.
/// </summary>
public static class UiKit
{
    public const double CardW = 288, CardH = 162;
    /// <summary>The left and right margin of every page and of the top bar.</summary>
    public const double PageX = 64;

    /// <summary>The icon font (Segoe Fluent Icons on Windows 11, Segoe MDL2 Assets on Windows 10).</summary>
    public static FontFamily IconFont => (FontFamily)Application.Current.FindResource("IconFont");
    public static FontFamily DisplayFont => (FontFamily)Application.Current.FindResource("DisplayFont");

    // A few icons of the icon font, by name.
    public const string IconTv = "\uE7F4", IconPlay = "\uE768", IconLibrary = "\uE8F1", IconGlobe = "\uE774", IconApps = "\uE71D", IconSearch = "\uE721",
        IconDownload = "\uE896", IconStop = "\uE71A", IconStar = "\uE734", IconPhone = "\uE8EA", IconAdd = "\uE710";

    /// <summary>An icon of the icon font, as text.</summary>
    public static TextBlock Icon(string glyph, double size = 20) => new() { Text = glyph, FontFamily = IconFont, FontSize = size, VerticalAlignment = VerticalAlignment.Center };

    public static Brush B(string key) => (Brush)Application.Current.FindResource(key);

    /// <summary>A focusable card. [key] identifies it across redraws (default: [name]) so the selection stays on it.</summary>
    public static Button Tile(double w, double h, UIElement content, Action onClick, string name, string? key = null)
    {
        var b = new Button { Width = w, Height = h, Content = content, Style = (Style)Application.Current.FindResource("Tile"), RenderTransform = new ScaleTransform(1, 1), Tag = key ?? name };
        System.Windows.Automation.AutomationProperties.SetName(b, name);
        b.Click += (_, _) => onClick();
        return b;
    }

    public static TextBlock Heading(string text) => new()
    {
        Text = text, FontFamily = DisplayFont, FontSize = 22, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 36, 0, 12),
    };

    public static TextBlock Dimmed(string text, double size = 17) =>
        new() { Text = text, FontSize = size, Foreground = B("Dim"), TextWrapping = TextWrapping.Wrap, LineHeight = size * 1.45 };

    /// <summary>A heading plus one horizontal strip of cards. Left/Right moves inside it, Up/Down moves between strips.</summary>
    public static StackPanel Row(string title, IEnumerable<UIElement> tiles)
    {
        // room around the cards for the selected one, which grows: on the strip, as a scroller cuts at its own padding
        var strip = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(14, 12, 14, 16) };
        SmoothScroll.Attach(strip);
        foreach (var t in tiles) strip.Children.Add(t);
        var scroll = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = strip,
            Margin = new Thickness(-14, -6, -14, 0),
            Focusable = false,
        };
        var panel = new StackPanel();
        panel.Children.Add(Heading(title));
        panel.Children.Add(scroll);
        return panel;
    }

    public static Color Hue(string seed)
    {
        int h = 17;
        foreach (var c in seed) h = h * 31 + c;
        var rnd = new Random(h);
        double hue = rnd.NextDouble() * 360;
        return FromHsl(hue, 0.45, 0.28);
    }

    private static Color FromHsl(double h, double s, double l)
    {
        double c = (1 - Math.Abs(2 * l - 1)) * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = l - c / 2;
        (double r, double g, double b) = h switch { < 60 => (c, x, 0d), < 120 => (x, c, 0d), < 180 => (0d, c, x), < 240 => (0d, x, c), < 300 => (x, 0d, c), _ => (c, 0d, x) };
        return Color.FromRgb((byte)((r + m) * 255), (byte)((g + m) * 255), (byte)((b + m) * 255));
    }

    public static FrameworkElement ChannelCard(Channel ch, int number, bool favorite)
    {
        var g = new Grid { Background = new LinearGradientBrush(Hue(ch.Name), Hue(ch.Name + "x"), 45) };
        var name = new TextBlock
        {
            Text = ch.Name, FontSize = 18, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(16, 0, 16, 12), TextWrapping = TextWrapping.NoWrap,
        };
        var initial = new TextBlock
        {
            Text = ch.Name.Length > 0 ? ch.Name[..1].ToUpperInvariant() : "?", FontSize = 64, FontWeight = FontWeights.Bold,
            Opacity = 0.35, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -20, 0, 0),
        };
        g.Children.Add(initial);
        if (ch.LogoUrl is { } logo && Uri.TryCreate(logo, UriKind.Absolute, out var u) && u.Scheme is "http" or "https")
        {
            var img = new Image { Margin = new Thickness(36, 18, 36, 46), Stretch = Stretch.Uniform };
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit(); bmp.UriSource = u; bmp.DecodePixelWidth = 260; bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.EndInit();
                bmp.DownloadCompleted += (_, _) => initial.Visibility = Visibility.Collapsed;
                img.Source = bmp;
            }
            catch { }
            g.Children.Add(img);
        }
        g.Children.Add(new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(0xB0, 0, 0, 0)), CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 1, 8, 2),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(12),
            Child = new TextBlock { Text = number.ToString(), FontSize = 15, FontWeight = FontWeights.SemiBold },
        });
        if (favorite)
            g.Children.Add(new TextBlock { Text = "★", FontSize = 18, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 12, 14, 0) });
        g.Children.Add(new Border { Background = new LinearGradientBrush(Colors.Transparent, Color.FromArgb(0xCC, 0, 0, 0), 90), Height = 54, VerticalAlignment = VerticalAlignment.Bottom, IsHitTestVisible = false });
        g.Children.Add(name);
        return g;
    }

    /// <summary>
    /// An app card: its icon in the middle on the app's own colour, its name (and a short line) at the bottom left, the
    /// same place on every card. [glyph] is an icon of the icon font, or a plain symbol or letter.
    /// </summary>
    public static FrameworkElement AppCard(string title, string glyph, Color from, Color to, string? caption = null, Brush? glyphColor = null)
    {
        var g = new Grid { Background = from == to ? new SolidColorBrush(from) : new LinearGradientBrush(from, to, 35) };
        var isIcon = glyph.Length == 1 && glyph[0] >= '\uE000' && glyph[0] <= '\uF8FF';
        g.Children.Add(new TextBlock
        {
            Text = glyph, FontSize = isIcon ? 40 : 46, FontWeight = isIcon ? FontWeights.Normal : FontWeights.Bold,
            FontFamily = isIcon ? IconFont : new FontFamily("Segoe UI Variable Display, Segoe UI, Segoe UI Symbol"),
            Foreground = glyphColor ?? Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 0, caption is null ? 22 : 34),
        });
        var label = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(16, 0, 16, 12) };
        label.Children.Add(new TextBlock { Text = title, FontSize = 18, FontWeight = FontWeights.SemiBold });
        if (caption is not null) label.Children.Add(new TextBlock { Text = caption, FontSize = 14, Foreground = new SolidColorBrush(Color.FromArgb(0xB8, 0xFF, 0xFF, 0xFF)) });
        g.Children.Add(label);
        return g;
    }

    public static Button ActionButton(string text, Action onClick, bool danger = false)
    {
        var b = new Button { Content = new TextBlock { Text = text, FontSize = 17 }, Style = (Style)Application.Current.FindResource("Pill"), Margin = new Thickness(0, 0, 12, 12), Tag = danger ? "danger" : "action" };
        b.Click += (_, _) => onClick();
        return b;
    }
}
