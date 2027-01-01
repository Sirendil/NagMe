using System.IO;
using System.Threading;
using System.Windows;
using NagMe.App.Services;
using NagMe.Core.Models;
using NagMe.Core.Services;

namespace NagMe.App;

public partial class App : System.Windows.Application
{
    private const string MutexName = "Global\\NagMe_SingleInstance_Mutex";
    private const string ActivateEventName = "Global\\NagMe_Activate_Event";

    private Mutex? _singleInstanceMutex;
    private EventWaitHandle? _activateEvent;
    private RegisteredWaitHandle? _waitHandle;
    private ThemeManager? _themeManager;
    private SoundPlayerService? _soundPlayer;
    private TrayIconService? _trayService;
    private MainWindow? _mainWindow;
    private bool _cleanedUp;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        bool isSmokeTest = e.Args.Any(a => string.Equals(a, "--smoke-test", StringComparison.OrdinalIgnoreCase));
        int captureIdx = Array.FindIndex(e.Args, a => string.Equals(a, "--capture-screenshots", StringComparison.OrdinalIgnoreCase));
        bool isCapture = captureIdx >= 0;
        string? captureOutputDir = isCapture && captureIdx + 1 < e.Args.Length
            ? e.Args[captureIdx + 1]
            : null;
        bool isHeadlessMode = isSmokeTest || isCapture;

        if (!isHeadlessMode)
        {
            _singleInstanceMutex = new Mutex(true, MutexName, out bool isNew);
            if (!isNew)
            {
                try
                {
                    using var evt = EventWaitHandle.OpenExisting(ActivateEventName);
                    evt.Set();
                }
                catch
                {
                    // Ignore activation signal errors
                }
                Shutdown(0);
                return;
            }

            _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
            _waitHandle = ThreadPool.RegisterWaitForSingleObject(
                _activateEvent,
                (_, _) => Dispatcher.BeginInvoke(() => _mainWindow?.SummonWidget()),
                null,
                Timeout.Infinite,
                false);
        }

        string? smokeTempDir = null;
        try
        {
            StorageService storage;
            if (isHeadlessMode)
            {
                smokeTempDir = Path.Combine(Path.GetTempPath(), $"NagMe-headless-{Guid.NewGuid():N}");
                storage = new StorageService(smokeTempDir, Path.Combine(smokeTempDir, "bootstrap.json"));
            }
            else
            {
                storage = new StorageService();
            }

            SoundSynthesizer.EnsureBuiltInSounds(storage.SoundsDirectory);

            var settings = storage.LoadSettings();
            var data = storage.LoadData();

            if (isCapture)
            {
                var outDir = string.IsNullOrWhiteSpace(captureOutputDir)
                    ? Path.Combine(Environment.CurrentDirectory, "screenshots")
                    : Path.GetFullPath(captureOutputDir);
                ScreenshotGenerator.Run(storage, outDir);
                Cleanup();
                TryDeleteDir(smokeTempDir);
                Shutdown(0);
                return;
            }

            LocalizationManager.Apply(settings.Language);
            var skinService = new SkinService(storage);

            if (!isSmokeTest)
            {
                Interop.StartupRegistryHelper.MigrateLegacyStartupEntry();
                if (DayRolloverService.ProcessDayRollover(data, settings, DateTime.Now, DateTime.UtcNow))
                {
                    storage.SaveData(data);
                }
            }

            _themeManager = new ThemeManager();
            _themeManager.Apply(settings, skinService.ResolveSkin(settings.ActiveSkinId));
            if (!isSmokeTest)
            {
                _themeManager.SubscribeSystemEvents();
            }

            _soundPlayer = new SoundPlayerService();
            _trayService = new TrayIconService(_themeManager.CurrentAccentColor);

            _mainWindow = new MainWindow(
                storage,
                skinService,
                _themeManager,
                _soundPlayer,
                _trayService,
                settings,
                data,
                isSmokeTest);

            if (isSmokeTest)
            {
                // Verify XAML, bindings, styles, skins, and dialogs instantiate cleanly in BOTH English and Russian
                foreach (var lang in new[] { AppLanguage.English, AppLanguage.Russian })
                {
                    LocalizationManager.Apply(lang);
                    _mainWindow.RefreshForCapture();

                    foreach (var skin in SkinService.GetBuiltInSkins())
                    {
                        _themeManager.Apply(settings, skin);
                        _mainWindow.Measure(new System.Windows.Size(380, 620));
                        _mainWindow.Arrange(new Rect(0, 0, 380, 620));
                        _mainWindow.UpdateLayout();
                    }

                    var settingsWin = new Views.SettingsWindow(settings, storage, skinService, _themeManager, _soundPlayer, () => { }, _ => { });
                    settingsWin.ApplyTemplate();
                    settingsWin.Measure(new System.Windows.Size(500, 590));
                    settingsWin.Close();

                    var editorWin = new Views.TaskEditorWindow(DateOnly.FromDateTime(DateTime.Now));
                    editorWin.ApplyTemplate();
                    editorWin.TargetDatePicker.ApplyTemplate();
                    editorWin.Measure(new System.Windows.Size(440, 600));
                    editorWin.Close();

                    var cal = new System.Windows.Controls.Calendar();
                    cal.ApplyTemplate();
                    cal.Measure(new System.Windows.Size(300, 300));

                    var smokeReminder = new Core.Services.FiredReminder(
                        Guid.NewGuid(),
                        LocalizationCore.IsRussian ? "Тестовое напоминание" : "Sample reminder",
                        LocalizationCore.IsRussian ? "Родительская задача" : "Parent task",
                        DateTime.UtcNow,
                        1,
                        ReminderMode.AtTime,
                        10,
                        null,
                        null,
                        "#0078D4");
                    var alarmWin = new Views.AlarmPopupWindow(smokeReminder, 0);
                    alarmWin.ApplyTemplate();
                    alarmWin.Measure(new System.Windows.Size(350, 260));
                    alarmWin.Close();
                }

                _mainWindow.PrepareExit();
                Cleanup();
                TryDeleteDir(smokeTempDir);
                Shutdown(0);
                return;
            }

            _mainWindow.Show();
        }
        catch (Exception ex)
        {
            Cleanup();
            TryDeleteDir(smokeTempDir);
            if (isHeadlessMode)
            {
                Console.Error.WriteLine(ex.ToString());
                Shutdown(1);
                return;
            }

            System.Windows.MessageBox.Show(
                LocalizationManager.Format("Str_StartupError", ex.Message),
                "NagMe",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Cleanup();
        base.OnExit(e);
    }

    private void Cleanup()
    {
        if (_cleanedUp)
            return;
        _cleanedUp = true;

        _waitHandle?.Unregister(null);
        _activateEvent?.Dispose();
        _trayService?.Dispose();
        _soundPlayer?.Dispose();
        _themeManager?.Dispose();
        _singleInstanceMutex?.Dispose();
    }

    private static void TryDeleteDir(string? path)
    {
        if (string.IsNullOrEmpty(path)) return;
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
        catch
        {
            // Ignore temp cleanup errors
        }
    }
}
