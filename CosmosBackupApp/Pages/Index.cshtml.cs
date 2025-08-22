using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.ComponentModel.DataAnnotations;
using CosmosBackupApp.Services;

namespace CosmosBackupApp.Pages;

public class IndexModel : PageModel
{
    private readonly ILogger<IndexModel> _logger;
    private readonly ISettingsStore _settingsStore;
    private readonly ICosmosBackupService _cosmosBackupService;
    private readonly IBackupStatus _backupStatus;

    public IndexModel(ILogger<IndexModel> logger, ISettingsStore settingsStore, ICosmosBackupService cosmosBackupService, IBackupStatus backupStatus)
    {
        _logger = logger;
        _settingsStore = settingsStore;
        _cosmosBackupService = cosmosBackupService;
        _backupStatus = backupStatus;
    }

    [BindProperty]
    public SettingsForm Form { get; set; } = new();

    public string StatusMessage { get; set; } = "";
    public DateTimeOffset? LastSuccessAt => _backupStatus.LastSuccessAt;
    public int LastDocumentsExported => _backupStatus.LastDocumentsExported;

    public async Task OnGet()
    {
        var settings = await _settingsStore.LoadAsync();
        if (settings is not null)
        {
            Form = new SettingsForm
            {
                ConnectionString = settings.ConnectionString,
                DatabaseId = settings.DatabaseId,
                ContainerId = settings.ContainerId,
                BackupDirectory = settings.BackupDirectory
            };
        }
        StatusMessage = _backupStatus.LastMessage ?? "Idle";
    }

    public async Task<IActionResult> OnPostSave()
    {
        if (!ModelState.IsValid)
        {
            StatusMessage = "Please correct validation errors.";
            return Page();
        }

        var settings = new BackupSettings
        {
            ConnectionString = Form.ConnectionString ?? string.Empty,
            DatabaseId = Form.DatabaseId ?? string.Empty,
            ContainerId = Form.ContainerId ?? string.Empty,
            BackupDirectory = string.IsNullOrWhiteSpace(Form.BackupDirectory) ? null : Form.BackupDirectory
        };
        await _settingsStore.SaveAsync(settings);
        StatusMessage = "Settings saved.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostRunBackup()
    {
        if (_backupStatus.IsRunning)
        {
            StatusMessage = "Backup already running.";
            return Page();
        }

        var settings = await _settingsStore.LoadAsync() ?? new BackupSettings();
        if (!settings.IsConfigured())
        {
            StatusMessage = "Please configure settings first.";
            return Page();
        }

        var result = await _cosmosBackupService.RunBackupAsync(settings);
        StatusMessage = result.Message;
        await OnGet();
        return Page();
    }
}

public sealed class SettingsForm
{
    [Required]
    [Display(Name = "Connection String")]
    public string? ConnectionString { get; set; }

    [Required]
    [Display(Name = "Database Id")]
    public string? DatabaseId { get; set; }

    [Required]
    [Display(Name = "Container Id")]
    public string? ContainerId { get; set; }

    [Display(Name = "Backup Directory")]
    public string? BackupDirectory { get; set; }
}
