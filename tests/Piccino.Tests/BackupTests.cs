using System.Net;
using System.Net.Http.Json;
using System.Text;
using Piccino.Contracts;
using Piccino.Models;

namespace Piccino.Tests;

public class BackupTests : ApiTest
{
    private static async Task<HttpResponseMessage> RestoreAsync(HttpClient client, string backup) =>
        await client.PostAsync("/api/backup", new StringContent(backup, Encoding.UTF8, "application/json"));

    private static string SavedLink(string code, string url) =>
        $$"""{"code":"{{code}}","targetUrl":"{{url}}","title":"x","createdAt":"2026-12-26T00:00:00Z","clickCount":0,"dailyClicks":[]}""";

    [Fact]
    public async Task Restores_everything_on_another_computer()
    {
        var expiresAt = DateTime.UtcNow.AddDays(10);
        var work = await CreateTagAsync("work", TagColor.Pink);
        var a = await CreateAsync(Request("a", "https://example.com/a", "First", work, expiresAt, 5, acceptsExtra: true));
        var b = await CreateAsync(Request("b"));
        await CreateGroupAsync("morning", b.Id, a.Id);
        await Client.PutAsJsonAsync("/api/links/pinned", new PinLinksRequest([b.Id, a.Id]));
        await Client.PutAsync($"/api/links/{b.Id}/keep", null);
        await Client.GetAsync("/a");
        var backup = await Client.GetStringAsync("/api/backup");

        using var factory = new PiccinoFactory();
        using var other = factory.CreateApiClient();
        var response = await RestoreAsync(other, backup);

        Assert.Equal(new ImportResult(2, 0), await response.Content.ReadFromJsonAsync<ImportResult>());
        Assert.Equal(backup, await other.GetStringAsync("/api/backup"));
    }

    [Fact]
    public async Task Keeps_what_is_already_there()
    {
        await CreateAsync(Request("a", "https://example.com/old", "Old"));
        var backup = await Client.GetStringAsync("/api/backup");
        var link = (await Client.GetFromJsonAsync<LinkResponse[]>("/api/links", Json))![0];
        await Client.PutAsJsonAsync($"/api/links/{link.Id}", Request("a", "https://example.com/new", "New"), Json);
        await CreateAsync(Request("c"));

        var tagId = await SaveOldTagsAsync("Città", "CITTÀ");
        var recolored = await Client.PutAsJsonAsync($"/api/tags/{tagId}", new TagRequest("CITTÀ", TagColor.Pink), Json);
        Assert.Equal(HttpStatusCode.OK, recolored.StatusCode);

        var response = await RestoreAsync(Client, backup);

        Assert.Equal(new ImportResult(0, 1), await response.Content.ReadFromJsonAsync<ImportResult>());
        Assert.Equal("https://example.com/new", (await GetAsync(link.Id)).TargetUrl);
        Assert.Equal(["c", "a"], await GetCodesAsync());

        response = await RestoreAsync(Client, $$"""{"tags":[],"links":[{{SavedLink("ip", "http://192.168.1.300")}},{{SavedLink("d", "https://example.com/d")}}],"groups":[]}""");
        Assert.Equal(new ImportResult(1, 1), await response.Content.ReadFromJsonAsync<ImportResult>());
        Assert.Equal(["d", "c", "a"], await GetCodesAsync());
    }

    [Fact]
    public async Task Saves_a_file_every_week_and_keeps_the_last_four()
    {
        var monday = new DateOnly(2026, 12, 28);
        string[] Files() => Directory.Exists(AutomaticBackup.Folder)
            ? [.. Directory.GetFiles(AutomaticBackup.Folder, "*.json").Select(f => Path.GetFileName(f)).Order()]
            : [];

        await AutomaticBackup.EnableAsync();
        Assert.Empty(Files());

        await CreateAsync(Request("a"));
        await AutomaticBackup.RunAsync(monday);
        await AutomaticBackup.RunAsync(monday.AddDays(6));
        Assert.Equal(["piccino-2026-12-28.json"], Files());
        Assert.Equal(
            await Client.GetStringAsync("/api/backup"),
            await File.ReadAllTextAsync(Path.Combine(AutomaticBackup.Folder, "piccino-2026-12-28.json")));

        for (var week = 1; week <= 4; week++)
        {
            await AutomaticBackup.RunAsync(monday.AddDays(7 * week));
        }

        Assert.Equal(
            ["piccino-2027-01-04.json", "piccino-2027-01-11.json", "piccino-2027-01-18.json", "piccino-2027-01-25.json"], Files());
    }

    [Fact]
    public async Task Automatic_backup_is_off_until_you_turn_it_on()
    {
        await CreateAsync(Request("a"));

        await AutomaticBackup.RunAsync(DateOnly.FromDateTime(DateTime.Now));
        Assert.Equal(
            new(false, null, AutomaticBackup.Folder),
            await Client.GetFromJsonAsync<AutomaticBackupResponse>("/api/backup/automatic"));

        await Client.PutAsync("/api/backup/automatic", null);
        Assert.Equal(
            new(true, DateOnly.FromDateTime(DateTime.Now), AutomaticBackup.Folder),
            await Client.GetFromJsonAsync<AutomaticBackupResponse>("/api/backup/automatic"));

        await Client.DeleteAsync("/api/backup/automatic");
        Assert.False(AutomaticBackup.IsEnabled);
    }

    [Fact]
    public async Task Rejects_invalid_files()
    {
        string[] files =
        [
            "{}",
            $$"""{"tags":[],"links":[{{SavedLink("x", "javascript:alert(1)")}}],"groups":[]}""",
            $$"""{"tags":[],"links":[{{SavedLink("api", "https://example.com")}}],"groups":[]}""",
            """{"tags":[],"links":[],"groups":[{"name":"a b","links":[]}]}""",
            """{"tags":[{"name":" ","color":"blue"}],"links":[],"groups":[]}"""
        ];

        foreach (var file in files)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await RestoreAsync(Client, file)).StatusCode);
        }

        Assert.Empty(await GetCodesAsync());
    }
}
