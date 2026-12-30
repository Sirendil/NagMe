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

        double effectiveOpacity = settings.DisableTransparency ? 1.0 : settings.BackgroundOpacity;
        var (winAlpha, surfaceAlpha, cardAlpha, cardHoverAlpha) = ComputeAlphas(effectiveOpacity);

        if (isDark)
        {
            var winBase = Blend(MediaColor.FromRgb(0x18, 0x19, 0x1D), accent, 0.26);
            var dialogBase = Blend(MediaColor.FromRgb(0x1E, 0x1F, 0x24), accent, 0.22);
            var surfaceBase = Blend(MediaColor.FromRgb(0x22, 0x24, 0x2A), accent, 0.22);
            var cardBase = Blend(MediaColor.FromRgb(0x2B, 0x2D, 0x36), accent, 0.28);
            var cardHoverBase = Blend(MediaColor.FromRgb(0x36, 0x39, 0x44), accent, 0.34);
            var inputBase = Blend(MediaColor.FromRgb(0x1B, 0x1C, 0x22), accent, 0.18);
            var borderBase = Blend(MediaColor.FromRgb(0xFF, 0xFF, 0xFF), accent, 0.35);

            SetBrush(res, "WindowBgBrush", WithAlpha(winBase, winAlpha));
            SetBrush(res, "WindowSolidBgBrush", winBase);
            SetBrush(res, "DialogBgBrush", dialogBase);
            SetBrush(res, "SurfaceBrush", WithAlpha(surfaceBase, surfaceAlpha));
            SetBrush(res, "CardBrush", WithAlpha(cardBase, cardAlpha));
            SetBrush(res, "CardHoverBrush", WithAlpha(cardHoverBase, cardHoverAlpha));
            SetBrush(res, "InputBgBrush", WithAlpha(inputBase, Math.Max(cardAlpha, (byte)215)));
            SetBrush(res, "BorderSubtleBrush", WithAlpha(borderBase, 78));
            SetBrush(res, "BorderStrongBrush", WithAlpha(borderBase, 118));
            SetBrush(res, "TreeLineBrush", WithAlpha(borderBase, 72));

            SetBrush(res, "TextPrimaryBrush", MediaColor.FromRgb(0xF5, 0xF6, 0xF8));
            SetBrush(res, "TextSecondaryBrush", MediaColor.FromRgb(0xC2, 0xC6, 0xD0));
            SetBrush(res, "TextMutedBrush", MediaColor.FromRgb(0x8E, 0x93, 0xA0));
            SetBrush(res, "PillBgBrush", MediaColor.FromArgb(52, 0xFF, 0xFF, 0xFF));
        }
        else
        {
            var winBase = Blend(MediaColor.FromRgb(0xF2, 0xF4, 0xF8), accent, 0.22);
            var dialogBase = Blend(MediaColor.FromRgb(0xF6, 0xF7, 0xFB), accent, 0.16);
            var surfaceBase = Blend(MediaColor.FromRgb(0xFA, 0xFB, 0xFE), accent, 0.12);
            var cardBase = Blend(MediaColor.FromRgb(0xFF, 0xFF, 0xFF), accent, 0.08);
            var cardHoverBase = Blend(MediaColor.FromRgb(0xEE, 0xF1, 0xF6), accent, 0.18);
            var inputBase = Blend(MediaColor.FromRgb(0xFF, 0xFF, 0xFF), accent, 0.05);
            var borderBase = Blend(MediaColor.FromRgb(0x10, 0x18, 0x28), accent, 0.35);

            SetBrush(res, "WindowBgBrush", WithAlpha(winBase, winAlpha));
            SetBrush(res, "WindowSolidBgBrush", winBase);
            SetBrush(res, "DialogBgBrush", dialogBase);
            SetBrush(res, "SurfaceBrush", WithAlpha(surfaceBase, surfaceAlpha));
            SetBrush(res, "CardBrush", WithAlpha(cardBase, cardAlpha));
            SetBrush(res, "CardHoverBrush", WithAlpha(cardHoverBase, cardHoverAlpha));
            SetBrush(res, "InputBgBrush", WithAlpha(inputBase, Math.Max(cardAlpha, (byte)230)));
            SetBrush(res, "BorderSubtleBrush", WithAlpha(borderBase, 52));
            SetBrush(res, "BorderStrongBrush", WithAlpha(borderBase, 84));
            SetBrush(res, "TreeLineBrush", WithAlpha(borderBase, 64));

            SetBrush(res, "TextPrimaryBrush", MediaColor.FromRgb(0x18, 0x1A, 0x20));
            SetBrush(res, "TextSecondaryBrush", MediaColor.FromRgb(0x4A, 0x50, 0x5E));
            SetBrush(res, "TextMutedBrush", MediaColor.FromRgb(0x75, 0x7C, 0x8A));
            SetBrush(res, "PillBgBrush", MediaColor.FromArgb(26, 0x10, 0x18, 0x28));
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

    public static (byte WindowAlpha, byte SurfaceAlpha, byte CardAlpha, byte CardHoverAlpha) ComputeAlphas(double opacity)
    {
        double winOp = Math.Clamp(opacity, 0.25, 1.0);
        double surfaceOp = Math.Min(1.0, winOp + 0.12);
        double cardOp = Math.Min(1.0, Math.Max(winOp + 0.22, 0.55));
        double cardHoverOp = Math.Min(1.0, cardOp + 0.08);
        return (
            (byte)Math.Round(winOp * 255),
            (byte)Math.Round(surfaceOp * 255),
            (byte)Math.Round(cardOp * 255),
            (byte)Math.Round(cardHoverOp * 255));
    }

    private static MediaColor WithAlpha(MediaColor c, byte alpha) => MediaColor.FromArgb(alpha, c.R, c.G, c.B);

    private static MediaColor Blend(MediaColor baseColor, MediaColor tintColor, double amount)
    {
        double t = Math.Clamp(amount, 0.0, 1.0);
        byte Mix(byte a, byte b) => (byte)Math.Clamp((int)Math.Round(a + (b - a) * t), 0, 255);
        return MediaColor.FromRgb(
            Mix(baseColor.R, tintColor.R),
            Mix(baseColor.G, tintColor.G),
            Mix(baseColor.B, tintColor.B));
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
