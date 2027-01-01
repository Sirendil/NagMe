using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using NagMe.App.Interop;
using NagMe.App.Services;
using NagMe.Core.Models;
using NagMe.Core.Services;
using Forms = System.Windows.Forms;
using MediaBrush = System.Windows.Media.Brush;
using MediaColor = System.Windows.Media.Color;
using MediaFontFamily = System.Windows.Media.FontFamily;
using MediaFonts = System.Windows.Media.Fonts;
using Button = System.Windows.Controls.Button;
using AppThemeMode = NagMe.Core.Models.ThemeMode;

namespace NagMe.App.Views;

public partial class SettingsWindow : Window
{
    private static readonly string[] Win11Swatches =
    {
        "#0078D4", "#0063B1", "#0099BC", "#00B7C3",
        "#00CC6A", "#10893E", "#7A7574", "#8764B8",
        "#B146C2", "#E3008C", "#E74856", "#FF8C00"
    };

    private sealed class SkinOptionItem
    {
        public required UiSkin Skin { get; init; }
        public string DisplayName => Skin.IsBuiltIn
            ? Skin.Name
            : $"{Skin.Name}{LocalizationManager.Get("Str_Settings_CustomSkinSuffix")}";
        public MediaBrush WindowPreviewBrush { get; init; } = System.Windows.Media.Brushes.Gray;
        public MediaBrush CardPreviewBrush { get; init; } = System.Windows.Media.Brushes.LightGray;
        public MediaBrush AccentPreviewBrush { get; init; } = System.Windows.Media.Brushes.DodgerBlue;
    }

    private sealed class FontOptionItem
    {
        public required string DisplayName { get; init; }
        public string? FamilyName { get; init; }
        public required MediaFontFamily PreviewFontFamily { get; init; }
    }

    private readonly AppSettings _settings;
    private readonly StorageService _storage;
    private readonly SkinService _skinService;
    private readonly ThemeManager _themeManager;
    private readonly SoundPlayerService _soundPlayer;
    private readonly Action _onSettingsChanged;
    private readonly Action<BackupBundle> _onBackupImported;
    private bool _loading = true;
    private List<SkinOptionItem> _skinOptions = new();
    private List<FontOptionItem> _fontOptions = new();

    public SettingsWindow(
        AppSettings settings,
        StorageService storage,
        SkinService skinService,
        ThemeManager themeManager,
        SoundPlayerService soundPlayer,
        Action onSettingsChanged,
        Action<BackupBundle> onBackupImported)
    {
        InitializeComponent();
        _settings = settings;
        _storage = storage;
        _skinService = skinService;
        _themeManager = themeManager;
        _soundPlayer = soundPlayer;
        _onSettingsChanged = onSettingsChanged;
        _onBackupImported = onBackupImported;

        LoadFontOptions();
        LoadSkinsList();
        LoadValues();
        BuildAccentSwatches();
        _loading = false;
    }

    private void LoadFontOptions()
    {
        var items = new List<FontOptionItem>
        {
            new()
            {
                DisplayName = LocalizationManager.Get("Str_Settings_FontDefaultSkin"),
                FamilyName = null,
                PreviewFontFamily = new MediaFontFamily("Segoe UI Variable Text, Segoe UI")
            }
        };

        foreach (var ff in MediaFonts.SystemFontFamilies.OrderBy(f => f.Source, StringComparer.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(ff.Source))
                continue;
            items.Add(new FontOptionItem
            {
                DisplayName = ff.Source,
                FamilyName = ff.Source,
                PreviewFontFamily = ff
            });
        }

        _fontOptions = items;
        FontFamilyCombo.ItemsSource = _fontOptions;
    }

    public void SyncFromSettings()
    {
        _loading = true;
        try
        {
            LoadSkinsList();
            LoadValues();
            BuildAccentSwatches();
        }
        finally
        {
            _loading = false;
        }
    }

    private void LoadSkinsList()
    {
        var skins = _skinService.GetAllSkins();
        _skinOptions = skins.Select(s =>
        {
            var winColor = s.UseCustomPalette
                ? ThemeManager.ParseHexColor(s.WindowBgHex, MediaColor.FromRgb(0x1E, 0x1F, 0x24))
                : MediaColor.FromRgb(0x1E, 0x24, 0x30);
            var cardColor = s.UseCustomPalette
                ? ThemeManager.ParseHexColor(s.CardBgHex, MediaColor.FromRgb(0x2D, 0x2F, 0x37))
                : MediaColor.FromRgb(0x32, 0x38, 0x46);
            var accentColor = s.UseCustomPalette
                ? ThemeManager.ParseHexColor(s.AccentHex, MediaColor.FromRgb(0x00, 0x78, 0xD4))
                : MediaColor.FromRgb(0x00, 0x78, 0xD4);

            var wb = new SolidColorBrush(winColor); wb.Freeze();
            var cb = new SolidColorBrush(cardColor); cb.Freeze();
            var ab = new SolidColorBrush(accentColor); ab.Freeze();

            return new SkinOptionItem
            {
                Skin = s,
                WindowPreviewBrush = wb,
                CardPreviewBrush = cb,
                AccentPreviewBrush = ab
            };
        }).ToList();

        SkinCombo.ItemsSource = _skinOptions;
        var active = _skinOptions.FirstOrDefault(o => string.Equals(o.Skin.Id, _settings.ActiveSkinId, StringComparison.OrdinalIgnoreCase))
                     ?? _skinOptions.FirstOrDefault();
        SkinCombo.SelectedItem = active;
        UpdateSkinDetails(active?.Skin);
    }

