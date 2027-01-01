using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NagMe.App.Interop;
using NagMe.Core.Models;
using Microsoft.Win32;
using MediaColor = System.Windows.Media.Color;
using MediaBrush = System.Windows.Media.Brush;
using MediaBrushes = System.Windows.Media.Brushes;
using MediaPen = System.Windows.Media.Pen;
using MediaPoint = System.Windows.Point;
using MediaSize = System.Windows.Size;
using MediaFontFamily = System.Windows.Media.FontFamily;
using AppThemeMode = NagMe.Core.Models.ThemeMode;

namespace NagMe.App.Services;

public sealed class ThemeManager : IDisposable
{
    public event Action? ThemeChanged;

    private AppSettings? _lastSettings;
    private UiSkin? _lastSkin;
    private bool _isSubscribed;

    public bool IsCurrentThemeDark { get; private set; } = true;

    public MediaColor CurrentAccentColor { get; private set; } = MediaColor.FromRgb(0x00, 0x78, 0xD4);

    public UiSkin? ActiveSkin => _lastSkin;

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
                    Apply(_lastSettings, _lastSkin);
                    ThemeChanged?.Invoke();
                }
            });
        }
    }

    public void Apply(AppSettings settings, UiSkin? activeSkin = null)
    {
        _lastSettings = settings;
        if (activeSkin != null)
            _lastSkin = activeSkin;

        var skin = _lastSkin;
        var res = System.Windows.Application.Current.Resources;

        bool isDark = settings.Theme switch
        {
            AppThemeMode.Dark => true,
            AppThemeMode.Light => false,
            _ => WindowsThemeHelper.IsSystemDarkTheme()
        };
        IsCurrentThemeDark = isDark;

        double effectiveOpacity = settings.DisableTransparency ? 1.0 : settings.BackgroundOpacity;
        var (winAlpha, surfaceAlpha, cardAlpha, cardHoverAlpha) = ComputeAlphas(effectiveOpacity);

        MediaColor accent;
        MediaColor textPrimary;
        MediaColor textSecondary;
        MediaColor pillBg;
        MediaColor winBase;

        if (skin != null && skin.UseCustomPalette)
        {
            accent = ParseHexColor(
                skin.AccentHex,
                settings.UseSystemAccentColor
                    ? WindowsThemeHelper.GetSystemAccentColor()
                    : ParseHexColor(settings.AccentColorHex, MediaColor.FromRgb(0x00, 0x78, 0xD4)));
            CurrentAccentColor = accent;

            winBase = ParseHexColor(skin.WindowBgHex, isDark ? MediaColor.FromRgb(0x18, 0x19, 0x1D) : MediaColor.FromRgb(0xF2, 0xF4, 0xF8));
            var dialogBase = ParseHexColor(skin.DialogBgHex, winBase);
            var surfaceBase = ParseHexColor(skin.SurfaceBgHex, winBase);
            var cardBase = ParseHexColor(skin.CardBgHex, isDark ? MediaColor.FromRgb(0x2B, 0x2D, 0x36) : MediaColor.FromRgb(0xFF, 0xFF, 0xFF));
            var cardHoverBase = ParseHexColor(skin.CardHoverBgHex, cardBase);
            var inputBase = ParseHexColor(skin.InputBgHex, cardBase);
            var borderSubtle = ParseHexColor(skin.BorderSubtleHex, isDark ? MediaColor.FromRgb(0x60, 0x68, 0x78) : MediaColor.FromRgb(0xFF, 0xFF, 0xFF));
            var borderStrong = ParseHexColor(skin.BorderStrongHex, borderSubtle);

            textPrimary = ParseHexColor(skin.TextPrimaryHex, isDark ? MediaColor.FromRgb(0xF5, 0xF6, 0xF8) : MediaColor.FromRgb(0x18, 0x1A, 0x20));
            textSecondary = ParseHexColor(skin.TextSecondaryHex, isDark ? MediaColor.FromRgb(0xC2, 0xC6, 0xD0) : MediaColor.FromRgb(0x4A, 0x50, 0x5E));
            var textMuted = ParseHexColor(skin.TextMutedHex, isDark ? MediaColor.FromRgb(0x8E, 0x93, 0xA0) : MediaColor.FromRgb(0x75, 0x7C, 0x8A));
            pillBg = ParseHexColor(skin.PillBgHex, isDark ? MediaColor.FromRgb(0x36, 0x42, 0x54) : MediaColor.FromRgb(0xE0, 0xDC, 0xD0));

            byte borderAlphaSubtle = isDark ? (byte)135 : (byte)230;
            byte borderAlphaStrong = isDark ? (byte)185 : (byte)255;

            SetBrush(res, "WindowBgBrush", WithAlpha(winBase, winAlpha));
            SetBrush(res, "WindowSolidBgBrush", winBase);
            SetBrush(res, "DialogBgBrush", dialogBase);
            SetBrush(res, "SurfaceBrush", WithAlpha(surfaceBase, surfaceAlpha));
            SetBrush(res, "CardBrush", WithAlpha(cardBase, cardAlpha));
            SetBrush(res, "CardHoverBrush", WithAlpha(cardHoverBase, cardHoverAlpha));
            SetBrush(res, "InputBgBrush", WithAlpha(inputBase, Math.Max(cardAlpha, (byte)230)));
            SetBrush(res, "BorderSubtleBrush", WithAlpha(borderSubtle, borderAlphaSubtle));
            SetBrush(res, "BorderStrongBrush", WithAlpha(borderStrong, borderAlphaStrong));
            SetBrush(res, "TreeLineBrush", WithAlpha(textMuted, 110));

            SetBrush(res, "TextPrimaryBrush", textPrimary);
            SetBrush(res, "TextSecondaryBrush", textSecondary);
            SetBrush(res, "TextMutedBrush", textMuted);
            SetBrush(res, "PillBgBrush", WithAlpha(pillBg, isDark ? (byte)155 : (byte)195));

            var warningColor = ParseHexColor(skin.WarningHex, isDark ? MediaColor.FromRgb(0xF6, 0xB9, 0x4E) : MediaColor.FromRgb(0xC9, 0x7A, 0x00));
            var dangerColor = ParseHexColor(skin.DangerHex, isDark ? MediaColor.FromRgb(0xF2, 0x6D, 0x72) : MediaColor.FromRgb(0xC9, 0x3B, 0x40));
            var successColor = ParseHexColor(skin.SuccessHex, isDark ? MediaColor.FromRgb(0x4C, 0xD0, 0x8A) : MediaColor.FromRgb(0x1D, 0x8A, 0x52));
            SetBrush(res, "WarningBrush", warningColor);
            SetBrush(res, "WarningSubtleBrush", WithAlpha(warningColor, isDark ? (byte)54 : (byte)38));
            SetBrush(res, "DangerBrush", dangerColor);
            SetBrush(res, "SuccessBrush", successColor);
        }
        else
        {
            accent = settings.UseSystemAccentColor
                ? WindowsThemeHelper.GetSystemAccentColor()
                : ParseHexColor(settings.AccentColorHex, MediaColor.FromRgb(0x00, 0x78, 0xD4));
            CurrentAccentColor = accent;

            if (isDark)
            {
                winBase = Blend(MediaColor.FromRgb(0x18, 0x19, 0x1D), accent, 0.26);
                var dialogBase = Blend(MediaColor.FromRgb(0x1E, 0x1F, 0x24), accent, 0.22);
                var surfaceBase = Blend(MediaColor.FromRgb(0x22, 0x24, 0x2A), accent, 0.22);
                var cardBase = Blend(MediaColor.FromRgb(0x2B, 0x2D, 0x36), accent, 0.28);
                var cardHoverBase = Blend(MediaColor.FromRgb(0x36, 0x39, 0x44), accent, 0.34);
                var inputBase = Blend(MediaColor.FromRgb(0x1B, 0x1C, 0x22), accent, 0.18);
                var borderBase = Blend(MediaColor.FromRgb(0xFF, 0xFF, 0xFF), accent, 0.35);

                textPrimary = MediaColor.FromRgb(0xF5, 0xF6, 0xF8);
                textSecondary = MediaColor.FromRgb(0xC2, 0xC6, 0xD0);
                pillBg = MediaColor.FromArgb(52, 0xFF, 0xFF, 0xFF);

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

                SetBrush(res, "TextPrimaryBrush", textPrimary);
                SetBrush(res, "TextSecondaryBrush", textSecondary);
                SetBrush(res, "TextMutedBrush", MediaColor.FromRgb(0x8E, 0x93, 0xA0));
                SetBrush(res, "PillBgBrush", pillBg);
            }
            else
            {
                winBase = Blend(MediaColor.FromRgb(0xF2, 0xF4, 0xF8), accent, 0.22);
                var dialogBase = Blend(MediaColor.FromRgb(0xF6, 0xF7, 0xFB), accent, 0.16);
                var surfaceBase = Blend(MediaColor.FromRgb(0xFA, 0xFB, 0xFE), accent, 0.12);
                var cardBase = Blend(MediaColor.FromRgb(0xFF, 0xFF, 0xFF), accent, 0.08);
                var cardHoverBase = Blend(MediaColor.FromRgb(0xEE, 0xF1, 0xF6), accent, 0.18);
                var inputBase = Blend(MediaColor.FromRgb(0xFF, 0xFF, 0xFF), accent, 0.05);
                var borderBase = Blend(MediaColor.FromRgb(0x10, 0x18, 0x28), accent, 0.35);

                textPrimary = MediaColor.FromRgb(0x18, 0x1A, 0x20);
                textSecondary = MediaColor.FromRgb(0x4A, 0x50, 0x5E);
                pillBg = MediaColor.FromArgb(26, 0x10, 0x18, 0x28);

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

                SetBrush(res, "TextPrimaryBrush", textPrimary);
                SetBrush(res, "TextSecondaryBrush", textSecondary);
                SetBrush(res, "TextMutedBrush", MediaColor.FromRgb(0x75, 0x7C, 0x8A));
                SetBrush(res, "PillBgBrush", pillBg);
            }

            // Semantic brushes
            SetBrush(res, "WarningBrush", isDark ? MediaColor.FromRgb(0xF6, 0xB9, 0x4E) : MediaColor.FromRgb(0xC9, 0x7A, 0x00));
            SetBrush(res, "WarningSubtleBrush", MediaColor.FromArgb(isDark ? (byte)52 : (byte)36, 0xF6, 0xB9, 0x4E));
            SetBrush(res, "DangerBrush", isDark ? MediaColor.FromRgb(0xF2, 0x6D, 0x72) : MediaColor.FromRgb(0xC9, 0x3B, 0x40));
            SetBrush(res, "SuccessBrush", isDark ? MediaColor.FromRgb(0x4C, 0xD0, 0x8A) : MediaColor.FromRgb(0x1D, 0x8A, 0x52));
        }

        // Accent family with auto-contrast foreground
        var accentHover = AdjustBrightness(accent, isDark ? 0.14 : -0.10);
        var accentSubtle = MediaColor.FromArgb(isDark ? (byte)56 : (byte)38, accent.R, accent.G, accent.B);
        var accentText = IsLightColor(accent)
            ? MediaColor.FromRgb(0x2B, 0x20, 0x16)
            : MediaColor.FromRgb(0xFF, 0xFF, 0xFF);

        SetBrush(res, "AccentBrush", accent);
        SetBrush(res, "AccentHoverBrush", accentHover);
        SetBrush(res, "AccentSubtleBrush", accentSubtle);
        SetBrush(res, "AccentTextBrush", accentText);

        // Header pill tokens
        if (skin != null && skin.UseColoredHeaderPill)
        {
            SetBrush(res, "HeaderPillBgBrush", ParseHexColor(skin.HeaderPillBgHex, accent));
            SetBrush(res, "HeaderPillFgBrush", ParseHexColor(skin.HeaderPillFgHex, accentText));
            SetBrush(res, "HeaderDotBrush", ParseHexColor(skin.HeaderDotHex, Colors.White));
            SetBrush(res, "HeaderCountBgBrush", ParseHexColor(skin.HeaderCountBgHex, accent));
            SetBrush(res, "HeaderCountFgBrush", ParseHexColor(skin.HeaderCountFgHex, Colors.White));
        }
        else
        {
            res["HeaderPillBgBrush"] = MediaBrushes.Transparent;
            SetBrush(res, "HeaderPillFgBrush", textPrimary);
            SetBrush(res, "HeaderDotBrush", accent);
            SetBrush(res, "HeaderCountBgBrush", pillBg);
            SetBrush(res, "HeaderCountFgBrush", textSecondary);
        }

        // Shape & typography tokens
        double winR = skin?.WindowCornerRadius ?? 14;
        double cardR = skin?.CardCornerRadius ?? 9;
        double ctrlR = skin?.ControlCornerRadius ?? 7;
        double winBorder = skin?.WindowBorderThickness ?? 1;
        double cardBorder = skin?.CardBorderThickness ?? 1;
        string fontName = !string.IsNullOrWhiteSpace(settings.CustomFontFamily)
            ? settings.CustomFontFamily
            : (!string.IsNullOrWhiteSpace(skin?.FontFamilyName)
                ? skin.FontFamilyName
                : "Segoe UI Variable Text, Segoe UI");

        double taskSize = Math.Clamp(settings.TaskFontSize, 10.0, 22.0);
        double taskLineHeight = Math.Ceiling(taskSize * 1.34);
        double taskFourLineMax = taskLineHeight * 4;
        double taskNotesSize = Math.Max(10.0, Math.Round(taskSize - 0.8, 1));
        double alarmTitleSize = Math.Clamp(Math.Round(taskSize + 2.5, 1), 13.0, 24.0);
        double alarmTitleLineHeight = Math.Ceiling(alarmTitleSize * 1.30);
        double alarmTitleMaxHeight = alarmTitleLineHeight * 4;

        res["WindowCornerRadius"] = new CornerRadius(winR);
        res["CardCornerRadius"] = new CornerRadius(cardR);
        res["CardInnerCornerRadius"] = new CornerRadius(Math.Max(2, cardR - 2));
        res["ControlCornerRadius"] = new CornerRadius(ctrlR);
        res["WindowBorderThickness"] = new Thickness(winBorder);
        res["CardBorderThickness"] = new Thickness(cardBorder);
        res["AppFont"] = new MediaFontFamily(fontName);
        res["TaskFontSize"] = taskSize;
        res["TaskLineHeight"] = taskLineHeight;
        res["TaskFourLineMaxHeight"] = taskFourLineMax;
        res["TaskNotesFontSize"] = taskNotesSize;
        res["AlarmTitleFontSize"] = alarmTitleSize;
        res["AlarmTitleLineHeight"] = alarmTitleLineHeight;
        res["AlarmTitleMaxHeight"] = alarmTitleMaxHeight;

        // Vector pattern overlay
        res["WindowPatternBrush"] = BuildPatternBrush(skin?.Pattern ?? SkinPatternKind.None, isDark, textPrimary, accent);

        // Background image layer
        ApplyBackgroundImage(res, settings);
    }

    private static void ApplyBackgroundImage(ResourceDictionary res, AppSettings settings)
    {
        try
        {
            var path = settings.BackgroundImagePath;
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                bitmap.UriSource = new Uri(path, UriKind.Absolute);
                bitmap.EndInit();
                bitmap.Freeze();

                var brush = new ImageBrush(bitmap)
                {
                    Stretch = settings.BackgroundImageStretch switch
                    {
                        BackgroundStretchKind.Uniform => Stretch.Uniform,
                        BackgroundStretchKind.Fill => Stretch.Fill,
                        _ => Stretch.UniformToFill
                    },
                    AlignmentX = AlignmentX.Center,
                    AlignmentY = AlignmentY.Center
                };
                brush.Freeze();

                res["WindowBgImageBrush"] = brush;
                res["WindowBgImageOpacity"] = Math.Clamp(settings.BackgroundImageOpacity, 0.05, 1.0);
                return;
            }
        }
        catch
        {
            // Fall through to clear invalid/unreadable background image
        }

        res["WindowBgImageBrush"] = MediaBrushes.Transparent;
        res["WindowBgImageOpacity"] = 0.0;
    }

    private static MediaBrush BuildPatternBrush(SkinPatternKind pattern, bool isDark, MediaColor ink, MediaColor accent)
    {
        if (pattern == SkinPatternKind.None)
            return MediaBrushes.Transparent;

        var group = new DrawingGroup();
        double tileSize;

        switch (pattern)
        {
            case SkinPatternKind.Dots:
            {
                tileSize = 24;
                var dotBrush = new SolidColorBrush(WithAlpha(ink, isDark ? (byte)18 : (byte)20));
                dotBrush.Freeze();
                group.Children.Add(new GeometryDrawing(dotBrush, null, new EllipseGeometry(new MediaPoint(6, 6), 1.6, 1.6)));
                group.Children.Add(new GeometryDrawing(dotBrush, null, new EllipseGeometry(new MediaPoint(18, 18), 1.6, 1.6)));
                break;
            }
            case SkinPatternKind.Leaves:
            {
                tileSize = 68;
                var leafBrush = new SolidColorBrush(WithAlpha(ink, 16));
                leafBrush.Freeze();
                var stemPen = new MediaPen(new SolidColorBrush(WithAlpha(ink, 20)), 1.2)
                {
                    StartLineCap = PenLineCap.Round,
                    EndLineCap = PenLineCap.Round
                };
                stemPen.Freeze();

                var leafGeom1 = Geometry.Parse("M 18,12 C 26,12 28,22 20,27 C 13,28 9,20 18,12 Z");
                var leafGeom2 = Geometry.Parse("M 52,44 C 60,44 62,54 54,59 C 47,60 43,52 52,44 Z");
                var notch1 = new LineGeometry(new MediaPoint(14, 18), new MediaPoint(22, 23));
                var notch2 = new LineGeometry(new MediaPoint(48, 50), new MediaPoint(56, 55));

                group.Children.Add(new GeometryDrawing(leafBrush, null, leafGeom1));
                group.Children.Add(new GeometryDrawing(null, stemPen, notch1));
                group.Children.Add(new GeometryDrawing(leafBrush, null, leafGeom2));
                group.Children.Add(new GeometryDrawing(null, stemPen, notch2));
                break;
            }
            case SkinPatternKind.Stars:
            {
                tileSize = 72;
                var starBrush = new SolidColorBrush(WithAlpha(MediaColor.FromRgb(0xFF, 0xF5, 0xA8), 22));
                starBrush.Freeze();
                var dotBrush = new SolidColorBrush(WithAlpha(accent, 22));
                dotBrush.Freeze();

                var star1 = Geometry.Parse("M 18,10 L 19.8,15.2 L 25,17 L 19.8,18.8 L 18,24 L 16.2,18.8 L 11,17 L 16.2,15.2 Z");
                var star2 = Geometry.Parse("M 54,44 L 55.2,47.8 L 59,49 L 55.2,50.2 L 54,54 L 52.8,50.2 L 49,49 L 52.8,47.8 Z");
                group.Children.Add(new GeometryDrawing(starBrush, null, star1));
                group.Children.Add(new GeometryDrawing(starBrush, null, star2));
                group.Children.Add(new GeometryDrawing(dotBrush, null, new EllipseGeometry(new MediaPoint(46, 18), 1.7, 1.7)));
                group.Children.Add(new GeometryDrawing(starBrush, null, new EllipseGeometry(new MediaPoint(16, 54), 1.3, 1.3)));
                break;
            }
            default:
                return MediaBrushes.Transparent;
        }

        var brush = new DrawingBrush(group)
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0, 0, tileSize, tileSize),
            ViewportUnits = BrushMappingMode.Absolute,
            Viewbox = new Rect(0, 0, tileSize, tileSize),
            ViewboxUnits = BrushMappingMode.Absolute,
            Stretch = Stretch.None
        };
        brush.Freeze();
        return brush;
    }

    public UiSkin CaptureCurrentSkin(AppSettings settings, string name, string? description = null)
    {
        var baseSkin = _lastSkin?.Clone() ?? new UiSkin();
        var res = System.Windows.Application.Current.Resources;

        string BrushHex(string key, string fallback)
        {
            if (res[key] is SolidColorBrush sb)
                return $"#{sb.Color.R:X2}{sb.Color.G:X2}{sb.Color.B:X2}";
            return fallback;
        }

        return new UiSkin
        {
            Id = string.Empty,
            Name = name,
            Description = string.IsNullOrWhiteSpace(description)
                ? (LocalizationManager.IsRussian ? "Сохранённый пользовательский скин" : "Saved custom skin")
                : description.Trim(),
            Author = LocalizationManager.IsRussian ? "Пользователь" : "User",
            IsBuiltIn = false,
            BaseTheme = IsCurrentThemeDark ? AppThemeMode.Dark : AppThemeMode.Light,
            UseCustomPalette = true,
            WindowBgHex = BrushHex("WindowSolidBgBrush", "#1E1F24"),
            DialogBgHex = BrushHex("DialogBgBrush", "#23242A"),
            SurfaceBgHex = BrushHex("SurfaceBrush", "#272930"),
            CardBgHex = BrushHex("CardBrush", "#2D2F37"),
            CardHoverBgHex = BrushHex("CardHoverBrush", "#363943"),
            InputBgHex = BrushHex("InputBgBrush", "#222329"),
            BorderSubtleHex = BrushHex("BorderSubtleBrush", "#50545E"),
            BorderStrongHex = BrushHex("BorderStrongBrush", "#6D7380"),
            TextPrimaryHex = BrushHex("TextPrimaryBrush", "#F5F6F8"),
            TextSecondaryHex = BrushHex("TextSecondaryBrush", "#B8BCC6"),
            TextMutedHex = BrushHex("TextMutedBrush", "#868B97"),
            PillBgHex = BrushHex("PillBgBrush", "#383B44"),
            AccentHex = BrushHex("AccentBrush", settings.AccentColorHex),
            SecondaryAccentHex = baseSkin.SecondaryAccentHex,
            WarningHex = BrushHex("WarningBrush", "#F6B94E"),
            DangerHex = BrushHex("DangerBrush", "#F26D72"),
            SuccessHex = BrushHex("SuccessBrush", "#4CD08A"),
            UseColoredHeaderPill = baseSkin.UseColoredHeaderPill,
            HeaderPillBgHex = baseSkin.HeaderPillBgHex,
            HeaderPillFgHex = baseSkin.HeaderPillFgHex,
            HeaderDotHex = baseSkin.HeaderDotHex,
            HeaderCountBgHex = baseSkin.HeaderCountBgHex,
            HeaderCountFgHex = baseSkin.HeaderCountFgHex,
            WindowCornerRadius = baseSkin.WindowCornerRadius,
            CardCornerRadius = baseSkin.CardCornerRadius,
            ControlCornerRadius = baseSkin.ControlCornerRadius,
            WindowBorderThickness = baseSkin.WindowBorderThickness,
            CardBorderThickness = baseSkin.CardBorderThickness,
            FontFamilyName = !string.IsNullOrWhiteSpace(settings.CustomFontFamily)
                ? settings.CustomFontFamily
                : baseSkin.FontFamilyName,
            TaskFontSize = settings.TaskFontSize,
            Pattern = baseSkin.Pattern,
            BackgroundOpacity = settings.BackgroundOpacity,
            DisableTransparency = settings.DisableTransparency,
            BackgroundImagePath = settings.BackgroundImagePath,
            BackgroundImageOpacity = settings.BackgroundImageOpacity,
            BackgroundImageStretch = settings.BackgroundImageStretch
        };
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
