using System.Globalization;
using System.Threading;
using System.Windows;
using System.Windows.Markup;
using Microsoft.Win32;
using NagMe.Core.Models;
using NagMe.Core.Services;

namespace NagMe.App.Services;

public static class LocalizationManager
{
    private const string EnDictSource = "Resources/Strings.en.xaml";
    private const string RuDictSource = "Resources/Strings.ru.xaml";

    public static event Action? LanguageChanged;

    public static bool IsRussian => LocalizationCore.IsRussian;

    public static CultureInfo CurrentCulture => LocalizationCore.CurrentCulture;

    public static bool DetectWindowsRussianRegion()
    {
        try
        {
            var geoName = Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\International\Geo", "Name", null) as string;
            if (string.Equals(geoName?.Trim(), "RU", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        catch
        {
            // Ignore registry errors and fall back to RegionInfo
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

    public static void Apply(AppLanguage setting)
    {
        LocalizationCore.PlatformIsRussianRegionProvider = DetectWindowsRussianRegion;
        var effective = LocalizationCore.SetLanguage(setting, DetectWindowsRussianRegion());
        var culture = LocalizationCore.CurrentCulture;

        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        Thread.CurrentThread.CurrentCulture = culture;
        Thread.CurrentThread.CurrentUICulture = culture;

        var app = System.Windows.Application.Current;
        if (app != null)
        {
            var targetSource = effective == AppLanguage.Russian ? RuDictSource : EnDictSource;
            var newDict = new ResourceDictionary
            {
                Source = new Uri($"pack://application:,,,/NagMe;component/{targetSource}", UriKind.Absolute)
            };

            var merged = app.Resources.MergedDictionaries;
            int existingIdx = -1;
            for (int i = 0; i < merged.Count; i++)
            {
                var src = merged[i].Source?.OriginalString;
                if (src != null && (src.EndsWith("Strings.en.xaml", StringComparison.OrdinalIgnoreCase) ||
                                    src.EndsWith("Strings.ru.xaml", StringComparison.OrdinalIgnoreCase)))
                {
                    existingIdx = i;
                    break;
                }
            }

            if (existingIdx >= 0)
            {
                merged[existingIdx] = newDict;
            }
            else
            {
                merged.Add(newDict);
            }

            var xmlLang = XmlLanguage.GetLanguage(LocalizationCore.CurrentLanguageTag);
            foreach (Window win in app.Windows)
            {
                win.Language = xmlLang;
            }
        }

        LanguageChanged?.Invoke();
    }

    public static string Get(string key)
    {
        var app = System.Windows.Application.Current;
        if (app?.TryFindResource(key) is string s)
            return s;
        return key;
    }

    public static string Format(string key, params object[] args)
    {
        var fmt = Get(key);
        try
        {
            return string.Format(LocalizationCore.CurrentCulture, fmt, args);
        }
        catch
        {
            return fmt;
        }
    }
}
