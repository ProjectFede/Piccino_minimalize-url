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

    [Fact]
    public async Task Opens_pages_inside_the_address_and_never_leaves_the_site()
    {
        (string Target, string Extra, string Expected)[] cases =
        [
            ("https://github.com/ProjectFede", "/Piccino/issues/", "https://github.com/ProjectFede/Piccino/issues/"),
            ("https://example.com/a/?tab=1#top", "/b?tab=2", "https://example.com/a/b?tab=1&tab=2#top"),
            ("https://example.com/a", "/b?q=x%26y&z=%C3%A8", "https://example.com/a/b?q=x%26y&z=%C3%A8"),
            ("https://example.com/a?id=1", "?q=x", "https://example.com/a?id=1&q=x"),
            ("https://example.com/a", "%20b%2Fc%3Fq%3Dx%20y%26z=1", "https://example.com/a/b/c?q=x%20y&z=1"),
            ("http://user@example.com:8080", "/b", "http://user@example.com:8080/b"),
            ("https://café.example/déjà", "/b", "https://xn--caf-dma.example/d%C3%A9j%C3%A0/b"),
            ("https://example.com/a", "/a%20b%3Fc%23d%25", "https://example.com/a/a%20b%3Fc%23d%25"),
            ("https://example.com/a", "%2Fb%2fc", "https://example.com/a/b/c"),
            ("https://example.com/a", "%20b%20c%2Fd", "https://example.com/a/b%20c/d"),
            ("https://example.com", "//other.com", "https://example.com/other.com"),
            ("https://example.com", "/@other.com", "https://example.com/@other.com"),
            ("https://example.com", "%2F%2Fother.com", "https://example.com/other.com")
        ];

        foreach (var (target, extra, expected) in cases)
        {
            var link = await CreateAsync(Request(url: target, acceptsExtra: true));

            var response = await OpenAsync($"/{link.Code}{extra}");

            Assert.Equal(expected, response.Headers.GetValues("Location").Single());
            Assert.Equal(1, (await GetAsync(link.Id)).ClickCount);
        }
    }

    [Fact]
    public async Task Rejects_parent_folders()
    {
        var link = await CreateAsync(Request("gh", "https://example.com/a/b", acceptsExtra: true));

        foreach (var path in new[] { "/gh/../secret", "/gh/.%2e/secret", "/gh/%252e%252e/secret", "/gh/..%5Csecret", "/gh%2F..%2Fsecret" })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await OpenAsync(path)).StatusCode);
        }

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
    public async Task Leaves_reserved_paths_alone()
    {
        await CreateAsync(Request("js", acceptsExtra: true));

        Assert.Equal(HttpStatusCode.OK, (await OpenAsync("/js/app.js")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await OpenAsync("/scalar/v1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await OpenAsync("/api/missing/page", fromBrowser: true)).StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await OpenAsync("/api/shutdown")).StatusCode);
    }
}
