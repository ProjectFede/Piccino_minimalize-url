using System.Net;
using System.Net.Http.Json;
using Piccino.Contracts;

namespace Piccino.Tests;

public class CreateLinkTests : ApiTest
{
    [Fact]
    public async Task Creates_link_with_all_values()
    {
        var expiresAt = new DateTime(2099, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        var tagId = await CreateTagAsync("work");

        var response = await PostAsync(Request("gh", "https://github.com/ProjectFede", "My GitHub", tagId, expiresAt, 50));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var link = await GetAsync((await response.Content.ReadFromJsonAsync<LinkResponse>(Json))!.Id);
        Assert.Equal("gh", link.Code);
        Assert.Equal("https://github.com/ProjectFede", link.TargetUrl);
        Assert.Equal("My GitHub", link.Title);
        Assert.Equal("work", link.Tag?.Name);
        Assert.Equal(expiresAt, link.ExpiresAt);
        Assert.Equal(DateTimeKind.Utc, link.ExpiresAt!.Value.Kind);
        Assert.Equal(DateTimeKind.Utc, link.CreatedAt.Kind);
        Assert.Equal(50, link.ClickLimit);
        Assert.Equal(0, link.ClickCount);
        Assert.True(link.IsActive);
    }

    [Fact]
    public async Task Gives_different_codes_to_links_of_the_same_site()
    {
        var codes = new List<string>();
        foreach (var url in new[] { "https://google.com", "https://drive.google.com", "https://drive.google.com/a", "https://google.com/b" })
        {
            codes.Add((await CreateAsync(Request(url: url))).Code);
        }

        Assert.Equal(["google", "google-drive", "google-2", "google-3"], codes);
    }

    [Fact]
    public async Task Rejects_code_in_use_ignoring_case()
    {
        await CreateAsync(Request("docs"));

        var response = await PostAsync(Request("DOCS"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("/DOCS is already in use", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Creates_code_once_when_requests_arrive_together()
    {
        var responses = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => PostAsync(Request("same"))));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(19, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(["same"], await GetCodesAsync());
    }

    [Fact]
    public async Task Takes_name_and_title_from_the_address()
    {
        foreach (var (url, code, title) in new[]
        {
            ("https://www.github.com/ProjectFede", "github", "Github"),
            ("https://www.bbc.co.uk/news", "bbc", "Bbc"),
            ("http://192.168.1.1/admin", "192-168-1-1", "192.168.1.1"),
            ("https://api.com", "api-2", "Api")
        })
        {
            var suggestion = await Client.GetFromJsonAsync<LinkSuggestion>($"/api/links/suggestion?url={Uri.EscapeDataString(url)}");

            Assert.Equal(new(code, title, url), suggestion);
            Assert.Equal(code, (await CreateAsync(Request(url: url))).Code);
        }
    }

    [Fact]
    public async Task Removes_tracking_from_new_addresses()
    {
        foreach (var (url, expected) in new[]
        {
            ("https://example.com/?utm_source=mail&id=1&UTM_medium=x#top", "https://example.com/?id=1#top"),
            ("https://example.com/a?utm_source=mail", "https://example.com/a"),
            ("https://example.com/#/page?utm_source=mail", "https://example.com/#/page?utm_source=mail"),
            ("https://example.com/?my_utm_id=1", "https://example.com/?my_utm_id=1")
        })
        {
            Assert.Equal(expected, (await CreateAsync(Request(url: url))).TargetUrl);
        }
    }

    [Fact]
    public async Task Rejects_invalid_values()
    {
        LinkRequest[] requests =
        [
            Request(url: null), Request(url: "github.com"), Request(url: "ftp://example.com"), Request(url: "javascript:alert(1)"),
            Request(url: "http://192.168.1.300"), Request(url: "https://example.com.1/a"),
            Request("a b"), Request("app.js"), Request("café"), Request(new string('a', 31)), Request("SCALAR"),
            Request(clickLimit: 0), Request(title: new string('a', 201)), Request(tagId: 99)
        ];

        foreach (var request in requests)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(request)).StatusCode);
        }

        Assert.Empty(await GetCodesAsync());
    }
}