    private void UpdateSkinDetails(UiSkin? skin)
    {
        if (skin == null)
        {
            SkinDescriptionText.Text = string.Empty;
            DeleteSkinBtn.IsEnabled = false;
            return;
        }

        SkinDescriptionText.Text = string.IsNullOrWhiteSpace(skin.Author)
            ? skin.Description
            : $"{skin.Description} · {skin.Author}";
        DeleteSkinBtn.IsEnabled = !skin.IsBuiltIn;
        UpdatePaletteControlsState();
    }

    private void UpdatePaletteControlsState()
    {
        if (PaletteSettingsSection == null || PaletteControlsGroup == null ||
            PaletteStatusBadge == null || PaletteStatusText == null || PaletteLockedHintBar == null)
            return;

        var skin = _skinService.ResolveSkin(_settings.ActiveSkinId);
        bool paletteEditable = !skin.UseCustomPalette;

        PaletteControlsGroup.IsEnabled = paletteEditable;
        PaletteControlsGroup.Opacity = paletteEditable ? 1.0 : 0.40;

        if (paletteEditable)
        {
            PaletteSettingsSection.Background = (MediaBrush)FindResource("AccentSubtleBrush");
            PaletteSettingsSection.BorderBrush = (MediaBrush)FindResource("AccentBrush");
            PaletteStatusBadge.Background = (MediaBrush)FindResource("AccentBrush");
            PaletteStatusText.Foreground = (MediaBrush)FindResource("AccentTextBrush");
            PaletteStatusText.Text = LocalizationManager.Get("Str_Settings_PaletteActive");
            PaletteLockedHintBar.Visibility = Visibility.Collapsed;
        }
        else
        {
            PaletteSettingsSection.Background = System.Windows.Media.Brushes.Transparent;
            PaletteSettingsSection.BorderBrush = (MediaBrush)FindResource("BorderSubtleBrush");
            PaletteStatusBadge.Background = (MediaBrush)FindResource("PillBgBrush");
            PaletteStatusText.Foreground = (MediaBrush)FindResource("TextMutedBrush");
            PaletteStatusText.Text = LocalizationManager.Get("Str_Settings_PaletteLocked");
            PaletteLockedHintText.Text = LocalizationManager.Format("Str_Settings_PaletteLockedHint", skin.Name);
            PaletteLockedHintBar.Visibility = Visibility.Visible;
        }
    }

    private void SwitchToFluentSkin_Click(object sender, RoutedEventArgs e)
    {
        var fluentOption = _skinOptions.FirstOrDefault(o =>
            string.Equals(o.Skin.Id, SkinService.DefaultSkinId, StringComparison.OrdinalIgnoreCase));
        if (fluentOption != null)
        {
            SkinCombo.SelectedItem = fluentOption;
            SettingsTabAppearance.IsChecked = true;
        }
    }

    private void SettingsTab_Changed(object sender, RoutedEventArgs e)
    {
        if (PanelSkinsTab == null || PanelAppearanceTab == null || PanelWidgetTab == null || PanelSoundDataTab == null)
            return;

        PanelSkinsTab.Visibility = SettingsTabSkins.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelAppearanceTab.Visibility = SettingsTabAppearance.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelWidgetTab.Visibility = SettingsTabWidget.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelSoundDataTab.Visibility = SettingsTabSoundData.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        SettingsScrollViewer?.ScrollToTop();
    }

