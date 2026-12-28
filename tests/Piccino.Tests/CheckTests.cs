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

    private async Task<int?> FindErrorAsync(int id, Func<HttpResponseMessage> answer)
    {
        Sites.Answers[Site] = answer;
        await CheckAsync();
        return (await GetAsync(id)).CheckError;
    }

    private async Task<LinkResponse> CreatePageAsync()
    {
        await CreateAsync(Request("working", "https://working.example.com/"));
        return await CreateAsync(Request("page", Site));
    }

    [Fact]
    public async Task Reports_only_missing_pages_and_unreachable_sites()
    {
        var id = (await CreatePageAsync()).Id;

        Assert.Equal(404, await FindErrorAsync(id, () => new(HttpStatusCode.NotFound)));
        Assert.Equal(410, await FindErrorAsync(id, () => new(HttpStatusCode.Gone)));
        Assert.Equal(0, await FindErrorAsync(id, () => throw new HttpRequestException(HttpRequestError.NameResolutionError)));
        Assert.Equal(0, await FindErrorAsync(id, () => throw new TaskCanceledException()));
        Assert.Null(await FindErrorAsync(id, () => new(HttpStatusCode.Forbidden)));
        Assert.Null(await FindErrorAsync(id, () => new(HttpStatusCode.InternalServerError)));
        Assert.Null(await FindErrorAsync(id, () => throw new HttpRequestException(HttpRequestError.SecureConnectionError)));
        Assert.Null(await FindErrorAsync(id, () => Redirect(Site)));
    }

    [Fact]
    public async Task Follows_redirects_only_inside_the_same_site()
    {
        Sites.Answers["https://example.com/moved"] = () => new(HttpStatusCode.NotFound);
        var id = (await CreatePageAsync()).Id;
        Assert.Equal(404, await FindErrorAsync(id, () => Redirect("/moved")));

        Sites.Visited.Clear();
        Assert.Null(await FindErrorAsync(id, () => Redirect("https://login.other.com/")));
        Assert.Equal(["https://example.com/page", "https://working.example.com/"], Sites.Visited.Order());

        foreach (var address in new[] { "//", "ftp://example.com/moved" })
        {
            Assert.Null(await FindErrorAsync(id, () => Redirect(address)));
        }

        Assert.DoesNotContain(Sites.Visited, v => v.StartsWith("ftp"));
    }

    [Fact]
    public async Task Contacts_a_few_active_sites_at_a_time_and_counts_no_clicks()
    {
        for (var i = 0; i < 20; i++)
        {
            await CreateAsync(Request($"site-{i}", $"https://site-{i}.example.com/"));
        }

        await CreateAsync(Request("old", "https://old.example.com/", expiresAt: DateTime.UtcNow.AddDays(-1)));
        await CreateAsync(Request("loop", "http://localhost:5211/site-1"));
        Assert.Empty(Sites.Visited);

        Assert.Equal(new CheckResult(20, 0), await CheckAsync());

        Assert.Equal(20, Sites.Visited.Distinct().Count());
        Assert.InRange(Sites.MostAtOnce, 2, 5);
        Assert.All((await Client.GetFromJsonAsync<LinkResponse[]>("/api/links", Json))!, l => Assert.Equal(0, l.ClickCount));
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
        var id = (await CreatePageAsync()).Id;
        Assert.Equal(404, await FindErrorAsync(id, () => new(HttpStatusCode.NotFound)));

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
