using Microsoft.Azure.Cosmos;
using System.Text.Json;

namespace CosmosBackupApp.Services;

public interface ICosmosBackupService
{
    Task<BackupResult> RunBackupAsync(BackupSettings settings, CancellationToken cancellationToken = default);
}

public sealed class BackupResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public int DocumentsExported { get; set; }
    public string OutputDirectory { get; set; } = string.Empty;
}

public interface IBackupStatus
{
    bool IsRunning { get; }
    DateTimeOffset? LastSuccessAt { get; }
    string? LastMessage { get; }
    int LastDocumentsExported { get; }
    void MarkStarted();
    void MarkCompleted(BackupResult result);
}

public sealed class BackupStatus : IBackupStatus
{
    private readonly object _lock = new();
    public bool IsRunning { get; private set; }
    public DateTimeOffset? LastSuccessAt { get; private set; }
    public string? LastMessage { get; private set; }
    public int LastDocumentsExported { get; private set; }

    public void MarkStarted()
    {
        lock (_lock)
        {
            IsRunning = true;
            LastMessage = "Backup started";
        }
    }

    public void MarkCompleted(BackupResult result)
    {
        lock (_lock)
        {
            IsRunning = false;
            LastMessage = result.Message;
            LastDocumentsExported = result.DocumentsExported;
            if (result.Success)
            {
                LastSuccessAt = DateTimeOffset.UtcNow;
            }
        }
    }
}

public sealed class CosmosBackupService : ICosmosBackupService
{
    private readonly IBackupStatus _backupStatus;

    public CosmosBackupService(IBackupStatus backupStatus)
    {
        _backupStatus = backupStatus;
    }

    public async Task<BackupResult> RunBackupAsync(BackupSettings settings, CancellationToken cancellationToken = default)
    {
        if (!settings.IsConfigured())
        {
            return new BackupResult
            {
                Success = false,
                Message = "Settings are incomplete. Please provide connection string, database, and container."
            };
        }

        _backupStatus.MarkStarted();

        try
        {
            var outputRoot = settings.GetBackupDirectoryOrDefault();
            var datedFolderName = DateTime.UtcNow.ToString("yyyy-MM-dd");
            var outputDirectory = Path.Combine(outputRoot, settings.DatabaseId, settings.ContainerId, datedFolderName);
            Directory.CreateDirectory(outputDirectory);

            var clientOptions = new CosmosClientOptions
            {
                ConnectionMode = ConnectionMode.Gateway
            };
            using var client = new CosmosClient(settings.ConnectionString, clientOptions);

            var container = client.GetContainer(settings.DatabaseId, settings.ContainerId);

            var exported = 0;
            var filePath = Path.Combine(outputDirectory, $"{settings.ContainerId}-{DateTime.UtcNow:HHmmss}.ndjson");
            await using var fileStream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.Read);
            await using var writer = new StreamWriter(fileStream);

            using var feedIterator = container.GetItemQueryStreamIterator();

            while (feedIterator.HasMoreResults)
            {
                using var response = await feedIterator.ReadNextAsync(cancellationToken);
                response.EnsureSuccessStatusCode();

                using var responseStream = response.Content;
                using var jsonDoc = await JsonDocument.ParseAsync(responseStream, cancellationToken: cancellationToken);
                if (jsonDoc.RootElement.TryGetProperty("Documents", out var documentsElement) && documentsElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (var docElement in documentsElement.EnumerateArray())
                    {
                        await writer.WriteLineAsync(docElement.GetRawText());
                        exported++;
                    }
                }
                else if (jsonDoc.RootElement.TryGetProperty("Resources", out var resourcesElement) && resourcesElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (var docElement in resourcesElement.EnumerateArray())
                    {
                        await writer.WriteLineAsync(docElement.GetRawText());
                        exported++;
                    }
                }
            }

            await writer.FlushAsync();

            var result = new BackupResult
            {
                Success = true,
                Message = $"Exported {exported} documents to {outputDirectory}",
                DocumentsExported = exported,
                OutputDirectory = outputDirectory
            };

            _backupStatus.MarkCompleted(result);
            return result;
        }
        catch (CosmosException cex)
        {
            var result = new BackupResult
            {
                Success = false,
                Message = $"Cosmos error: {cex.StatusCode} - {cex.Message}"
            };
            _backupStatus.MarkCompleted(result);
            return result;
        }
        catch (Exception ex)
        {
            var result = new BackupResult
            {
                Success = false,
                Message = $"Unexpected error: {ex.Message}"
            };
            _backupStatus.MarkCompleted(result);
            return result;
        }
    }
}

