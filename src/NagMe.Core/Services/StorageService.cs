using System.Text.Json;
using System.Text.Json.Serialization;
using NagMe.Core.Models;

namespace NagMe.Core.Services;

public sealed class BootstrapConfig
{
    public string DataDirectory { get; set; } = string.Empty;
}

public sealed class BackupBundle
{
    public int SchemaVersion { get; set; } = 1;
    public DateTime ExportedAtUtc { get; set; } = DateTime.UtcNow;
    public AppSettings Settings { get; set; } = new();
    public AppDataStore Data { get; set; } = new();
}

public sealed class StorageService
{
    private const string TasksFileName = "tasks.json";
    private const string SettingsFileName = "settings.json";
    private const string BootstrapFileName = "bootstrap.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _bootstrapFilePath;

    public string DataDirectory { get; private set; }

    public string TasksFilePath => Path.Combine(DataDirectory, TasksFileName);

    public string SettingsFilePath => Path.Combine(DataDirectory, SettingsFileName);

    public string SoundsDirectory => Path.Combine(DataDirectory, "sounds");

    public string SkinsDirectory => Path.Combine(DataDirectory, "skins");

    public string BackgroundsDirectory => Path.Combine(DataDirectory, "backgrounds");

    public static string DefaultDataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NagMe");

    public static string DefaultBootstrapPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NagMe", BootstrapFileName);

    public StorageService(string? customDataDirectory = null, string? customBootstrapPath = null)
    {
        _bootstrapFilePath = customBootstrapPath ?? DefaultBootstrapPath;
        bool usingDefaults = string.IsNullOrWhiteSpace(customDataDirectory) && string.IsNullOrWhiteSpace(customBootstrapPath);

        if (usingDefaults)
        {
            MigrateLegacyBootstrapIfNeeded();
        }

        if (!string.IsNullOrWhiteSpace(customDataDirectory))
        {
            DataDirectory = Path.GetFullPath(customDataDirectory);
        }
        else
        {
            var configured = TryReadBootstrapDirectory();
            DataDirectory = !string.IsNullOrWhiteSpace(configured)
                ? Path.GetFullPath(configured)
                : DefaultDataDirectory;
        }

        EnsureDirectoryExists(DataDirectory);

        if (usingDefaults && string.Equals(DataDirectory, DefaultDataDirectory, StringComparison.OrdinalIgnoreCase))
        {
            MigrateLegacyDefaultDataIfNeeded();
        }
    }

