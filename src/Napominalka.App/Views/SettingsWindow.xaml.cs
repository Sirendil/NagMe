using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Napominalka.App.Interop;
using Napominalka.App.Services;
using Napominalka.Core.Models;
using Napominalka.Core.Services;
using Forms = System.Windows.Forms;
using MediaColor = System.Windows.Media.Color;
using Button = System.Windows.Controls.Button;
using AppThemeMode = Napominalka.Core.Models.ThemeMode;

namespace Napominalka.App.Views;

public partial class SettingsWindow : Window
{
    private static readonly string[] Win11Swatches =
    {
        "#0078D4", "#0063B1", "#0099BC", "#00B7C3",
        "#00CC6A", "#10893E", "#7A7574", "#8764B8",
        "#B146C2", "#E3008C", "#E74856", "#FF8C00"
    };

    private readonly AppSettings _settings;
    private readonly StorageService _storage;
    private readonly SoundPlayerService _soundPlayer;
    private readonly Action _onSettingsChanged;
    private readonly Action<BackupBundle> _onBackupImported;
    private bool _loading = true;

    public SettingsWindow(
        AppSettings settings,
        StorageService storage,
        SoundPlayerService soundPlayer,
        Action onSettingsChanged,
        Action<BackupBundle> onBackupImported)
    {
        InitializeComponent();
        _settings = settings;
        _storage = storage;
        _soundPlayer = soundPlayer;
        _onSettingsChanged = onSettingsChanged;
        _onBackupImported = onBackupImported;

        LoadValues();
        BuildAccentSwatches();
        _loading = false;
    }

    public void SyncFromSettings()
    {
        _loading = true;
        try
        {
            LoadValues();
            BuildAccentSwatches();
        }
        finally
        {
            _loading = false;
        }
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

        OpacitySlider.Value = _settings.BackgroundOpacity;
        DisableTransparencyCheck.IsChecked = _settings.DisableTransparency;
        GhostHoverCheck.IsChecked = _settings.GhostHoverMode;
        GhostOpacitySlider.Value = Math.Clamp(_settings.GhostIdleOpacity, 0.05, 0.50);
        GhostOpacityValueText.Text = $"{Math.Round(_settings.GhostIdleOpacity * 100)}%";
        GhostOpacityPanel.Visibility = _settings.GhostHoverMode ? Visibility.Visible : Visibility.Collapsed;
        UpdateTransparencyUiState();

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
                    ? (System.Windows.Media.Brush)FindResource("TextPrimaryBrush")
                    : (System.Windows.Media.Brush)FindResource("BorderSubtleBrush")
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
            ? "100% (откл.)"
            : $"{Math.Round(_settings.BackgroundOpacity * 100)}%";
    }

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
            Filter = "Аудио файлы (*.wav;*.mp3)|*.wav;*.mp3|Все файлы (*.*)|*.*",
            Title = "Выберите звук будильника"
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
            Description = "Выберите папку для хранения данных Napominalka",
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
                System.Windows.MessageBox.Show("Папка хранения обновлена, данные скопированы.", "Napominalka", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Не удалось изменить папку: {ex.Message}", "Napominalka", MessageBoxButton.OK, MessageBoxImage.Error);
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
            System.Windows.MessageBox.Show($"Не удалось открыть папку: {ex.Message}", "Napominalka", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ExportBackup_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new Forms.SaveFileDialog
        {
            Filter = "Резервная копия JSON (*.json)|*.json",
            FileName = $"Napominalka-backup-{DateTime.Now:yyyy-MM-dd}.json",
            Title = "Экспорт резервной копии"
        };
        if (dialog.ShowDialog() == Forms.DialogResult.OK)
        {
            try
            {
                var data = _storage.LoadData();
                _storage.ExportBackup(dialog.FileName, data, _settings);
                System.Windows.MessageBox.Show("Резервная копия сохранена.", "Napominalka", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Ошибка экспорта: {ex.Message}", "Napominalka", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void ImportBackup_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new Forms.OpenFileDialog
        {
            Filter = "Резервная копия JSON (*.json)|*.json",
            Title = "Импорт резервной копии"
        };
        if (dialog.ShowDialog() == Forms.DialogResult.OK)
        {
            var confirm = System.Windows.MessageBox.Show(
                "Текущие задачи и настройки будут заменены данными из резервной копии. Продолжить?",
                "Napominalka",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
                return;

            try
            {
                var bundle = _storage.ImportBackup(dialog.FileName);
                _onBackupImported(bundle);
                System.Windows.MessageBox.Show("Резервная копия восстановлена.", "Napominalka", MessageBoxButton.OK, MessageBoxImage.Information);
                Close();
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Ошибка импорта: {ex.Message}", "Napominalka", MessageBoxButton.OK, MessageBoxImage.Error);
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
        combo.SelectedIndex = 0;
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
            DragMove();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
