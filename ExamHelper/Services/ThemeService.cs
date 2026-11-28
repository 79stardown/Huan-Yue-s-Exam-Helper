using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using FluentAvalonia.Styling;

namespace ExamHelper.Services;

public static class ThemeService
{
    public const string DefaultAccentHex = "#0067C0";

    public static void Apply(string theme, string? accentHex = null)
    {
        if (Application.Current is null)
        {
            return;
        }

        Application.Current.RequestedThemeVariant = theme switch
        {
            "Light" => ThemeVariant.Light,
            "Dark" => ThemeVariant.Dark,
            _ => ThemeVariant.Default
        };

        var accent = Color.TryParse(accentHex, out var parsed)
            ? parsed
            : Color.Parse(DefaultAccentHex);

        var isDark = string.Equals(theme, "Dark", StringComparison.OrdinalIgnoreCase) ||
                     (string.Equals(theme, "Default", StringComparison.OrdinalIgnoreCase) &&
                      Application.Current.ActualThemeVariant == ThemeVariant.Dark);

        var fluentTheme = Application.Current.Styles.OfType<FluentAvaloniaTheme>().FirstOrDefault();
        if (fluentTheme is not null)
        {
            fluentTheme.CustomAccentColor = accent;
        }

        ApplyAppBrushes(accent, isDark);
    }

    private static void ApplyAppBrushes(Color accent, bool isDark)
    {
        if (Application.Current is null)
        {
            return;
        }

        var (hue, saturation, lightness) = ToHsl(accent);
        var normalizedSaturation = Math.Clamp(saturation, 0.25, 0.9);
        var hoverLightness = Math.Clamp(lightness + (isDark ? 0.08 : -0.08), 0.08, 0.92);
        var textLightness = isDark
            ? Math.Max(lightness, 0.68)
            : Math.Min(lightness, 0.4);
        var softLightness = isDark ? 0.19 : 0.94;
        var selectedLightness = isDark ? 0.15 : 0.965;

        var resources = Application.Current.Resources;
        resources["AppAccentBrush"] = new SolidColorBrush(accent);
        resources["AppAccentHoverBrush"] = new SolidColorBrush(
            FromHsl(hue, normalizedSaturation, hoverLightness));
        resources["AppAccentTextBrush"] = new SolidColorBrush(
            FromHsl(hue, normalizedSaturation, textLightness));
        resources["AppAccentSoftBrush"] = new SolidColorBrush(
            FromHsl(hue, Math.Min(normalizedSaturation, 0.55), softLightness));
        resources["AppNavSelectedBrush"] = new SolidColorBrush(
            FromHsl(hue, Math.Min(normalizedSaturation, 0.5), selectedLightness));
        resources["AppAccentGradientBrush"] = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(
                    FromHsl(hue, normalizedSaturation, Math.Clamp(lightness + 0.1, 0.08, 0.92)),
                    0),
                new GradientStop(
                    FromHsl(hue, normalizedSaturation, Math.Clamp(lightness - 0.12, 0.08, 0.92)),
                    1)
            }
        };
    }

    private static (double Hue, double Saturation, double Lightness) ToHsl(Color color)
    {
        var r = color.R / 255d;
        var g = color.G / 255d;
        var b = color.B / 255d;
        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var lightness = (max + min) / 2;
        if (Math.Abs(max - min) < 0.0001)
        {
            return (0, 0, lightness);
        }

        var delta = max - min;
        var saturation = lightness > 0.5
            ? delta / (2 - max - min)
            : delta / (max + min);

        double hue;
        if (Math.Abs(max - r) < 0.0001)
        {
            hue = (g - b) / delta + (g < b ? 6 : 0);
        }
        else if (Math.Abs(max - g) < 0.0001)
        {
            hue = (b - r) / delta + 2;
        }
        else
        {
            hue = (r - g) / delta + 4;
        }

        return (hue / 6, saturation, lightness);
    }

    private static Color FromHsl(double hue, double saturation, double lightness)
    {
        if (saturation <= 0)
        {
            var gray = (byte)Math.Round(Math.Clamp(lightness, 0, 1) * 255);
            return Color.FromRgb(gray, gray, gray);
        }

        var q = lightness < 0.5
            ? lightness * (1 + saturation)
            : lightness + saturation - lightness * saturation;
        var p = 2 * lightness - q;
        return Color.FromRgb(
            (byte)Math.Round(HueToRgb(p, q, hue + 1d / 3) * 255),
            (byte)Math.Round(HueToRgb(p, q, hue) * 255),
            (byte)Math.Round(HueToRgb(p, q, hue - 1d / 3) * 255));
    }

    private static double HueToRgb(double p, double q, double t)
    {
        if (t < 0)
        {
            t += 1;
        }

        if (t > 1)
        {
            t -= 1;
        }

        if (t < 1d / 6)
        {
            return p + (q - p) * 6 * t;
        }

        if (t < 0.5)
        {
            return q;
        }

        if (t < 2d / 3)
        {
            return p + (q - p) * (2d / 3 - t) * 6;
        }

        return p;
    }
}
