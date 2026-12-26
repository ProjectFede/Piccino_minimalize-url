using System.Net;
using System.Net.Http.Json;
using Piccino.Contracts;

namespace Piccino.Tests;

public class ExtraPartTests() : ApiTest(useKestrel: true)
{
    private Task<HttpResponseMessage> OpenAsync(string path, bool fromBrowser = false)
    {
        var address = Client.BaseAddress!.GetLeftPart(UriPartial.Authority) + path;
        var request = new HttpRequestMessage(
            HttpMethod.Get, new Uri(address, new UriCreationOptions { DangerousDisablePathAndQueryCanonicalization = true }));
        if (fromBrowser)
        {
            request.Headers.Accept.ParseAdd("text/html,*/*;q=0.8");
        }

        return Client.SendAsync(request);
    }

    [Theory]
    [InlineData("https://github.com/ProjectFede", "/gh/Piccino", "https://github.com/ProjectFede/Piccino")]
    [InlineData("https://github.com/ProjectFede", "/GH/Piccino/issues/", "https://github.com/ProjectFede/Piccino/issues/")]
    [InlineData("https://example.com/a/?tab=1&x=%26#top", "/gh/b", "https://example.com/a/b?tab=1&x=%26#top")]
    [InlineData("https://example.com", "/gh/b?tab=2", "https://example.com/b")]
    [InlineData("http://user@example.com:8080", "/gh/b", "http://user@example.com:8080/b")]
    [InlineData("https://example.com/a", "/gh/a%20b%3Fc%23d%25", "https://example.com/a/a%20b%3Fc%23d%25")]
    [InlineData("https://example.com/a", "/gh/b%2Fc", "https://example.com/a/b%2Fc")]
    [InlineData("https://example.com/a", "/gh%2Fb%2fc", "https://example.com/a/b/c")]
    [InlineData("https://example.com/a", "/gh/", "https://example.com/a")]
    [InlineData("https://example.com/a", "/gh/v1..v2", "https://example.com/a/v1..v2")]
    public async Task Opens_a_page_inside_the_address(string target, string path, string expected)
    {
        var link = await CreateAsync(Request("gh", target, acceptsExtra: true));

        var response = await OpenAsync(path);

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal(expected, response.Headers.GetValues("Location").Single());
        link = await GetAsync(link.Id);
        Assert.Equal(1, link.ClickCount);
        Assert.Equal(1, link.DailyClicks.Single().Count);
    }

    [Theory]
    [InlineData("//other.com")]
    [InlineData("///other.com")]
    [InlineData("/https://other.com")]
    [InlineData("/@other.com")]
    [InlineData("/:80@other.com")]
    [InlineData("/%5C%5Cother.com")]
    [InlineData("/%2F%2Fother.com")]
    [InlineData("%2F%2F%2Fother.com")]
    public async Task Never_leaves_the_site(string extra)
    {
        await CreateAsync(Request("gh", "https://example.com:8443", acceptsExtra: true));

        var response = await OpenAsync("/gh" + extra);

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal("https://example.com:8443", response.Headers.Location!.GetLeftPart(UriPartial.Authority));
    }

    [Theory]
    [InlineData("/gh/a/..")]
    [InlineData("/gh/../secret")]
    [InlineData("/gh/a/../../secret")]
    [InlineData("/gh/../gh")]
    [InlineData("/gh/%2e%2E/secret")]
    [InlineData("/gh/.%2e/secret")]
    [InlineData("/gh/%252e%252e/secret")]
    [InlineData("/gh/a%2F..%2Fsecret")]
    [InlineData("/gh/..%5Csecret")]
    [InlineData("/gh%2F..%2Fsecret")]
    public async Task Rejects_parent_folders(string path)
    {
        var link = await CreateAsync(Request("gh", "https://example.com/a/b", acceptsExtra: true));
        await CreateAsync(Request("secret", "https://example.com/secret"));

        var response = await OpenAsync(path);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, (await GetAsync(link.Id)).ClickCount);
    }

    [Fact]
    public async Task Is_off_until_you_turn_it_on()
    {
        var link = await CreateAsync(Request("gh"));
        Assert.False(link.AcceptsExtra);

        Assert.Equal(HttpStatusCode.NotFound, (await OpenAsync("/gh/Piccino", fromBrowser: true)).StatusCode);
        Assert.Equal(0, (await GetAsync(link.Id)).ClickCount);

        await Client.PutAsJsonAsync($"/api/links/{link.Id}", Request("gh", acceptsExtra: true), Json);

        Assert.True((await GetAsync(link.Id)).AcceptsExtra);
        Assert.Equal(HttpStatusCode.Found, (await OpenAsync("/gh/Piccino")).StatusCode);
    }

    [Fact]
    public async Task Respects_limit_and_expiry()
    {
        await CreateAsync(Request("few", clickLimit: 1, acceptsExtra: true));
        await CreateAsync(Request("old", expiresAt: DateTime.UtcNow.AddMinutes(-1), acceptsExtra: true));

        Assert.Equal(HttpStatusCode.Found, (await OpenAsync("/few/a")).StatusCode);
        Assert.Equal(HttpStatusCode.Gone, (await OpenAsync("/few/a")).StatusCode);
        Assert.Equal(HttpStatusCode.Gone, (await OpenAsync("/old/a")).StatusCode);
    }

    [Theory]
    [InlineData("/js/app.js", HttpStatusCode.OK)]
    [InlineData("/api/links", HttpStatusCode.OK)]
    [InlineData("/api/links/999", HttpStatusCode.NotFound)]
    [InlineData("/api/missing/page", HttpStatusCode.NotFound)]
    [InlineData("/api/shutdown", HttpStatusCode.MethodNotAllowed)]
    [InlineData("/openapi/v1.json", HttpStatusCode.OK)]
    [InlineData("/scalar/v1", HttpStatusCode.OK)]
    public async Task Leaves_reserved_paths_alone(string path, HttpStatusCode expected)
    {
        await CreateAsync(Request("js", acceptsExtra: true));

        Assert.Equal(expected, (await OpenAsync(path, fromBrowser: true)).StatusCode);
    }

    [Fact]
    public async Task Handles_names_that_are_not_links()
    {
        await CreateGroupAsync("morning");

        Assert.Equal(HttpStatusCode.NotFound, (await OpenAsync("/morning/a", fromBrowser: true)).StatusCode);
        Assert.Equal("/#new=trian", (await OpenAsync("/trian/a", fromBrowser: true)).Headers.Location?.OriginalString);
        Assert.Equal(HttpStatusCode.NotFound, (await OpenAsync("/trian/a")).StatusCode);
    }
}