    private void LoadValues()
    {
        ThemeSystemRadio.IsChecked = _settings.Theme == AppThemeMode.System;
        ThemeDarkRadio.IsChecked = _settings.Theme == AppThemeMode.Dark;
        ThemeLightRadio.IsChecked = _settings.Theme == AppThemeMode.Light;

        UseSystemAccentCheck.IsChecked = _settings.UseSystemAccentColor;
        AccentHexBox.Text = _settings.AccentColorHex;
        CustomAccentPanel.IsEnabled = !_settings.UseSystemAccentColor;
        CustomAccentPanel.Opacity = _settings.UseSystemAccentColor ? 0.5 : 1.0;
        UpdateAccentPreview();

        var selectedFont = string.IsNullOrWhiteSpace(_settings.CustomFontFamily)
            ? _fontOptions.FirstOrDefault()
            : _fontOptions.FirstOrDefault(f => string.Equals(f.FamilyName, _settings.CustomFontFamily, StringComparison.OrdinalIgnoreCase))
              ?? _fontOptions.FirstOrDefault();
        FontFamilyCombo.SelectedItem = selectedFont;

        TaskFontSizeSlider.Value = Math.Clamp(_settings.TaskFontSize, 10.0, 22.0);
        TaskFontSizeValueText.Text = $"{_settings.TaskFontSize:0.#} px";

        OpacitySlider.Value = _settings.BackgroundOpacity;
        DisableTransparencyCheck.IsChecked = _settings.DisableTransparency;
        GhostHoverCheck.IsChecked = _settings.GhostHoverMode;
        GhostOpacitySlider.Value = Math.Clamp(_settings.GhostIdleOpacity, 0.0, 0.50);
        GhostOpacityValueText.Text = $"{Math.Round(_settings.GhostIdleOpacity * 100)}%";
        GhostOpacityPanel.Visibility = _settings.GhostHoverMode ? Visibility.Visible : Visibility.Collapsed;
        UpdateTransparencyUiState();
        UpdateBgImageUiState();
        UpdatePaletteControlsState();

        SelectComboByTag(LanguageCombo, _settings.Language.ToString());
        ModeDesktopRadio.IsChecked = _settings.WindowMode == WidgetWindowMode.DesktopPinned;
        ModeFloatingRadio.IsChecked = _settings.WindowMode == WidgetWindowMode.Floating;
        TopmostCheck.IsChecked = _settings.AlwaysOnTop;
        TopmostCheck.IsEnabled = true;
        LockPosCheck.IsChecked = _settings.LockPosition;
        StartupCheck.IsChecked = _settings.StartWithWindows;
        HotkeyCheck.IsChecked = _settings.GlobalHotkeyEnabled;

        DayStartCombo.SelectedIndex = Math.Clamp(_settings.DayStartHour, 0, 6);
        RolloverPolicyCombo.SelectedIndex = _settings.RecurringRolloverPolicy == UncompletedRecurringPolicy.KeepOverdueNoDuplicate ? 1 : 0;

        DisplayModeCombo.SelectedIndex = _settings.ReminderDisplay switch
        {
            ReminderDisplayMode.PopupOnly => 1,
            ReminderDisplayMode.WindowsNotificationOnly => 2,
            _ => 0
        };

        SelectComboByTag(SoundCombo, _settings.DefaultSound.ToString());
        CustomSoundPathBox.Text = _settings.CustomSoundPath ?? "";
        CustomSoundPanel.Visibility = _settings.DefaultSound == BuiltInSound.CustomFile ? Visibility.Visible : Visibility.Collapsed;

        VolumeSlider.Value = _settings.SoundVolume;
        VolumeValueText.Text = $"{Math.Round(_settings.SoundVolume * 100)}%";

        DataDirText.Text = _storage.DataDirectory;
    }

    private void UpdateBgImageUiState()
    {
        bool hasImage = !string.IsNullOrWhiteSpace(_settings.BackgroundImagePath) && File.Exists(_settings.BackgroundImagePath);
        BgImageStatusText.Text = hasImage
            ? Path.GetFileName(_settings.BackgroundImagePath)
            : LocalizationManager.Get("Str_Settings_BgNotSelected");
        ClearBgImageBtn.IsEnabled = hasImage;
        BgImageOptionsPanel.Visibility = hasImage ? Visibility.Visible : Visibility.Collapsed;
        BgImageOpacitySlider.Value = Math.Clamp(_settings.BackgroundImageOpacity, 0.05, 1.0);
        BgImageOpacityValueText.Text = $"{Math.Round(_settings.BackgroundImageOpacity * 100)}%";
        SelectComboByTag(BgImageStretchCombo, _settings.BackgroundImageStretch.ToString());
    }

    private void BuildAccentSwatches()
    {
        AccentSwatchesPanel.Children.Clear();
        foreach (var hex in Win11Swatches)
        {
            bool selected = string.Equals(_settings.AccentColorHex, hex, StringComparison.OrdinalIgnoreCase);
            var btn = new Button
            {
                Width = 26,
                Height = 26,
                Margin = new Thickness(0, 0, 6, 6),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = hex
            };

            var border = new Border
            {
                CornerRadius = new CornerRadius(7),
                Background = new SolidColorBrush(ThemeManager.ParseHexColor(hex, Colors.DodgerBlue)),
                BorderThickness = new Thickness(selected ? 2.2 : 1),
                BorderBrush = selected
                    ? (MediaBrush)FindResource("TextPrimaryBrush")
                    : (MediaBrush)FindResource("BorderSubtleBrush")
            };

            var template = new ControlTemplate(typeof(Button));
            template.VisualTree = new FrameworkElementFactory(typeof(ContentPresenter));
            btn.Template = template;
            btn.Content = border;
            btn.Click += (_, _) =>
            {
                AccentHexBox.Text = hex;
                _settings.AccentColorHex = hex;
                UpdateAccentPreview();
                BuildAccentSwatches();
                NotifyChanged();
            };

            AccentSwatchesPanel.Children.Add(btn);
        }
    }

