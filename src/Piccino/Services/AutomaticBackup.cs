using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace Piccino.Services;

public class AutomaticBackup(
    IServiceScopeFactory scopes,
    IOptions<JsonOptions> json,
    ILogger<AutomaticBackup> logger,
    string folder) : BackgroundService
{
    private const int DaysBetweenBackups = 7;
    private const int FilesToKeep = 4;

    private readonly string _onFile = Path.Combine(folder, "automatic-backup.on");

    public string Folder => folder;

    public bool IsEnabled => File.Exists(_onFile);

    public DateOnly? Last => GetDates().Cast<DateOnly?>().Max();

    public async Task EnableAsync()
    {
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(_onFile, "");
        await RunAsync(DateOnly.FromDateTime(DateTime.Now));
    }

    public void Disable()
    {
        if (IsEnabled)
        {
            File.Delete(_onFile);
        }
    }

    public async Task RunAsync(DateOnly today)
    {
        if (!IsEnabled || Last?.AddDays(DaysBetweenBackups) > today)
        {
            return;
        }

        using var scope = scopes.CreateScope();
        var backup = await scope.ServiceProvider.GetRequiredService<BackupService>().CreateAsync();
        if (backup.Links.Length == 0)
        {
            return;
        }

        Directory.CreateDirectory(folder);
        var temporary = Path.Combine(folder, "piccino.tmp");
        await File.WriteAllTextAsync(temporary, JsonSerializer.Serialize(backup, json.Value.JsonSerializerOptions));
        File.Move(temporary, GetPath(today), overwrite: true);

        foreach (var date in GetDates().OrderDescending().Skip(FilesToKeep).ToList())
        {
            File.Delete(GetPath(date));
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                await RunAsync(DateOnly.FromDateTime(DateTime.Now));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SqliteException)
            {
                logger.LogWarning(exception, "The automatic backup could not be saved. Piccino will try again in an hour.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private string GetPath(DateOnly date) => Path.Combine(folder, $"piccino-{date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.json");

    private IEnumerable<DateOnly> GetDates()
    {
        if (!Directory.Exists(folder))
        {
            yield break;
        }

        foreach (var path in Directory.EnumerateFiles(folder, "piccino-*.json"))
        {
            var name = Path.GetFileNameWithoutExtension(path)["piccino-".Length..];
            if (DateOnly.TryParseExact(name, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                yield return date;
            }
        }
    }
}
