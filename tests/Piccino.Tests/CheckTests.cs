using System.Net;
using System.Net.Http.Json;
using Piccino.Contracts;

namespace Piccino.Tests;

public class CheckTests : ApiTest
{
    private const string Site = "https://example.com/page";

    private static HttpResponseMessage Redirect(string address) =>
        new(HttpStatusCode.Found) { Headers = { Location = new Uri(address, UriKind.RelativeOrAbsolute) } };

    private async Task<CheckResult> CheckAsync()
    {
        var response = await Client.PutAsync("/api/links/check", null);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CheckResult>())!;
    }

    private async Task<int?> FindErrorAsync(Func<HttpResponseMessage> answer)
    {
        Sites.Answers[Site] = answer;
        var link = await CreateAsync(Request("page", Site));
        await CreateAsync(Request("working", "https://working.example.com/"));

        await CheckAsync();

        link = await GetAsync(link.Id);
        Assert.NotNull(link.CheckedAt);
        return link.CheckError;
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, 404)]
    [InlineData(HttpStatusCode.Gone, 410)]
    [InlineData(HttpStatusCode.OK, null)]
    [InlineData(HttpStatusCode.Forbidden, null)]
    [InlineData(HttpStatusCode.InternalServerError, null)]
    public async Task Reports_only_missing_pages(HttpStatusCode status, int? expected) =>
        Assert.Equal(expected, await FindErrorAsync(() => new(status)));

    [Theory]
    [InlineData(HttpRequestError.NameResolutionError, 0)]
    [InlineData(HttpRequestError.ConnectionError, 0)]
    [InlineData(HttpRequestError.SecureConnectionError, null)]
    public async Task Reports_sites_that_cannot_be_reached(HttpRequestError error, int? expected) =>
        Assert.Equal(expected, await FindErrorAsync(() => throw new HttpRequestException(error)));

    [Fact]
    public async Task Reports_sites_that_take_too_long() =>
        Assert.Equal(0, await FindErrorAsync(() => throw new TaskCanceledException()));

    [Fact]
    public async Task Follows_redirects_only_inside_the_same_site()
    {
        Sites.Answers["https://example.com/moved"] = () => new(HttpStatusCode.NotFound);
        Assert.Equal(404, await FindErrorAsync(() => Redirect("/moved")));

        Sites.Visited.Clear();
        Sites.Answers[Site] = () => Redirect("https://login.other.com/");
        await CheckAsync();

        Assert.Equal(["https://example.com/page", "https://working.example.com/"], Sites.Visited.Order());
        Assert.All((await Client.GetFromJsonAsync<LinkResponse[]>("/api/links", Json))!, l => Assert.Null(l.CheckError));
    }

    [Fact]
    public async Task Stops_after_too_many_redirects() => Assert.Null(await FindErrorAsync(() => Redirect(Site)));

    [Fact]
    public async Task Contacts_a_few_sites_at_a_time_and_counts_no_clicks()
    {
        for (var i = 0; i < 20; i++)
        {
            await CreateAsync(Request($"site-{i}", $"https://site-{i}.example.com/"));
        }

        Assert.Empty(Sites.Visited);
        Assert.Equal(new CheckResult(20, 0), await CheckAsync());

        Assert.Equal(20, Sites.Visited.Distinct().Count());
        Assert.InRange(Sites.MostAtOnce, 2, 5);
        Assert.All((await Client.GetFromJsonAsync<LinkResponse[]>("/api/links", Json))!, l => Assert.Equal(0, l.ClickCount));
    }

    [Fact]
    public async Task Skips_expired_links_and_this_computer()
    {
        await CreateAsync(Request("old", "https://old.example.com/", expiresAt: DateTime.UtcNow.AddDays(-1)));
        await CreateAsync(Request("app", "http://localhost:3000/"));
        await CreateAsync(Request("loop", "http://127.0.0.1:5211/gh"));

        Assert.Equal(new CheckResult(0, 0), await CheckAsync());
        Assert.Empty(Sites.Visited);
    }

    [Fact]
    public async Task Changes_nothing_when_no_site_answers()
    {
        foreach (var name in new[] { "a", "b" })
        {
            Sites.Answers[$"https://{name}.example.com/"] = () => throw new HttpRequestException(HttpRequestError.NameResolutionError);
            await CreateAsync(Request(name, $"https://{name}.example.com/"));
        }

        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Client.PutAsync("/api/links/check", null)).StatusCode);

        Assert.All((await Client.GetFromJsonAsync<LinkResponse[]>("/api/links", Json))!, l => Assert.Null(l.CheckedAt));
    }

    [Fact]
    public async Task Forgets_the_result_when_the_address_changes()
    {
        Assert.Equal(404, await FindErrorAsync(() => new(HttpStatusCode.NotFound)));
        var id = (await Client.GetFromJsonAsync<LinkResponse[]>("/api/links?search=page", Json))![0].Id;

        await Client.PutAsJsonAsync($"/api/links/{id}", Request("page", Site, "New title"), Json);
        Assert.Equal(404, (await GetAsync(id)).CheckError);

        await Client.PutAsJsonAsync($"/api/links/{id}", Request("page", "https://example.com/new"), Json);
        Assert.Null((await GetAsync(id)).CheckError);
        Assert.Null((await GetAsync(id)).CheckedAt);
    }

    [Fact]
    public async Task Keeps_a_link_that_is_never_opened()
    {
        var link = await CreateAsync(Request("rare"));
        Assert.False(link.IsKept);

        Assert.Equal(HttpStatusCode.NoContent, (await Client.PutAsync($"/api/links/{link.Id}/keep", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.PutAsync("/api/links/99/keep", null)).StatusCode);

        await Client.PutAsJsonAsync($"/api/links/{link.Id}", Request("rare", title: "Changed"), Json);
        Assert.True((await GetAsync(link.Id)).IsKept);
    }
}
