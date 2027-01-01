using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using NagMe.Core.Models;

namespace NagMe.Core.Services;

public sealed class SkinService
{
    public const string DefaultSkinId = "fluent-default";
    public const string NookCraftbookSkinId = "acnh-nook-craftbook";
    public const string SakuraCraftbookSkinId = "acnh-sakura-craftbook";
    public const string MintCraftbookSkinId = "acnh-mint-craftbook";
    public const string LavenderCraftbookSkinId = "acnh-lavender-craftbook";
    public const string StarlightHudSkinId = "acnh-starlight-hud";

    private const long MaxSkinDownloadBytes = 2 * 1024 * 1024;
    private const long MaxImageDownloadBytes = 8 * 1024 * 1024;

    private static readonly HashSet<string> AllowedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".webp", ".bmp"
    };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private static readonly HttpClient SharedHttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(15)
    };

    private readonly StorageService _storage;

    public SkinService(StorageService storage)
    {
        _storage = storage;
    }

    public static IReadOnlyList<UiSkin> GetBuiltInSkins()
    {
        bool ru = LocalizationCore.IsRussian;
        return new[]
        {
            new UiSkin
            {
                Id = DefaultSkinId,
                Name = ru ? "Fluent 2 (Стандартный)" : "Fluent 2 (Default)",
                Description = ru
                    ? "Современный стиль Windows 11 с поддержкой системной темы и акцента."
                    : "Modern Windows 11 style with system theme and accent color support.",
                Author = "NagMe",
                IsBuiltIn = true,
                BaseTheme = ThemeMode.System,
                UseCustomPalette = false,
                WindowCornerRadius = 14,
                CardCornerRadius = 9,
                ControlCornerRadius = 7,
                WindowBorderThickness = 1,
                CardBorderThickness = 1,
                FontFamilyName = "Segoe UI Variable Text, Segoe UI",
                Pattern = SkinPatternKind.None,
                UseColoredHeaderPill = false
            },
            new UiSkin
            {
                Id = NookCraftbookSkinId,
                Name = ru ? "Nook Craftbook (ACNH Светлый)" : "Nook Craftbook (ACNH Light)",
                Description = ru
                    ? "Тёплый пергамент, кремовые карточки с белой каймой, мандариновый и бирюзовый акценты (Animal Crossing: New Horizons)."
                    : "Warm parchment, cream cards with crisp white borders, tangerine and teal accents (Animal Crossing: New Horizons).",
                Author = "NagMe · Game UI DB #606",
                IsBuiltIn = true,
                BaseTheme = ThemeMode.Light,
                UseCustomPalette = true,
                WindowBgHex = "#F2EBD1",
                DialogBgHex = "#FAF6E6",
                SurfaceBgHex = "#E8DFC4",
                CardBgHex = "#FFFBE6",
                CardHoverBgHex = "#FFF29B",
                InputBgHex = "#FFFDF4",
                BorderSubtleHex = "#FFFFFF",
                BorderStrongHex = "#FFFFFF",
                TextPrimaryHex = "#6E5640",
                TextSecondaryHex = "#8C7458",
                TextMutedHex = "#A39178",
                PillBgHex = "#E3DAC0",
                AccentHex = "#43BFB5",
                SecondaryAccentHex = "#F5821F",
                WarningHex = "#F5821F",
                DangerHex = "#EB5349",
                SuccessHex = "#37A622",
                UseColoredHeaderPill = true,
                HeaderPillBgHex = "#F5821F",
                HeaderPillFgHex = "#FFFFFF",
                HeaderDotHex = "#FFFBE6",
                HeaderCountBgHex = "#5382DF",
                HeaderCountFgHex = "#FFFFFF",
                WindowCornerRadius = 22,
                CardCornerRadius = 15,
                ControlCornerRadius = 12,
                WindowBorderThickness = 3,
                CardBorderThickness = 2,
                FontFamilyName = "Nunito, Quicksand, Candara, Trebuchet MS, Segoe UI",
                Pattern = SkinPatternKind.Leaves,
                BackgroundOpacity = 0.96,
                DisableTransparency = false
            },
            new UiSkin
            {
                Id = SakuraCraftbookSkinId,
                Name = ru ? "Sakura Craftbook (ACNH Сакура)" : "Sakura Craftbook (ACNH Sakura)",
                Description = ru
                    ? "Вариант Nook Craftbook: нежная сакура, розово-кремовые карточки с белой каймой, сливовый текст и весенне-зелёный счётчик."
                    : "Nook Craftbook variant: soft sakura blush, rosy-cream cards with white borders, plum ink, and spring green counter.",
                Author = "NagMe · Game UI DB #606",
                IsBuiltIn = true,
                BaseTheme = ThemeMode.Light,
                UseCustomPalette = true,
                WindowBgHex = "#F8E5E8",
                DialogBgHex = "#FFF4F6",
                SurfaceBgHex = "#F1D4DA",
                CardBgHex = "#FFF9FA",
                CardHoverBgHex = "#FFE3EC",
                InputBgHex = "#FFFDFE",
                BorderSubtleHex = "#FFFFFF",
                BorderStrongHex = "#FFFFFF",
                TextPrimaryHex = "#5E3A43",
                TextSecondaryHex = "#805762",
                TextMutedHex = "#A37E88",
                PillBgHex = "#ECD0D6",
                AccentHex = "#E86F92",
                SecondaryAccentHex = "#68B87E",
                WarningHex = "#EC8B4E",
                DangerHex = "#D94A56",
                SuccessHex = "#4CA86B",
                UseColoredHeaderPill = true,
                HeaderPillBgHex = "#E86F92",
                HeaderPillFgHex = "#FFFFFF",
                HeaderDotHex = "#FFF9FA",
                HeaderCountBgHex = "#68B87E",
                HeaderCountFgHex = "#FFFFFF",
                WindowCornerRadius = 22,
                CardCornerRadius = 15,
                ControlCornerRadius = 12,
                WindowBorderThickness = 3,
                CardBorderThickness = 2,
                FontFamilyName = "Nunito, Quicksand, Candara, Trebuchet MS, Segoe UI",
                Pattern = SkinPatternKind.Leaves,
                BackgroundOpacity = 0.96,
                DisableTransparency = false
            },
            new UiSkin
            {
                Id = MintCraftbookSkinId,
                Name = ru ? "Mint Breeze Craftbook (ACNH Мята)" : "Mint Breeze Craftbook (ACNH Mint)",
                Description = ru
                    ? "Вариант Nook Craftbook: морская мята, светло-мятные карточки с белой каймой, хвойный текст и абрикосовый счётчик."
                    : "Nook Craftbook variant: seafoam mint, airy cards with white borders, pine ink, and apricot counter.",
                Author = "NagMe · Game UI DB #606",
                IsBuiltIn = true,
                BaseTheme = ThemeMode.Light,
                UseCustomPalette = true,
                WindowBgHex = "#DDF1EB",
                DialogBgHex = "#F0FAF7",
                SurfaceBgHex = "#CBE6DE",
                CardBgHex = "#F8FFFC",
                CardHoverBgHex = "#D4F3E8",
                InputBgHex = "#FFFFFF",
                BorderSubtleHex = "#FFFFFF",
                BorderStrongHex = "#FFFFFF",
                TextPrimaryHex = "#2C524B",
                TextSecondaryHex = "#4B756D",
                TextMutedHex = "#71968E",
                PillBgHex = "#C4E2DA",
                AccentHex = "#2FA89B",
                SecondaryAccentHex = "#F2993A",
                WarningHex = "#F2993A",
                DangerHex = "#E35B5B",
                SuccessHex = "#34A853",
                UseColoredHeaderPill = true,
                HeaderPillBgHex = "#2FA89B",
                HeaderPillFgHex = "#FFFFFF",
                HeaderDotHex = "#F8FFFC",
                HeaderCountBgHex = "#F2993A",
                HeaderCountFgHex = "#FFFFFF",
                WindowCornerRadius = 22,
                CardCornerRadius = 15,
                ControlCornerRadius = 12,
                WindowBorderThickness = 3,
                CardBorderThickness = 2,
                FontFamilyName = "Nunito, Quicksand, Candara, Trebuchet MS, Segoe UI",
                Pattern = SkinPatternKind.Leaves,
                BackgroundOpacity = 0.96,
                DisableTransparency = false
            },
            new UiSkin
            {
                Id = LavenderCraftbookSkinId,
                Name = ru ? "Nook Miles Lavender (ACNH Лаванда)" : "Nook Miles Lavender (ACNH Lavender)",
                Description = ru
                    ? "Вариант Nook Craftbook: барвинково-лавандовый фон, облачные карточки с белой каймой, кобальтовая дата и фиалковый счётчик."
                    : "Nook Craftbook variant: periwinkle lavender background, cloud cards with white borders, cobalt date pill, and violet counter.",
                Author = "NagMe · Game UI DB #606",
                IsBuiltIn = true,
                BaseTheme = ThemeMode.Light,
                UseCustomPalette = true,
                WindowBgHex = "#E3E6F8",
                DialogBgHex = "#F4F5FD",
                SurfaceBgHex = "#D5DAEF",
                CardBgHex = "#FAF9FF",
                CardHoverBgHex = "#E4DCFF",
                InputBgHex = "#FFFFFF",
                BorderSubtleHex = "#FFFFFF",
                BorderStrongHex = "#FFFFFF",
                TextPrimaryHex = "#3F3D63",
                TextSecondaryHex = "#625F8A",
                TextMutedHex = "#8684AC",
                PillBgHex = "#D2D6EE",
                AccentHex = "#6E63D6",
                SecondaryAccentHex = "#5382DF",
                WarningHex = "#E59138",
                DangerHex = "#DE5566",
                SuccessHex = "#3E9F72",
                UseColoredHeaderPill = true,
                HeaderPillBgHex = "#5382DF",
                HeaderPillFgHex = "#FFFFFF",
                HeaderDotHex = "#FFF5A8",
                HeaderCountBgHex = "#9B6BD6",
                HeaderCountFgHex = "#FFFFFF",
                WindowCornerRadius = 22,
                CardCornerRadius = 15,
                ControlCornerRadius = 12,
                WindowBorderThickness = 3,
                CardBorderThickness = 2,
                FontFamilyName = "Nunito, Quicksand, Candara, Trebuchet MS, Segoe UI",
                Pattern = SkinPatternKind.Dots,
                BackgroundOpacity = 0.96,
                DisableTransparency = false
            },
            new UiSkin
            {
                Id = StarlightHudSkinId,
                Name = ru ? "Starlight Tent HUD (ACNH Ночной)" : "Starlight Tent HUD (ACNH Night)",
                Description = ru
                    ? "Полупрозрачный полуночный индиго, мягкое золото, масляно-жёлтые метки и бирюза (Animal Crossing: New Horizons)."
                    : "Translucent midnight indigo, warm gold highlights, butter-yellow pills, and teal accents (Animal Crossing: New Horizons).",
                Author = "NagMe · Game UI DB #606",
                IsBuiltIn = true,
                BaseTheme = ThemeMode.Dark,
                UseCustomPalette = true,
                WindowBgHex = "#183A56",
                DialogBgHex = "#15324B",
                SurfaceBgHex = "#1D4464",
                CardBgHex = "#214C70",
                CardHoverBgHex = "#2C608A",
                InputBgHex = "#122B40",
                BorderSubtleHex = "#3D6C91",
                BorderStrongHex = "#78A9CC",
                TextPrimaryHex = "#FFFFFF",
                TextSecondaryHex = "#D2E3F0",
                TextMutedHex = "#95B3C9",
                PillBgHex = "#2D5A7E",
                AccentHex = "#FFC824",
                SecondaryAccentHex = "#43BFB5",
                WarningHex = "#FF7F11",
                DangerHex = "#EB5349",
                SuccessHex = "#43BFB5",
                UseColoredHeaderPill = true,
                HeaderPillBgHex = "#FFF5A8",
                HeaderPillFgHex = "#5A442C",
                HeaderDotHex = "#FF7F11",
                HeaderCountBgHex = "#43BFB5",
                HeaderCountFgHex = "#FFFFFF",
                WindowCornerRadius = 24,
                CardCornerRadius = 15,
                ControlCornerRadius = 12,
                WindowBorderThickness = 1.5,
                CardBorderThickness = 1,
                FontFamilyName = "Nunito, Quicksand, Candara, Trebuchet MS, Segoe UI",
                Pattern = SkinPatternKind.Stars,
                BackgroundOpacity = 0.90,
                DisableTransparency = false
            }
        };
    }

    public List<UiSkin> GetAllSkins()
    {
        var result = GetBuiltInSkins().Select(s => s.Clone()).ToList();
        var builtInIds = new HashSet<string>(result.Select(s => s.Id), StringComparer.OrdinalIgnoreCase);

        try
        {
            if (!Directory.Exists(_storage.SkinsDirectory))
                return result;

            foreach (var file in Directory.GetFiles(_storage.SkinsDirectory, "*.json").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    var json = File.ReadAllText(file);
                    var skin = ParseAndValidateSkinJson(json);
                    if (builtInIds.Contains(skin.Id))
                    {
                        skin.Id = MakeUniqueCustomId(skin.Id, builtInIds);
                    }
                    skin.IsBuiltIn = false;
                    result.Add(skin);
                }
                catch
                {
                    // Skip corrupted skin files without crashing the app
                }
            }
        }
        catch
        {
            // Ignore unreadable directory errors
        }

        return result;
    }

    public UiSkin ResolveSkin(string? skinId)
    {
        var all = GetAllSkins();
        if (!string.IsNullOrWhiteSpace(skinId))
        {
            var found = all.FirstOrDefault(s => string.Equals(s.Id, skinId, StringComparison.OrdinalIgnoreCase));
            if (found != null)
                return found;
        }
        return all[0];
    }

    public UiSkin SaveCustomSkin(UiSkin skin)
    {
        var copy = skin.Clone();
        var builtInIds = new HashSet<string>(GetBuiltInSkins().Select(s => s.Id), StringComparer.OrdinalIgnoreCase);

        copy.Name = SanitizeText(copy.Name, LocalizationCore.IsRussian ? "Мой скин" : "My Skin", 60);
        copy.Description = SanitizeText(copy.Description, LocalizationCore.IsRussian ? "Пользовательский скин оформления" : "Custom interface skin", 200);
        copy.Author = string.IsNullOrWhiteSpace(copy.Author) ? null : SanitizeText(copy.Author, "", 60);
        copy.IsBuiltIn = false;

        var rawId = string.IsNullOrWhiteSpace(copy.Id) ? Slugify(copy.Name) : Slugify(copy.Id);
        if (string.IsNullOrWhiteSpace(rawId) || builtInIds.Contains(rawId))
        {
            rawId = MakeUniqueCustomId(string.IsNullOrWhiteSpace(rawId) ? "custom-skin" : rawId, builtInIds);
        }
        copy.Id = rawId;
        NormalizeSkin(copy);

        Directory.CreateDirectory(_storage.SkinsDirectory);
        var path = Path.Combine(_storage.SkinsDirectory, $"{copy.Id}.json");
        WriteTextAtomic(path, JsonSerializer.Serialize(copy, JsonOptions));
        return copy;
    }

    public bool DeleteCustomSkin(string skinId)
    {
        if (string.IsNullOrWhiteSpace(skinId))
            return false;

        var builtInIds = new HashSet<string>(GetBuiltInSkins().Select(s => s.Id), StringComparer.OrdinalIgnoreCase);
        if (builtInIds.Contains(skinId))
            return false;

        var safeId = Slugify(skinId);
        if (string.IsNullOrWhiteSpace(safeId))
            return false;

        var path = Path.Combine(_storage.SkinsDirectory, $"{safeId}.json");
        if (!File.Exists(path))
            return false;

        File.Delete(path);
        return true;
    }

    public void ExportSkinToFile(UiSkin skin, string destinationPath)
    {
        var export = skin.Clone();
        export.IsBuiltIn = false;
        NormalizeSkin(export);
        WriteTextAtomic(destinationPath, JsonSerializer.Serialize(export, JsonOptions));
    }

    public UiSkin ImportSkinFromFile(string sourcePath)
    {
        var json = File.ReadAllText(sourcePath);
        var skin = ParseAndValidateSkinJson(json);
        return SaveCustomSkin(skin);
    }

    public static UiSkin ParseAndValidateSkinJson(string json)
    {
        var list = ParseSkinsJson(json);
        return list[0];
    }

    public static List<UiSkin> ParseSkinsJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new InvalidDataException(LocalizationCore.IsRussian ? "Файл скина пуст." : "Skin file is empty.");

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var results = new List<UiSkin>();

        if (root.ValueKind == JsonValueKind.Array)
        {
            foreach (var elem in root.EnumerateArray())
            {
                if (elem.ValueKind != JsonValueKind.Object)
                    continue;
                var skin = JsonSerializer.Deserialize<UiSkin>(elem.GetRawText(), JsonOptions);
                if (skin != null)
                {
                    NormalizeSkin(skin);
                    results.Add(skin);
                }
            }
        }
        else if (root.ValueKind == JsonValueKind.Object)
        {
            var skin = JsonSerializer.Deserialize<UiSkin>(json, JsonOptions);
            if (skin != null)
            {
                NormalizeSkin(skin);
                results.Add(skin);
            }
        }
        else
        {
            throw new InvalidDataException(LocalizationCore.IsRussian
                ? "Ожидался JSON-объект или массив скинов."
                : "Expected a JSON object or an array of skins.");
        }

        if (results.Count == 0)
            throw new InvalidDataException(LocalizationCore.IsRussian
                ? "В JSON не найдено ни одного корректного скина."
                : "No valid skins found in JSON.");

        return results;
    }

    public async Task<List<UiSkin>> DownloadSkinsFromUrlAsync(string url, CancellationToken ct = default)
    {
        var uri = ValidateHttpUri(url);
        using var response = await SharedHttpClient.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        var bytes = await ReadBytesWithLimitAsync(response, MaxSkinDownloadBytes, ct).ConfigureAwait(false);
        var json = Encoding.UTF8.GetString(bytes);
        var parsed = ParseSkinsJson(json);

        var saved = new List<UiSkin>();
        foreach (var skin in parsed)
        {
            if (!string.IsNullOrWhiteSpace(skin.BackgroundImageUrl) &&
                Uri.TryCreate(skin.BackgroundImageUrl, UriKind.Absolute, out var bgUri) &&
                bgUri.Scheme is "http" or "https")
            {
                try
                {
                    skin.BackgroundImagePath = await DownloadBackgroundImageFromUrlAsync(skin.BackgroundImageUrl, ct).ConfigureAwait(false);
                }
                catch
                {
                    // Keep skin even if its optional background URL is unreachable
                }
            }
            saved.Add(SaveCustomSkin(skin));
        }
        return saved;
    }

    public string ImportBackgroundImageFromFile(string sourceFilePath)
    {
        if (!File.Exists(sourceFilePath))
            throw new FileNotFoundException(
                LocalizationCore.IsRussian ? "Файл изображения не найден." : "Image file not found.",
                sourceFilePath);

        var ext = Path.GetExtension(sourceFilePath);
        if (!AllowedImageExtensions.Contains(ext))
            throw new InvalidDataException(LocalizationCore.IsRussian
                ? "Поддерживаются только изображения PNG, JPG, WEBP и BMP."
                : "Only PNG, JPG, WEBP, and BMP images are supported.");

        Directory.CreateDirectory(_storage.BackgroundsDirectory);
        var fileName = $"bg-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..6]}{ext.ToLowerInvariant()}";
        var destPath = Path.Combine(_storage.BackgroundsDirectory, fileName);
        File.Copy(sourceFilePath, destPath, overwrite: true);
        return destPath;
    }

    public async Task<string> DownloadBackgroundImageFromUrlAsync(string url, CancellationToken ct = default)
    {
        var uri = ValidateHttpUri(url);
        using var response = await SharedHttpClient.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        var bytes = await ReadBytesWithLimitAsync(response, MaxImageDownloadBytes, ct).ConfigureAwait(false);
        var ext = InferImageExtension(response.Content.Headers.ContentType?.MediaType, uri.AbsolutePath);

        Directory.CreateDirectory(_storage.BackgroundsDirectory);
        var fileName = $"bg-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..6]}{ext}";
        var destPath = Path.Combine(_storage.BackgroundsDirectory, fileName);
        await File.WriteAllBytesAsync(destPath, bytes, ct).ConfigureAwait(false);
        return destPath;
    }

    private static void NormalizeSkin(UiSkin skin)
    {
        skin.Name = SanitizeText(skin.Name, LocalizationCore.IsRussian ? "Пользовательский скин" : "Custom Skin", 60);
        skin.Description = SanitizeText(skin.Description, string.Empty, 200);
        skin.FontFamilyName = SanitizeText(skin.FontFamilyName, "Segoe UI Variable Text, Segoe UI", 120);
        if (skin.TaskFontSize.HasValue)
            skin.TaskFontSize = Math.Clamp(skin.TaskFontSize.Value, 10.0, 22.0);
        if (skin.BackgroundOpacity.HasValue)
            skin.BackgroundOpacity = Math.Clamp(skin.BackgroundOpacity.Value, 0.25, 1.0);
        if (skin.BackgroundImageOpacity.HasValue)
            skin.BackgroundImageOpacity = Math.Clamp(skin.BackgroundImageOpacity.Value, 0.05, 1.0);
        skin.WindowCornerRadius = Math.Clamp(skin.WindowCornerRadius, 0, 32);
        skin.CardCornerRadius = Math.Clamp(skin.CardCornerRadius, 0, 24);
        skin.ControlCornerRadius = Math.Clamp(skin.ControlCornerRadius, 0, 20);
        skin.WindowBorderThickness = Math.Clamp(skin.WindowBorderThickness, 0, 5);
        skin.CardBorderThickness = Math.Clamp(skin.CardBorderThickness, 0, 4);
    }

    private static Uri ValidateHttpUri(string url)
    {
        if (string.IsNullOrWhiteSpace(url) ||
            !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidDataException(LocalizationCore.IsRussian
                ? "Введите корректную ссылку, начинающуюся с http:// или https://."
                : "Enter a valid URL starting with http:// or https://.");
        }
        return uri;
    }

    private static async Task<byte[]> ReadBytesWithLimitAsync(HttpResponseMessage response, long maxBytes, CancellationToken ct)
    {
        if (response.Content.Headers.ContentLength is long len && len > maxBytes)
            throw new InvalidDataException(LocalizationCore.IsRussian
                ? $"Файл превышает допустимый размер ({maxBytes / (1024 * 1024)} МБ)."
                : $"File exceeds maximum allowed size ({maxBytes / (1024 * 1024)} MB).");

        using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var ms = new MemoryStream();
        var buffer = new byte[16384];
        int read;
        while ((read = await stream.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
        {
            if (ms.Length + read > maxBytes)
                throw new InvalidDataException(LocalizationCore.IsRussian
                    ? $"Файл превышает допустимый размер ({maxBytes / (1024 * 1024)} МБ)."
                    : $"File exceeds maximum allowed size ({maxBytes / (1024 * 1024)} MB).");
            ms.Write(buffer, 0, read);
        }
        return ms.ToArray();
    }

    private static string InferImageExtension(string? mediaType, string path)
    {
        var byMime = mediaType?.ToLowerInvariant() switch
        {
            "image/png" => ".png",
            "image/jpeg" or "image/jpg" => ".jpg",
            "image/webp" => ".webp",
            "image/bmp" => ".bmp",
            _ => null
        };
        if (byMime != null)
            return byMime;

        var ext = Path.GetExtension(path);
        return AllowedImageExtensions.Contains(ext) ? ext.ToLowerInvariant() : ".png";
    }

    private static string Slugify(string value)
    {
        var lower = value.Trim().ToLowerInvariant();
        var cleaned = Regex.Replace(lower, @"[^a-z0-9\-_]+", "-").Trim('-', '_');
        if (cleaned.Length > 48)
            cleaned = cleaned[..48].TrimEnd('-', '_');
        return string.IsNullOrWhiteSpace(cleaned) ? $"skin-{Guid.NewGuid().ToString("N")[..6]}" : cleaned;
    }

    private static string MakeUniqueCustomId(string baseSlug, HashSet<string> reserved)
    {
        var candidate = Slugify(baseSlug);
        if (!reserved.Contains(candidate))
            return candidate;
        return $"{candidate}-{Guid.NewGuid().ToString("N")[..5]}";
    }

    private static string SanitizeText(string? value, string fallback, int maxLen)
    {
        if (string.IsNullOrWhiteSpace(value))
            return fallback;
        var trimmed = value.Trim();
        return trimmed.Length <= maxLen ? trimmed : trimmed[..maxLen];
    }

    private static void WriteTextAtomic(string path, string content)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            Directory.CreateDirectory(dir);
        var temp = $"{path}.tmp-{Guid.NewGuid():N}";
        File.WriteAllText(temp, content, new UTF8Encoding(false));
        File.Move(temp, path, overwrite: true);
    }
}