    private void UpdateAccentPreview()
    {
        var color = ThemeManager.ParseHexColor(_settings.AccentColorHex, MediaColor.FromRgb(0x00, 0x78, 0xD4));
        AccentPreviewBox.Background = new SolidColorBrush(color);
    }

    private void NotifyChanged()
    {
        if (_loading)
            return;
        _onSettingsChanged();
        UpdatePaletteControlsState();
    }

    // Skins Management
    private void SkinCombo_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        if (SkinCombo.SelectedItem is not SkinOptionItem opt)
            return;

        var skin = opt.Skin;
        _settings.ActiveSkinId = skin.Id;
        UpdateSkinDetails(skin);

        _loading = true;
        try
        {
            if (skin.UseCustomPalette)
            {
                _settings.Theme = skin.BaseTheme;
                if (!string.IsNullOrWhiteSpace(skin.AccentHex))
                {
                    _settings.UseSystemAccentColor = false;
                    _settings.AccentColorHex = skin.AccentHex;
                }
            }
            else if (string.Equals(skin.Id, SkinService.DefaultSkinId, StringComparison.OrdinalIgnoreCase))
            {
                _settings.Theme = skin.BaseTheme;
            }

            _settings.CustomFontFamily = null;
            if (skin.TaskFontSize.HasValue)
                _settings.TaskFontSize = skin.TaskFontSize.Value;
            if (skin.BackgroundOpacity.HasValue)
                _settings.BackgroundOpacity = skin.BackgroundOpacity.Value;
            if (skin.DisableTransparency.HasValue)
                _settings.DisableTransparency = skin.DisableTransparency.Value;
            if (!string.IsNullOrWhiteSpace(skin.BackgroundImagePath) && File.Exists(skin.BackgroundImagePath))
                _settings.BackgroundImagePath = skin.BackgroundImagePath;
            if (skin.BackgroundImageOpacity.HasValue)
                _settings.BackgroundImageOpacity = skin.BackgroundImageOpacity.Value;
            if (skin.BackgroundImageStretch.HasValue)
                _settings.BackgroundImageStretch = skin.BackgroundImageStretch.Value;

            LoadValues();
            BuildAccentSwatches();
        }
        finally
        {
            _loading = false;
        }

