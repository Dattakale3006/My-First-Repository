namespace CosmosBackupApp.Services;

public sealed class DailyBackupHostedService : BackgroundService
{
    private readonly ILogger<DailyBackupHostedService> _logger;
    private readonly IServiceProvider _serviceProvider;

    public DailyBackupHostedService(ILogger<DailyBackupHostedService> logger, IServiceProvider serviceProvider)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Run a timer loop that triggers roughly every 24 hours
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var settingsStore = scope.ServiceProvider.GetRequiredService<ISettingsStore>();
                var backupService = scope.ServiceProvider.GetRequiredService<ICosmosBackupService>();
                var settings = await settingsStore.LoadAsync(stoppingToken) ?? new BackupSettings();

                if (settings.IsConfigured())
                {
                    _logger.LogInformation("Starting scheduled daily backup at {Time}", DateTimeOffset.UtcNow);
                    var result = await backupService.RunBackupAsync(settings, stoppingToken);
                    if (result.Success)
                    {
                        _logger.LogInformation("Daily backup succeeded: {Message}", result.Message);
                    }
                    else
                    {
                        _logger.LogWarning("Daily backup failed: {Message}", result.Message);
                    }
                }
                else
                {
                    _logger.LogInformation("Skipping scheduled backup because settings are not configured.");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during scheduled backup execution");
            }

            // Wait until next day
            try
            {
                await Task.Delay(TimeSpan.FromDays(1), stoppingToken);
            }
            catch (TaskCanceledException)
            {
                // Ignore cancellation on delay
            }
        }
    }
}

