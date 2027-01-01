namespace NagMe.Core.Models;

public enum SkinPatternKind
{
    None,
    Dots,
    Leaves,
    Stars
}

public enum BackgroundStretchKind
{
    UniformToFill,
    Uniform,
    Fill
}

public sealed class UiSkin
{
    private double _windowCornerRadius = 14;
    private double _cardCornerRadius = 9;
    private double _controlCornerRadius = 7;
    private double _windowBorderThickness = 1;
    private double _cardBorderThickness = 1;

    public string Id { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string? Author { get; set; }

    public bool IsBuiltIn { get; set; }

    public ThemeMode BaseTheme { get; set; } = ThemeMode.System;

    public bool UseCustomPalette { get; set; }

    // Palette hex colors (used when UseCustomPalette is true)
    public string? WindowBgHex { get; set; }
    public string? DialogBgHex { get; set; }
    public string? SurfaceBgHex { get; set; }
    public string? CardBgHex { get; set; }
    public string? CardHoverBgHex { get; set; }
    public string? InputBgHex { get; set; }
    public string? BorderSubtleHex { get; set; }
    public string? BorderStrongHex { get; set; }
    public string? TextPrimaryHex { get; set; }
    public string? TextSecondaryHex { get; set; }
    public string? TextMutedHex { get; set; }
    public string? PillBgHex { get; set; }
    public string? AccentHex { get; set; }
    public string? SecondaryAccentHex { get; set; }
    public string? WarningHex { get; set; }
    public string? DangerHex { get; set; }
    public string? SuccessHex { get; set; }

    // Optional header pill overrides
    public bool UseColoredHeaderPill { get; set; }
    public string? HeaderPillBgHex { get; set; }
    public string? HeaderPillFgHex { get; set; }
    public string? HeaderDotHex { get; set; }
    public string? HeaderCountBgHex { get; set; }
    public string? HeaderCountFgHex { get; set; }

    // Geometry & Typography
    public double WindowCornerRadius
    {
        get => _windowCornerRadius;
        set => _windowCornerRadius = Math.Clamp(value, 0, 32);
    }

    public double CardCornerRadius
    {
        get => _cardCornerRadius;
        set => _cardCornerRadius = Math.Clamp(value, 0, 24);
    }

    public double ControlCornerRadius
    {
        get => _controlCornerRadius;
        set => _controlCornerRadius = Math.Clamp(value, 0, 20);
    }

    public double WindowBorderThickness
    {
        get => _windowBorderThickness;
        set => _windowBorderThickness = Math.Clamp(value, 0, 5);
    }

    public double CardBorderThickness
    {
        get => _cardBorderThickness;
        set => _cardBorderThickness = Math.Clamp(value, 0, 4);
    }

    public string FontFamilyName { get; set; } = "Segoe UI Variable Text, Segoe UI";

    public double? TaskFontSize { get; set; }

    public SkinPatternKind Pattern { get; set; } = SkinPatternKind.None;

    // Optional background settings bundled with skin
    public double? BackgroundOpacity { get; set; }
    public bool? DisableTransparency { get; set; }
    public string? BackgroundImagePath { get; set; }
    public string? BackgroundImageUrl { get; set; }
    public double? BackgroundImageOpacity { get; set; }
    public BackgroundStretchKind? BackgroundImageStretch { get; set; }

    public UiSkin Clone() => new()
    {
        Id = Id,
        Name = Name,
        Description = Description,
        Author = Author,
        IsBuiltIn = IsBuiltIn,
        BaseTheme = BaseTheme,
        UseCustomPalette = UseCustomPalette,
        WindowBgHex = WindowBgHex,
        DialogBgHex = DialogBgHex,
        SurfaceBgHex = SurfaceBgHex,
        CardBgHex = CardBgHex,
        CardHoverBgHex = CardHoverBgHex,
        InputBgHex = InputBgHex,
        BorderSubtleHex = BorderSubtleHex,
        BorderStrongHex = BorderStrongHex,
        TextPrimaryHex = TextPrimaryHex,
        TextSecondaryHex = TextSecondaryHex,
        TextMutedHex = TextMutedHex,
        PillBgHex = PillBgHex,
        AccentHex = AccentHex,
        SecondaryAccentHex = SecondaryAccentHex,
        WarningHex = WarningHex,
        DangerHex = DangerHex,
        SuccessHex = SuccessHex,
        UseColoredHeaderPill = UseColoredHeaderPill,
        HeaderPillBgHex = HeaderPillBgHex,
        HeaderPillFgHex = HeaderPillFgHex,
        HeaderDotHex = HeaderDotHex,
        HeaderCountBgHex = HeaderCountBgHex,
        HeaderCountFgHex = HeaderCountFgHex,
        WindowCornerRadius = WindowCornerRadius,
        CardCornerRadius = CardCornerRadius,
        ControlCornerRadius = ControlCornerRadius,
        WindowBorderThickness = WindowBorderThickness,
        CardBorderThickness = CardBorderThickness,
        FontFamilyName = FontFamilyName,
        TaskFontSize = TaskFontSize,
        Pattern = Pattern,
        BackgroundOpacity = BackgroundOpacity,
        DisableTransparency = DisableTransparency,
        BackgroundImagePath = BackgroundImagePath,
        BackgroundImageUrl = BackgroundImageUrl,
        BackgroundImageOpacity = BackgroundImageOpacity,
        BackgroundImageStretch = BackgroundImageStretch
    };
}
