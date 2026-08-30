using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;

namespace SpotifyWidget.App.Theming;

/// <summary>
/// Colors for one of the two "Nocturne" design themes ("blood" / "grey"). Values are exact sRGB
/// conversions of the original design's OKLCH palette (via the OKLab/Björn Ottosson matrices) —
/// WPF has no native OKLCH support, so these are computed once rather than approximated by eye.
/// </summary>
public sealed class NocturneTheme
{
    public required string Name { get; init; }
    public required Brush CardBackground { get; init; }
    public required Brush Border { get; init; }
    public required Brush Accent { get; init; }
    public required Brush AccentDot { get; init; }
    public required Brush Heart { get; init; }
    public required Brush PlayIcon { get; init; }
    public required Brush Title { get; init; }
    public required Brush Artist { get; init; }
    public required Brush Vignette { get; init; }
    public required Brush ToggleSwatch { get; init; }
    public required Brush ArtOverlay { get; init; }

    public static readonly NocturneTheme Blood = new()
    {
        Name = "blood",
        CardBackground = Freeze(Color.FromRgb(0x00, 0x01, 0x01)),
        Border = Freeze(Color.FromArgb(0x66, 0x23, 0x17, 0x17)),
        Accent = Freeze(Color.FromRgb(0x9A, 0x27, 0x33)),
        AccentDot = Freeze(Color.FromRgb(0xCD, 0x5F, 0x5F)),
        Heart = Freeze(Color.FromArgb(0xCC, 0xC2, 0x5C, 0x5F)),
        PlayIcon = Freeze(Color.FromRgb(0x01, 0x03, 0x09)),
        Title = Freeze(Color.FromRgb(0xF0, 0xEE, 0xF0)),
        Artist = Freeze(Color.FromRgb(0x7C, 0x94, 0x9C)),
        Vignette = CreateVignette(Color.FromArgb(0x99, 0x00, 0x00, 0x00)),
        ToggleSwatch = CreateToggleSwatch(Color.FromRgb(0x9A, 0x27, 0x33)),
        ArtOverlay = CreateArtOverlay(Color.FromArgb(0x80, 0x28, 0x2E, 0x38), Color.FromArgb(0xBF, 0x00, 0x00, 0x01))
    };

    public static readonly NocturneTheme Grey = new()
    {
        Name = "grey",
        CardBackground = Freeze(Color.FromRgb(0x2C, 0x2E, 0x31)),
        Border = Freeze(Color.FromArgb(0x59, 0x77, 0x7A, 0x80)),
        Accent = Freeze(Color.FromRgb(0xBB, 0xBE, 0xC3)),
        AccentDot = Freeze(Color.FromRgb(0xE3, 0xE5, 0xE7)),
        Heart = Freeze(Color.FromArgb(0xD9, 0xA2, 0xA5, 0xAA)),
        PlayIcon = Freeze(Color.FromRgb(0x07, 0x09, 0x0D)),
        Title = Freeze(Color.FromRgb(0xF4, 0xF4, 0xF4)),
        Artist = Freeze(Color.FromRgb(0xB5, 0xB7, 0xBB)),
        Vignette = CreateVignette(Color.FromArgb(0x59, 0x00, 0x00, 0x00)),
        ToggleSwatch = CreateToggleSwatch(Color.FromRgb(0xCC, 0xCE, 0xD1)),
        ArtOverlay = CreateArtOverlay(Color.FromArgb(0x59, 0x7E, 0x80, 0x84), Color.FromArgb(0x8C, 0x19, 0x1B, 0x1D))
    };

    public static NocturneTheme FromName(string? name) => name == Blood.Name ? Blood : Grey;

    private static SolidColorBrush Freeze(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static RadialGradientBrush CreateVignette(Color edgeColor)
    {
        var brush = new RadialGradientBrush
        {
            Center = new System.Windows.Point(0.5, 0.4),
            GradientOrigin = new System.Windows.Point(0.5, 0.4),
            RadiusX = 0.7,
            RadiusY = 0.7
        };
        brush.GradientStops.Add(new GradientStop(Colors.Transparent, 0.35));
        brush.GradientStops.Add(new GradientStop(edgeColor, 1.0));
        brush.Freeze();
        return brush;
    }

    /// <summary>Half-and-half diagonal "switch" swatch used by the theme-toggle dot.</summary>
    private static LinearGradientBrush CreateToggleSwatch(Color themeColor)
    {
        var brush = new LinearGradientBrush { StartPoint = new System.Windows.Point(0, 0), EndPoint = new System.Windows.Point(1, 1) };
        Color neutral = Color.FromArgb(0x1E, 0xFF, 0xFF, 0xFF);
        brush.GradientStops.Add(new GradientStop(themeColor, 0.0));
        brush.GradientStops.Add(new GradientStop(themeColor, 0.5));
        brush.GradientStops.Add(new GradientStop(neutral, 0.5));
        brush.GradientStops.Add(new GradientStop(neutral, 1.0));
        brush.Freeze();
        return brush;
    }

    /// <summary>160deg tint over the album art (approximates the source's multiply-blend overlay).</summary>
    private static LinearGradientBrush CreateArtOverlay(Color from, Color to)
    {
        var brush = new LinearGradientBrush(from, to, 160.0);
        brush.Freeze();
        return brush;
    }
}
