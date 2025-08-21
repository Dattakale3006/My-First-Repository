using System.Text.Json;

namespace CosmosBackupApp.Services;

public sealed class BackupSettings
{
    public string ConnectionString { get; set; } = string.Empty;
    public string DatabaseId { get; set; } = string.Empty;
    public string ContainerId { get; set; } = string.Empty;
    public string? BackupDirectory { get; set; }

    public string GetBackupDirectoryOrDefault()
    {
        if (!string.IsNullOrWhiteSpace(BackupDirectory))
        {
            return BackupDirectory!;
        }

        var defaultDirectory = Path.Combine(AppContext.BaseDirectory, "Backups");
        return defaultDirectory;
    }

    public bool IsConfigured()
    {
        return !string.IsNullOrWhiteSpace(ConnectionString)
            && !string.IsNullOrWhiteSpace(DatabaseId)
            && !string.IsNullOrWhiteSpace(ContainerId);
    }
}

public interface ISettingsStore
{
    Task<BackupSettings?> LoadAsync(CancellationToken cancellationToken = default);
    Task SaveAsync(BackupSettings settings, CancellationToken cancellationToken = default);
}

public sealed class FileSettingsStore : ISettingsStore
{
    private readonly string _settingsFilePath;
    private readonly SemaphoreSlim _fileLock = new(1, 1);

    public FileSettingsStore()
    {
        var appDataDirectory = Path.Combine(AppContext.BaseDirectory, "AppData");
        Directory.CreateDirectory(appDataDirectory);
        _settingsFilePath = Path.Combine(appDataDirectory, "settings.json");
    }

    public async Task<BackupSettings?> LoadAsync(CancellationToken cancellationToken = default)
    {
        await _fileLock.WaitAsync(cancellationToken);
        try
        {
            if (!File.Exists(_settingsFilePath))
            {
                return null;
            }

            await using var stream = File.OpenRead(_settingsFilePath);
            var settings = await JsonSerializer.DeserializeAsync<BackupSettings>(stream, cancellationToken: cancellationToken);
            return settings;
        }
        finally
        {
            _fileLock.Release();
        }
    }

    public async Task SaveAsync(BackupSettings settings, CancellationToken cancellationToken = default)
    {
        await _fileLock.WaitAsync(cancellationToken);
        try
        {
            var directory = Path.GetDirectoryName(_settingsFilePath)!;
            Directory.CreateDirectory(directory);

            await using var stream = File.Create(_settingsFilePath);
            await JsonSerializer.SerializeAsync(stream, settings, new JsonSerializerOptions
            {
                WriteIndented = true
            }, cancellationToken);
        }
        finally
        {
            _fileLock.Release();
        }
    }
}