    private void MigrateLegacyBootstrapIfNeeded()
    {
        try
        {
            if (File.Exists(_bootstrapFilePath))
                return;

            var legacyBootstrap = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Napominalka",
                BootstrapFileName);

            if (File.Exists(legacyBootstrap))
            {
                var dir = Path.GetDirectoryName(_bootstrapFilePath);
                if (!string.IsNullOrEmpty(dir))
                    EnsureDirectoryExists(dir);
                File.Copy(legacyBootstrap, _bootstrapFilePath, overwrite: false);
            }
        }
        catch
        {
            // Never block startup on optional legacy migration
        }
    }

    private void MigrateLegacyDefaultDataIfNeeded()
    {
        try
        {
            if (File.Exists(TasksFilePath) || File.Exists(SettingsFilePath))
                return;

            var legacyDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Napominalka");

            var legacyTasks = Path.Combine(legacyDir, TasksFileName);
            var legacySettings = Path.Combine(legacyDir, SettingsFileName);
            if (!File.Exists(legacyTasks) && !File.Exists(legacySettings))
                return;

            if (File.Exists(legacyTasks))
                File.Copy(legacyTasks, TasksFilePath, overwrite: false);
            if (File.Exists(legacySettings))
                File.Copy(legacySettings, SettingsFilePath, overwrite: false);

            var legacySounds = Path.Combine(legacyDir, "sounds");
            if (Directory.Exists(legacySounds))
            {
                EnsureDirectoryExists(SoundsDirectory);
                foreach (var srcFile in Directory.GetFiles(legacySounds))
                {
                    var dstFile = Path.Combine(SoundsDirectory, Path.GetFileName(srcFile));
                    if (!File.Exists(dstFile))
                        File.Copy(srcFile, dstFile, overwrite: false);
                }
            }
        }
        catch
        {
            // Never block startup on optional legacy migration
        }
    }

    private string? TryReadBootstrapDirectory()
    {
        try
        {
            if (!File.Exists(_bootstrapFilePath))
                return null;

            var json = File.ReadAllText(_bootstrapFilePath);
            var cfg = JsonSerializer.Deserialize<BootstrapConfig>(json, JsonOptions);
            return string.IsNullOrWhiteSpace(cfg?.DataDirectory) ? null : cfg.DataDirectory;
        }
        catch
        {
            return null;
        }
    }

    private void WriteBootstrapDirectory(string directory)
    {
        var cfg = new BootstrapConfig { DataDirectory = Path.GetFullPath(directory) };
        WriteJsonAtomic(_bootstrapFilePath, cfg);
    }

    public AppDataStore LoadData() => ReadJsonWithRecovery(TasksFilePath, () => new AppDataStore());

    public void SaveData(AppDataStore store) => WriteJsonAtomic(TasksFilePath, store);

    public AppSettings LoadSettings() => ReadJsonWithRecovery(SettingsFilePath, () => new AppSettings());

    public void SaveSettings(AppSettings settings) => WriteJsonAtomic(SettingsFilePath, settings);

    public void ChangeDataDirectory(string newDirectory, bool moveExistingData)
    {
        var targetDir = Path.GetFullPath(newDirectory);
        EnsureDirectoryExists(targetDir);

        var oldDir = DataDirectory;
        if (string.Equals(oldDir, targetDir, StringComparison.OrdinalIgnoreCase))
            return;

        if (moveExistingData)
        {
            CopyIfExists(Path.Combine(oldDir, TasksFileName), Path.Combine(targetDir, TasksFileName));
            CopyIfExists(Path.Combine(oldDir, SettingsFileName), Path.Combine(targetDir, SettingsFileName));
            CopyDirectoryIfExists(Path.Combine(oldDir, "skins"), Path.Combine(targetDir, "skins"));
            CopyDirectoryIfExists(Path.Combine(oldDir, "backgrounds"), Path.Combine(targetDir, "backgrounds"));
        }

        DataDirectory = targetDir;
        WriteBootstrapDirectory(targetDir);
    }

    public void ExportBackup(string destinationFilePath, AppDataStore store, AppSettings settings)
    {
        var bundle = new BackupBundle
        {
            SchemaVersion = 1,
            ExportedAtUtc = DateTime.UtcNow,
            Settings = settings.Clone(),
            Data = store
        };
        WriteJsonAtomic(destinationFilePath, bundle);
    }

    public BackupBundle ImportBackup(string sourceFilePath)
    {
        var json = File.ReadAllText(sourceFilePath);
        var bundle = JsonSerializer.Deserialize<BackupBundle>(json, JsonOptions)
            ?? throw new InvalidDataException("Файл резервной копии повреждён или пуст.");
        return bundle;
    }

    private static T ReadJsonWithRecovery<T>(string path, Func<T> defaultFactory)
    {
        if (!File.Exists(path))
            return defaultFactory();

        try
        {
            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<T>(json, JsonOptions) ?? defaultFactory();
        }
        catch
        {
            try
            {
                var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
                var backupPath = $"{path}.bak-{stamp}";
                File.Copy(path, backupPath, overwrite: true);
            }
            catch
            {
                // Ignore secondary backup errors
            }
            return defaultFactory();
        }
    }

    private static void WriteJsonAtomic<T>(string path, T value)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            EnsureDirectoryExists(dir);

        var tempPath = $"{path}.tmp-{Guid.NewGuid():N}";
        var json = JsonSerializer.Serialize(value, JsonOptions);
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, path, overwrite: true);
    }

    private static void CopyIfExists(string src, string dst)
    {
        if (File.Exists(src))
        {
            File.Copy(src, dst, overwrite: true);
        }
    }

    private static void CopyDirectoryIfExists(string srcDir, string dstDir)
    {
        if (!Directory.Exists(srcDir))
            return;

        EnsureDirectoryExists(dstDir);
        foreach (var srcFile in Directory.GetFiles(srcDir))
        {
            var dstFile = Path.Combine(dstDir, Path.GetFileName(srcFile));
            File.Copy(srcFile, dstFile, overwrite: true);
        }
    }

    private static void EnsureDirectoryExists(string dir)
    {
        if (!Directory.Exists(dir))
            Directory.CreateDirectory(dir);
    }
}
