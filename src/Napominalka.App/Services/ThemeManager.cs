using System.Windows;
using System.Windows.Media;
using Napominalka.App.Interop;
using Napominalka.Core.Models;
using Microsoft.Win32;
using MediaColor = System.Windows.Media.Color;
using AppThemeMode = Napominalka.Core.Models.ThemeMode;

namespace Napominalka.App.Services;

public sealed class ThemeManager : IDisposable
{
    public event Action? ThemeChanged;

    private AppSettings? _lastSettings;
    private bool _isSubscribed;

    public bool IsCurrentThemeDark { get; private set; } = true;

    public MediaColor CurrentAccentColor { get; private set; } = MediaColor.FromRgb(0x00, 0x78, 0xD4);

    public void SubscribeSystemEvents()
    {
        if (_isSubscribed)
            return;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        _isSubscribed = true;
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (_lastSettings == null)
            return;

        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.VisualStyle)
        {
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                if (_lastSettings != null)
                {
                    Apply(_lastSettings);
                    ThemeChanged?.Invoke();
                }
            });
        }
    }

    public void Apply(AppSettings settings)
    {
        _lastSettings = settings;
        var res = System.Windows.Application.Current.Resources;

        bool isDark = settings.Theme switch
        {
            AppThemeMode.Dark => true,
            AppThemeMode.Light => false,
            _ => WindowsThemeHelper.IsSystemDarkTheme()
        };
        IsCurrentThemeDark = isDark;

        MediaColor accent = settings.UseSystemAccentColor
            ? WindowsThemeHelper.GetSystemAccentColor()
            : ParseHexColor(settings.AccentColorHex, MediaColor.FromRgb(0x00, 0x78, 0xD4));
        CurrentAccentColor = accent;

        double opacity = Math.Clamp(settings.BackgroundOpacity, 0.25, 1.0);
        byte winAlpha = (byte)Math.Round(opacity * 255);
        byte surfaceAlpha = (byte)Math.Round(Math.Clamp(opacity + 0.06, 0.30, 1.0) * 255);
        byte cardAlpha = (byte)Math.Round(Math.Clamp(opacity * 0.85, 0.20, 0.96) * 255);

        if (isDark)
        {
            SetBrush(res, "WindowBgBrush", MediaColor.FromArgb(winAlpha, 0x1E, 0x1F, 0x24));
            SetBrush(res, "WindowSolidBgBrush", MediaColor.FromRgb(0x1E, 0x1F, 0x24));
            SetBrush(res, "DialogBgBrush", MediaColor.FromRgb(0x23, 0x24, 0x2A));
            SetBrush(res, "SurfaceBrush", MediaColor.FromArgb(surfaceAlpha, 0x27, 0x29, 0x30));
            SetBrush(res, "CardBrush", MediaColor.FromArgb(cardAlpha, 0x2D, 0x2F, 0x37));
            SetBrush(res, "CardHoverBrush", MediaColor.FromArgb(220, 0x36, 0x39, 0x43));
            SetBrush(res, "InputBgBrush", MediaColor.FromArgb(215, 0x22, 0x23, 0x29));
            SetBrush(res, "BorderSubtleBrush", MediaColor.FromArgb(72, 0xFF, 0xFF, 0xFF));
            SetBrush(res, "BorderStrongBrush", MediaColor.FromArgb(110, 0xFF, 0xFF, 0xFF));
            SetBrush(res, "TreeLineBrush", MediaColor.FromArgb(65, 0xFF, 0xFF, 0xFF));

            SetBrush(res, "TextPrimaryBrush", MediaColor.FromRgb(0xF5, 0xF6, 0xF8));
            SetBrush(res, "TextSecondaryBrush", MediaColor.FromRgb(0xB8, 0xBC, 0xC6));
            SetBrush(res, "TextMutedBrush", MediaColor.FromRgb(0x86, 0x8B, 0x97));
            SetBrush(res, "PillBgBrush", MediaColor.FromArgb(46, 0xFF, 0xFF, 0xFF));
        }
        else
        {
            SetBrush(res, "WindowBgBrush", MediaColor.FromArgb(winAlpha, 0xF4, 0xF6, 0xFA));
            SetBrush(res, "WindowSolidBgBrush", MediaColor.FromRgb(0xF4, 0xF6, 0xFA));
            SetBrush(res, "DialogBgBrush", MediaColor.FromRgb(0xF9, 0xFA, 0xFC));
            SetBrush(res, "SurfaceBrush", MediaColor.FromArgb(surfaceAlpha, 0xFF, 0xFF, 0xFF));
            SetBrush(res, "CardBrush", MediaColor.FromArgb(cardAlpha, 0xFF, 0xFF, 0xFF));
            SetBrush(res, "CardHoverBrush", MediaColor.FromArgb(235, 0xEE, 0xF1, 0xF6));
            SetBrush(res, "InputBgBrush", MediaColor.FromArgb(235, 0xFF, 0xFF, 0xFF));
            SetBrush(res, "BorderSubtleBrush", MediaColor.FromArgb(38, 0x10, 0x18, 0x28));
            SetBrush(res, "BorderStrongBrush", MediaColor.FromArgb(72, 0x10, 0x18, 0x28));
            SetBrush(res, "TreeLineBrush", MediaColor.FromArgb(55, 0x10, 0x18, 0x28));

            SetBrush(res, "TextPrimaryBrush", MediaColor.FromRgb(0x18, 0x1A, 0x20));
            SetBrush(res, "TextSecondaryBrush", MediaColor.FromRgb(0x4E, 0x55, 0x63));
            SetBrush(res, "TextMutedBrush", MediaColor.FromRgb(0x7B, 0x82, 0x90));
            SetBrush(res, "PillBgBrush", MediaColor.FromArgb(22, 0x10, 0x18, 0x28));
        }

        // Accent family with auto-contrast foreground
        var accentHover = AdjustBrightness(accent, isDark ? 0.14 : -0.10);
        var accentSubtle = MediaColor.FromArgb(isDark ? (byte)56 : (byte)36, accent.R, accent.G, accent.B);
        var accentText = IsLightColor(accent)
            ? MediaColor.FromRgb(0x12, 0x12, 0x14)
            : MediaColor.FromRgb(0xFF, 0xFF, 0xFF);

        SetBrush(res, "AccentBrush", accent);
        SetBrush(res, "AccentHoverBrush", accentHover);
        SetBrush(res, "AccentSubtleBrush", accentSubtle);
        SetBrush(res, "AccentTextBrush", accentText);

        // Semantic brushes
        SetBrush(res, "WarningBrush", isDark ? MediaColor.FromRgb(0xF6, 0xB9, 0x4E) : MediaColor.FromRgb(0xC9, 0x7A, 0x00));
        SetBrush(res, "WarningSubtleBrush", MediaColor.FromArgb(isDark ? (byte)52 : (byte)36, 0xF6, 0xB9, 0x4E));
        SetBrush(res, "DangerBrush", isDark ? MediaColor.FromRgb(0xF2, 0x6D, 0x72) : MediaColor.FromRgb(0xC9, 0x3B, 0x40));
        SetBrush(res, "SuccessBrush", isDark ? MediaColor.FromRgb(0x4C, 0xD0, 0x8A) : MediaColor.FromRgb(0x1D, 0x8A, 0x52));
    }

    private static void SetBrush(ResourceDictionary res, string key, MediaColor color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        res[key] = brush;
    }

    public static MediaColor ParseHexColor(string? hex, MediaColor fallback)
    {
        if (string.IsNullOrWhiteSpace(hex))
            return fallback;

        try
        {
            var cleaned = hex.Trim();
            if (!cleaned.StartsWith('#'))
                cleaned = "#" + cleaned;

            var converted = System.Windows.Media.ColorConverter.ConvertFromString(cleaned);
            if (converted is MediaColor c)
                return MediaColor.FromRgb(c.R, c.G, c.B);
        }
        catch
        {
            // Ignore invalid hex
        }
        return fallback;
    }

    private static bool IsLightColor(MediaColor color)
    {
        double luminance = (0.299 * color.R + 0.587 * color.G + 0.114 * color.B) / 255.0;
        return luminance > 0.62;
    }

    private static MediaColor AdjustBrightness(MediaColor c, double delta)
    {
        byte Clamp(double v) => (byte)Math.Clamp((int)Math.Round(v), 0, 255);
        if (delta >= 0)
        {
            return MediaColor.FromRgb(
                Clamp(c.R + (255 - c.R) * delta),
                Clamp(c.G + (255 - c.G) * delta),
                Clamp(c.B + (255 - c.B) * delta));
        }

        double factor = 1.0 + delta;
        return MediaColor.FromRgb(
            Clamp(c.R * factor),
            Clamp(c.G * factor),
            Clamp(c.B * factor));
    }

    public void Dispose()
    {
        if (_isSubscribed)
        {
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            _isSubscribed = false;
        }
    }
}