        NotifyChanged();
    }

    private void ToggleSaveSkin_Click(object sender, RoutedEventArgs e)
    {
        DownloadSkinPanel.Visibility = Visibility.Collapsed;
        bool open = SaveSkinPanel.Visibility != Visibility.Visible;
        SaveSkinPanel.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        if (open)
        {
            SkinNameBox.Text = string.Empty;
            SkinNameBox.Focus();
        }
    }

    private void CancelSaveSkin_Click(object sender, RoutedEventArgs e) => SaveSkinPanel.Visibility = Visibility.Collapsed;

    private void ConfirmSaveSkin_Click(object sender, RoutedEventArgs e)
    {
        var name = SkinNameBox.Text.Trim();
        if (string.IsNullOrEmpty(name))
        {
            System.Windows.MessageBox.Show(LocalizationManager.Get("Str_Settings_ErrSkinName"), "NagMe", MessageBoxButton.OK, MessageBoxImage.Warning);
            SkinNameBox.Focus();
            return;
        }

        try
        {
            var captured = _themeManager.CaptureCurrentSkin(_settings, name);
            var saved = _skinService.SaveCustomSkin(captured);
            _settings.ActiveSkinId = saved.Id;
            SaveSkinPanel.Visibility = Visibility.Collapsed;

            _loading = true;
            try
            {
                LoadSkinsList();
            }
            finally
            {
                _loading = false;
            }
            NotifyChanged();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(LocalizationManager.Format("Str_Settings_ErrSkinSave", ex.Message), "NagMe", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ToggleDownloadSkin_Click(object sender, RoutedEventArgs e)
    {
        SaveSkinPanel.Visibility = Visibility.Collapsed;
        bool open = DownloadSkinPanel.Visibility != Visibility.Visible;
        DownloadSkinPanel.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        SkinNetworkStatusText.Visibility = Visibility.Collapsed;
        if (open)
        {
            SkinUrlBox.Focus();
        }
    }

    private void CancelDownloadSkin_Click(object sender, RoutedEventArgs e) => DownloadSkinPanel.Visibility = Visibility.Collapsed;

    private async void ConfirmDownloadSkin_Click(object sender, RoutedEventArgs e)
    {
        var url = SkinUrlBox.Text.Trim();
        if (string.IsNullOrEmpty(url))
        {
            ShowSkinStatus(LocalizationManager.Get("Str_Settings_ErrSkinUrl"), isError: true);
            return;
        }

        ConfirmDownloadSkinBtn.IsEnabled = false;
        ShowSkinStatus(LocalizationManager.Get("Str_Common_Loading"), isError: false);

        try
        {
            var downloaded = await _skinService.DownloadSkinsFromUrlAsync(url);
            if (downloaded.Count > 0)
            {
                var first = downloaded[0];
                _settings.ActiveSkinId = first.Id;
                _loading = true;
                try
                {
                    LoadSkinsList();
                    ApplySkinSettingsToLocalState(first);
                    LoadValues();
                    BuildAccentSwatches();
                }
                finally
                {
                    _loading = false;
                }
                NotifyChanged();
                ShowSkinStatus(LocalizationManager.Format("Str_Settings_SkinDownloaded", downloaded.Count, first.Name), isError: false);
            }
        }
        catch (Exception ex)
        {
            ShowSkinStatus(LocalizationManager.Format("Str_Settings_ErrDownload", ex.Message), isError: true);
        }
        finally
        {
            ConfirmDownloadSkinBtn.IsEnabled = true;
        }
    }

    private void ShowSkinStatus(string text, bool isError)
    {
        SkinNetworkStatusText.Text = text;
        SkinNetworkStatusText.Foreground = (MediaBrush)FindResource(isError ? "DangerBrush" : "TextSecondaryBrush");
        SkinNetworkStatusText.Visibility = Visibility.Visible;
    }

    private void ApplySkinSettingsToLocalState(UiSkin skin)
    {
        if (skin.UseCustomPalette)
        {
            _settings.Theme = skin.BaseTheme;
            if (!string.IsNullOrWhiteSpace(skin.AccentHex))
            {
                _settings.UseSystemAccentColor = false;
                _settings.AccentColorHex = skin.AccentHex;
            }
        }
        _settings.CustomFontFamily = null;
        if (skin.TaskFontSize.HasValue)
            _settings.TaskFontSize = skin.TaskFontSize.Value;
        if (skin.BackgroundOpacity.HasValue)
            _settings.BackgroundOpacity = skin.BackgroundOpacity.Value;
        if (skin.DisableTransparency.HasValue)
            _settings.DisableTransparency = skin.DisableTransparency.Value;
        if (!string.IsNullOrWhiteSpace(skin.BackgroundImagePath) && File.Exists(skin.BackgroundImagePath))
            _settings.BackgroundImagePath = skin.BackgroundImagePath;
        if (skin.BackgroundImageOpacity.HasValue)
            _settings.BackgroundImageOpacity = skin.BackgroundImageOpacity.Value;
        if (skin.BackgroundImageStretch.HasValue)
            _settings.BackgroundImageStretch = skin.BackgroundImageStretch.Value;
    }

    private void ImportSkinFile_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new Forms.OpenFileDialog
        {
            Filter = LocalizationManager.Get("Str_Settings_SkinFilter"),
            Title = LocalizationManager.Get("Str_Settings_SkinImportTitle")
        };
        if (dialog.ShowDialog() != Forms.DialogResult.OK)
            return;

        try
        {
            var imported = _skinService.ImportSkinFromFile(dialog.FileName);
            _settings.ActiveSkinId = imported.Id;
            _loading = true;
            try
            {
                LoadSkinsList();
                ApplySkinSettingsToLocalState(imported);
                LoadValues();
                BuildAccentSwatches();
            }
            finally
            {
                _loading = false;
            }
            NotifyChanged();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(LocalizationManager.Format("Str_Settings_ErrSkinImport", ex.Message), "NagMe", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ExportSkinFile_Click(object sender, RoutedEventArgs e)
    {
        var active = (SkinCombo.SelectedItem as SkinOptionItem)?.Skin ?? _skinService.ResolveSkin(_settings.ActiveSkinId);
        using var dialog = new Forms.SaveFileDialog
        {
            Filter = LocalizationManager.Get("Str_Settings_SkinExportFilter"),
            FileName = $"{(string.IsNullOrWhiteSpace(active.Id) ? "nagme-skin" : active.Id)}.json",
            Title = LocalizationManager.Get("Str_Settings_SkinExportTitle")
        };
        if (dialog.ShowDialog() != Forms.DialogResult.OK)
            return;

        try
        {
            _skinService.ExportSkinToFile(active, dialog.FileName);
            System.Windows.MessageBox.Show(LocalizationManager.Get("Str_Settings_SkinExported"), "NagMe", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(LocalizationManager.Format("Str_Settings_ErrSkinExport", ex.Message), "NagMe", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void DeleteSkin_Click(object sender, RoutedEventArgs e)
    {
        if (SkinCombo.SelectedItem is not SkinOptionItem opt || opt.Skin.IsBuiltIn)
            return;

        var confirm = System.Windows.MessageBox.Show(
            LocalizationManager.Format("Str_Settings_SkinDeleteConfirm", opt.Skin.Name),
            "NagMe",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes)
            return;

        _skinService.DeleteCustomSkin(opt.Skin.Id);
        _settings.ActiveSkinId = SkinService.DefaultSkinId;
        _loading = true;
        try
        {
            LoadSkinsList();
            LoadValues();
            BuildAccentSwatches();
        }
        finally
        {
            _loading = false;
        }
        NotifyChanged();
    }

    // Background Image Controls
    private void BrowseBgImage_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new Forms.OpenFileDialog
        {
            Filter = LocalizationManager.Get("Str_Settings_BgFilter"),
            Title = LocalizationManager.Get("Str_Settings_BgDialogTitle")
        };
        if (dialog.ShowDialog() != Forms.DialogResult.OK)
            return;

        try
        {
            var localPath = _skinService.ImportBackgroundImageFromFile(dialog.FileName);
            _settings.BackgroundImagePath = localPath;
            _loading = true;
            try { UpdateBgImageUiState(); } finally { _loading = false; }
            NotifyChanged();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(LocalizationManager.Format("Str_Settings_ErrBgLoad", ex.Message), "NagMe", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ToggleBgUrl_Click(object sender, RoutedEventArgs e)
    {
        bool open = BgUrlPanel.Visibility != Visibility.Visible;
        BgUrlPanel.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        BgUrlStatusText.Visibility = Visibility.Collapsed;
        if (open) BgImageUrlBox.Focus();
    }

    private void CancelBgUrl_Click(object sender, RoutedEventArgs e) => BgUrlPanel.Visibility = Visibility.Collapsed;

    private async void ConfirmBgUrl_Click(object sender, RoutedEventArgs e)
    {
        var url = BgImageUrlBox.Text.Trim();
        if (string.IsNullOrEmpty(url))
        {
            BgUrlStatusText.Text = LocalizationManager.Get("Str_Settings_ErrBgUrl");
            BgUrlStatusText.Foreground = (MediaBrush)FindResource("DangerBrush");
            BgUrlStatusText.Visibility = Visibility.Visible;
            return;
        }

        ConfirmBgUrlBtn.IsEnabled = false;
        BgUrlStatusText.Text = LocalizationManager.Get("Str_Common_Loading");
        BgUrlStatusText.Foreground = (MediaBrush)FindResource("TextSecondaryBrush");
        BgUrlStatusText.Visibility = Visibility.Visible;

        try
        {
            var localPath = await _skinService.DownloadBackgroundImageFromUrlAsync(url);
            _settings.BackgroundImagePath = localPath;
            BgUrlPanel.Visibility = Visibility.Collapsed;
            _loading = true;
            try { UpdateBgImageUiState(); } finally { _loading = false; }
            NotifyChanged();
        }
        catch (Exception ex)
        {
            BgUrlStatusText.Text = LocalizationManager.Format("Str_Settings_ErrDownload", ex.Message);
            BgUrlStatusText.Foreground = (MediaBrush)FindResource("DangerBrush");
            BgUrlStatusText.Visibility = Visibility.Visible;
        }
        finally
        {
            ConfirmBgUrlBtn.IsEnabled = true;
        }
    }

    private void ClearBgImage_Click(object sender, RoutedEventArgs e)
    {
        _settings.BackgroundImagePath = null;
        _loading = true;
        try { UpdateBgImageUiState(); } finally { _loading = false; }
        NotifyChanged();
    }

    private void BgImageOpacity_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        _settings.BackgroundImageOpacity = BgImageOpacitySlider.Value;
        BgImageOpacityValueText.Text = $"{Math.Round(_settings.BackgroundImageOpacity * 100)}%";
        NotifyChanged();
    }

    private void BgImageStretch_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        var tag = (BgImageStretchCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        if (Enum.TryParse<BackgroundStretchKind>(tag, out var stretch))
        {
            _settings.BackgroundImageStretch = stretch;
            NotifyChanged();
        }
    }

    private void Theme_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        if (ThemeDarkRadio.IsChecked == true) _settings.Theme = AppThemeMode.Dark;
        else if (ThemeLightRadio.IsChecked == true) _settings.Theme = AppThemeMode.Light;
        else _settings.Theme = AppThemeMode.System;
        NotifyChanged();
    }

    private void AccentOption_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _settings.UseSystemAccentColor = UseSystemAccentCheck.IsChecked == true;
        CustomAccentPanel.IsEnabled = !_settings.UseSystemAccentColor;
        CustomAccentPanel.Opacity = _settings.UseSystemAccentColor ? 0.5 : 1.0;
        NotifyChanged();
    }

    private void AccentHex_Changed(object sender, TextChangedEventArgs e)
    {
        if (_loading) return;
        var text = AccentHexBox.Text.Trim();
        if (text.Length == 7 && text.StartsWith('#'))
        {
            _settings.AccentColorHex = text;
            UpdateAccentPreview();
            NotifyChanged();
        }
    }

    private void PickAccentColor_Click(object sender, RoutedEventArgs e)
    {
        using var dlg = new Forms.ColorDialog { FullOpen = true };
        var current = ThemeManager.ParseHexColor(_settings.AccentColorHex, MediaColor.FromRgb(0x00, 0x78, 0xD4));
        dlg.Color = System.Drawing.Color.FromArgb(current.R, current.G, current.B);
        if (dlg.ShowDialog() == Forms.DialogResult.OK)
        {
            var hex = $"#{dlg.Color.R:X2}{dlg.Color.G:X2}{dlg.Color.B:X2}";
            _settings.AccentColorHex = hex;
            AccentHexBox.Text = hex;
            UpdateAccentPreview();
            BuildAccentSwatches();
            NotifyChanged();
        }
    }

    private void FontFamilyCombo_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        if (FontFamilyCombo.SelectedItem is FontOptionItem opt)
        {
            _settings.CustomFontFamily = opt.FamilyName;
            NotifyChanged();
        }
    }

    private void TaskFontSize_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        _settings.TaskFontSize = TaskFontSizeSlider.Value;
        TaskFontSizeValueText.Text = $"{_settings.TaskFontSize:0.#} px";
        NotifyChanged();
    }

    private void Opacity_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        _settings.BackgroundOpacity = OpacitySlider.Value;
        UpdateTransparencyUiState();
        NotifyChanged();
    }

    private void DisableTransparency_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _settings.DisableTransparency = DisableTransparencyCheck.IsChecked == true;
        UpdateTransparencyUiState();
        NotifyChanged();
    }

    private void GhostHover_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _settings.GhostHoverMode = GhostHoverCheck.IsChecked == true;
        GhostOpacityPanel.Visibility = _settings.GhostHoverMode ? Visibility.Visible : Visibility.Collapsed;
        NotifyChanged();
    }

    private void GhostOpacity_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        _settings.GhostIdleOpacity = GhostOpacitySlider.Value;
        GhostOpacityValueText.Text = $"{Math.Round(_settings.GhostIdleOpacity * 100)}%";
        NotifyChanged();
    }

    private void UpdateTransparencyUiState()
    {
        bool disabled = _settings.DisableTransparency;
        OpacitySlider.IsEnabled = !disabled;
        OpacitySlider.Opacity = disabled ? 0.45 : 1.0;
        OpacityValueText.Text = disabled
            ? LocalizationManager.Get("Str_Settings_OpacityDisabled")
            : $"{Math.Round(_settings.BackgroundOpacity * 100)}%";
    }

    private void LanguageCombo_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        var tag = (LanguageCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        if (!Enum.TryParse<AppLanguage>(tag, out var lang))
            return;

        _settings.Language = lang;
        LocalizationManager.Apply(lang);

        _loading = true;
        try
        {
            LoadFontOptions();
            LoadSkinsList();
            LoadValues();
            UpdatePaletteControlsState();
            UpdateTransparencyUiState();
            UpdateBgImageUiState();
        }
        finally
        {
            _loading = false;
        }

        NotifyChanged();
    }

    internal void SelectTabForCapture(int index)
    {
        SettingsTabSkins.IsChecked = index == 0;
        SettingsTabAppearance.IsChecked = index == 1;
        SettingsTabWidget.IsChecked = index == 2;
        SettingsTabSoundData.IsChecked = index == 3;
        SettingsScrollViewer?.ScrollToTop();
    }

    internal void ScrollToTopForCapture() => SettingsScrollViewer?.ScrollToTop();

    internal void SetDataDirTextForCapture(string path) => DataDirText.Text = path;

    private void WindowMode_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _settings.WindowMode = ModeFloatingRadio.IsChecked == true
            ? WidgetWindowMode.Floating
            : WidgetWindowMode.DesktopPinned;
        if (_settings.WindowMode == WidgetWindowMode.DesktopPinned && _settings.AlwaysOnTop)
        {
            _loading = true;
            _settings.AlwaysOnTop = false;
            TopmostCheck.IsChecked = false;
            _loading = false;
        }
        NotifyChanged();
    }

    private void GeneralOption_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _settings.AlwaysOnTop = TopmostCheck.IsChecked == true;
        if (_settings.AlwaysOnTop && _settings.WindowMode != WidgetWindowMode.Floating)
        {
            _loading = true;
            _settings.WindowMode = WidgetWindowMode.Floating;
            ModeFloatingRadio.IsChecked = true;
            _loading = false;
        }
        _settings.LockPosition = LockPosCheck.IsChecked == true;
        _settings.GlobalHotkeyEnabled = HotkeyCheck.IsChecked == true;
        NotifyChanged();
    }

    private void Startup_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _settings.StartWithWindows = StartupCheck.IsChecked == true;
        StartupRegistryHelper.SetEnabled(_settings.StartWithWindows);
        NotifyChanged();
    }

    private void DayStart_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        if (DayStartCombo.SelectedItem is ComboBoxItem item &&
            int.TryParse(item.Tag as string, out int hour))
        {
            _settings.DayStartHour = hour;
            NotifyChanged();
        }
    }

    private void RolloverPolicy_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        var tag = (RolloverPolicyCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        if (Enum.TryParse<UncompletedRecurringPolicy>(tag, out var policy))
        {
            _settings.RecurringRolloverPolicy = policy;
            NotifyChanged();
        }
    }

    private void DisplayMode_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        var tag = (DisplayModeCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        if (Enum.TryParse<ReminderDisplayMode>(tag, out var mode))
        {
            _settings.ReminderDisplay = mode;
            NotifyChanged();
        }
    }

    private void Sound_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        var tag = (SoundCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        if (Enum.TryParse<BuiltInSound>(tag, out var sound))
        {
            _settings.DefaultSound = sound;
            CustomSoundPanel.Visibility = sound == BuiltInSound.CustomFile ? Visibility.Visible : Visibility.Collapsed;
            NotifyChanged();
        }
    }

    private void Volume_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        _settings.SoundVolume = VolumeSlider.Value;
        VolumeValueText.Text = $"{Math.Round(_settings.SoundVolume * 100)}%";
        NotifyChanged();
    }

    private void TestSound_Click(object sender, RoutedEventArgs e)
    {
        _soundPlayer.PreviewSound(
            _storage.SoundsDirectory,
            _settings.DefaultSound,
            _settings.CustomSoundPath,
            _settings.SoundVolume);
    }

    private void BrowseSound_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new Forms.OpenFileDialog
        {
            Filter = LocalizationManager.Get("Str_Settings_SoundFilter"),
            Title = LocalizationManager.Get("Str_Settings_SoundDialogTitle")
        };
        if (dialog.ShowDialog() == Forms.DialogResult.OK)
        {
            _settings.CustomSoundPath = dialog.FileName;
            CustomSoundPathBox.Text = dialog.FileName;
            NotifyChanged();
        }
    }

    private void ChangeFolder_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new Forms.FolderBrowserDialog
        {
            Description = LocalizationManager.Get("Str_Settings_FolderDialogDesc"),
            SelectedPath = _storage.DataDirectory,
            UseDescriptionForTitle = true
        };
        if (dialog.ShowDialog() == Forms.DialogResult.OK && !string.IsNullOrWhiteSpace(dialog.SelectedPath))
        {
            try
            {
                _storage.ChangeDataDirectory(dialog.SelectedPath, moveExistingData: true);
                SoundSynthesizer.EnsureBuiltInSounds(_storage.SoundsDirectory);
                DataDirText.Text = _storage.DataDirectory;
                System.Windows.MessageBox.Show(LocalizationManager.Get("Str_Settings_FolderUpdated"), "NagMe", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(LocalizationManager.Format("Str_Settings_ErrFolder", ex.Message), "NagMe", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = _storage.DataDirectory,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(LocalizationManager.Format("Str_Settings_ErrOpenFolder", ex.Message), "NagMe", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ExportBackup_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new Forms.SaveFileDialog
        {
            Filter = LocalizationManager.Get("Str_Settings_BackupFilter"),
            FileName = $"NagMe-backup-{DateTime.Now:yyyy-MM-dd}.json",
            Title = LocalizationManager.Get("Str_Settings_BackupExportTitle")
        };
        if (dialog.ShowDialog() == Forms.DialogResult.OK)
        {
            try
            {
                var data = _storage.LoadData();
                _storage.ExportBackup(dialog.FileName, data, _settings);
                System.Windows.MessageBox.Show(LocalizationManager.Get("Str_Settings_BackupSaved"), "NagMe", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(LocalizationManager.Format("Str_Settings_ErrExport", ex.Message), "NagMe", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void ImportBackup_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new Forms.OpenFileDialog
        {
            Filter = LocalizationManager.Get("Str_Settings_BackupFilter"),
            Title = LocalizationManager.Get("Str_Settings_BackupImportTitle")
        };
        if (dialog.ShowDialog() == Forms.DialogResult.OK)
        {
            var confirm = System.Windows.MessageBox.Show(
                LocalizationManager.Get("Str_Settings_BackupImportConfirm"),
                "NagMe",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
                return;

            try
            {
                var bundle = _storage.ImportBackup(dialog.FileName);
                _onBackupImported(bundle);
                System.Windows.MessageBox.Show(LocalizationManager.Get("Str_Settings_BackupRestored"), "NagMe", MessageBoxButton.OK, MessageBoxImage.Information);
                Close();
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(LocalizationManager.Format("Str_Settings_ErrImport", ex.Message), "NagMe", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private static void SelectComboByTag(System.Windows.Controls.ComboBox combo, string tag)
    {
        for (int i = 0; i < combo.Items.Count; i++)
        {
            if (combo.Items[i] is ComboBoxItem item &&
                string.Equals(item.Tag as string, tag, StringComparison.OrdinalIgnoreCase))
            {
                combo.SelectedIndex = i;
                return;
            }
        }
        if (combo.Items.Count > 0)
            combo.SelectedIndex = 0;
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
            DragMove();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
