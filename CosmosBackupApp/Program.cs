var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorPages();
builder.Services.AddSingleton<CosmosBackupApp.Services.ISettingsStore, CosmosBackupApp.Services.FileSettingsStore>();
builder.Services.AddSingleton<CosmosBackupApp.Services.IBackupStatus, CosmosBackupApp.Services.BackupStatus>();
builder.Services.AddScoped<CosmosBackupApp.Services.ICosmosBackupService, CosmosBackupApp.Services.CosmosBackupService>();
builder.Services.AddHostedService<CosmosBackupApp.Services.DailyBackupHostedService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
}
app.UseStaticFiles();

app.UseRouting();

app.UseAuthorization();

app.MapRazorPages();

app.Run();
