using System.Globalization;
using NagMe.Core.Models;

namespace NagMe.Core.Services;

public static class LocalizationCore
{
    public static readonly CultureInfo EnCulture = CultureInfo.GetCultureInfo("en-US");
    public static readonly CultureInfo RuCulture = CultureInfo.GetCultureInfo("ru-RU");

    /// <summary>
    /// Optional platform-specific callback (e.g. reading Windows Geo Name registry key)
    /// to detect whether the OS region is Russia.
    /// </summary>
    public static Func<bool>? PlatformIsRussianRegionProvider { get; set; }

    public static AppLanguage CurrentLanguage { get; private set; } = ResolveEffectiveLanguage(AppLanguage.Auto);

    public static bool IsRussian => CurrentLanguage == AppLanguage.Russian;

    public static CultureInfo CurrentCulture => IsRussian ? RuCulture : EnCulture;

    public static string CurrentLanguageTag => IsRussian ? "ru-RU" : "en-US";

    public static bool DetectSystemRussianRegion()
    {
        try
        {
            if (PlatformIsRussianRegionProvider != null && PlatformIsRussianRegionProvider())
                return true;
        }
        catch
        {
            // Fall through to RegionInfo
        }

        try
        {
            return string.Equals(RegionInfo.CurrentRegion.TwoLetterISORegionName, "RU", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public static AppLanguage ResolveEffectiveLanguage(AppLanguage setting, bool? isSystemRegionRussia = null)
    {
        return setting switch
        {
            AppLanguage.English => AppLanguage.English,
            AppLanguage.Russian => AppLanguage.Russian,
            _ => (isSystemRegionRussia ?? DetectSystemRussianRegion()) ? AppLanguage.Russian : AppLanguage.English
        };
    }

    public static AppLanguage SetLanguage(AppLanguage setting, bool? isSystemRegionRussia = null)
    {
        CurrentLanguage = ResolveEffectiveLanguage(setting, isSystemRegionRussia);
        return CurrentLanguage;
    }
}
