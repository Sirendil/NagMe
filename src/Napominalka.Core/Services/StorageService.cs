using System.Text.Json;
using System.Text.Json.Serialization;
using Napominalka.Core.Models;

namespace Napominalka.Core.Services;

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

    public static string DefaultDataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Napominalka");

    public static string DefaultBootstrapPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Napominalka", BootstrapFileName);

    public StorageService(string? customDataDirectory = null, string? customBootstrapPath = null)
    {
        _bootstrapFilePath = customBootstrapPath ?? DefaultBootstrapPath;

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

    private static void EnsureDirectoryExists(string dir)
    {
        if (!Directory.Exists(dir))
            Directory.CreateDirectory(dir);
    }
}
