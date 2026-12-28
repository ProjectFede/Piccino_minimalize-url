using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Piccino.Contracts;
using Piccino.Data;
using Piccino.Models;
using Piccino.Services;

namespace Piccino.Tests;

public class FakeBrowser : Browser
{
    public List<string> Pages { get; } = [];

    public override void OpenPage(string url) => Pages.Add(url);
}

public class FakeHotkey(Browser browser, IConfiguration configuration, string folder) : Hotkey(browser, configuration, folder)
{
    public bool IsFree { get; set; } = true;

    protected override uint Register(string keys) => IsFree ? 1u : 0;

    protected override void Unregister(uint listener)
    {
    }
}

public class FakeSites : HttpMessageHandler
{
    private int _open;

    public Dictionary<string, Func<HttpResponseMessage>> Answers { get; } = [];

    public ConcurrentQueue<string> Visited { get; } = [];

    public int MostAtOnce { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var address = request.RequestUri!.AbsoluteUri;
        Visited.Enqueue(address);
        var open = Interlocked.Increment(ref _open);
        lock (Answers)
        {
            MostAtOnce = Math.Max(MostAtOnce, open);
        }

        await Task.Delay(20, cancellationToken);
        Interlocked.Decrement(ref _open);
        return Answers.TryGetValue(address, out var answer) ? answer() : new HttpResponseMessage(HttpStatusCode.OK);
    }
}

public class PiccinoFactory : WebApplicationFactory<Program>
{
    private readonly string _folder = Directory.CreateTempSubdirectory("piccino-tests-").FullName;

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder
            .UseSetting("DatabasePath", Path.Combine(_folder, "test.db"))
            .UseSetting("DesktopPath", _folder)
            .UseSetting("StartupPath", Directory.CreateDirectory(Path.Combine(_folder, "startup")).FullName)
            .ConfigureTestServices(services =>
            {
                services.AddSingleton<Browser>(Browser);
                services.AddSingleton<Hotkey>(provider => ActivatorUtilities.CreateInstance<FakeHotkey>(provider, _folder));
                services.AddHttpClient(LinkChecker.ClientName).ConfigurePrimaryHttpMessageHandler(() => Sites);
            });

    public FakeBrowser Browser { get; } = new();

    public FakeSites Sites { get; } = new();

    public string ShortcutPath => Path.Combine(_folder, "Piccino.lnk");

    public string StartupPath => Path.Combine(_folder, "startup", "Piccino.lnk");

    public HttpClient CreateApiClient() => CreateClient(new() { AllowAutoRedirect = false });

    public HttpClient CreateKestrelClient()
    {
        UseKestrel(0);
        StartServer();
        return new(new SocketsHttpHandler { AllowAutoRedirect = false }) { BaseAddress = ClientOptions.BaseAddress };
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }
}

public abstract class ApiTest : IDisposable
{
    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly PiccinoFactory _factory = new();

    protected ApiTest(bool useKestrel = false) =>
        Client = useKestrel ? _factory.CreateKestrelClient() : _factory.CreateApiClient();

    protected HttpClient Client { get; }

    protected string ShortcutPath => _factory.ShortcutPath;

    protected FakeHotkey Hotkey => (FakeHotkey)_factory.Services.GetRequiredService<Hotkey>();

    protected string StartupPath => _factory.StartupPath;

    protected List<string> OpenedPages => _factory.Browser.Pages;

    protected FakeSites Sites => _factory.Sites;

    protected AutomaticBackup AutomaticBackup => _factory.Services.GetRequiredService<AutomaticBackup>();

    protected static LinkRequest Request(
        string? code = null,
        string? url = "https://example.com",
        string? title = null,
        int? tagId = null,
        DateTime? expiresAt = null,
        int? clickLimit = null,
        bool acceptsExtra = false) => new(url, code, title, tagId, expiresAt, clickLimit, acceptsExtra);

    protected Task<HttpResponseMessage> PostAsync(LinkRequest request) =>
        Client.PostAsJsonAsync("/api/links", request, Json);

    protected async Task<LinkResponse> CreateAsync(LinkRequest request)
    {
        var response = await PostAsync(request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<LinkResponse>(Json))!;
    }

    protected async Task<int> CreateTagAsync(string name, TagColor? color = null)
    {
        var response = await Client.PostAsJsonAsync("/api/tags", new TagRequest(name, color), Json);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TagResponse>(Json))!.Id;
    }

    protected async Task<int> SaveOldTagsAsync(params string[] names)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PiccinoDbContext>();
        var tags = names.Select(name => new Tag { Name = name }).ToArray();
        db.Tags.AddRange(tags);
        await db.SaveChangesAsync();
        return tags[^1].Id;
    }

    protected async Task<GroupResponse> CreateGroupAsync(string name, params int[] linkIds)
    {
        var response = await Client.PostAsJsonAsync("/api/groups", new GroupRequest(name, linkIds));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<GroupResponse>())!;
    }

    protected async Task<LinkResponse> GetAsync(int id) =>
        (await Client.GetFromJsonAsync<LinkResponse>($"/api/links/{id}", Json))!;

    protected async Task<string[]> GetCodesAsync(string query = "") =>
        [.. (await Client.GetFromJsonAsync<LinkResponse[]>($"/api/links{query}", Json))!.Select(l => l.Code)];

    public void Dispose()
    {
        _factory.Dispose();
        GC.SuppressFinalize(this);
    }
}
