using System.Net;

namespace Piccino.Tests;

public class RedirectTests : ApiTest
{
    [Fact]
    public async Task Redirects_and_counts_click()
    {
        var link = await CreateAsync(Request("gh", "https://github.com/ProjectFede?tab=repositories"));

        using var preload = new HttpRequestMessage(HttpMethod.Get, "/gh") { Headers = { { "Sec-Purpose", "prefetch;prerender" } } };
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Client.SendAsync(preload)).StatusCode);

        var response = await Client.GetAsync("/GH?tab=stars");

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal("https://github.com/ProjectFede?tab=repositories", response.Headers.Location?.AbsoluteUri);
        Assert.True(response.Headers.CacheControl?.NoStore);
        link = await GetAsync(link.Id);
        Assert.Equal(1, link.ClickCount);
        var day = Assert.Single(link.DailyClicks);
        Assert.Equal(DateOnly.FromDateTime(DateTime.Now), day.Date);
        Assert.Equal(1, day.Count);
    }

    [Fact]
    public async Task Stops_at_limit_when_clicks_arrive_together()
    {
        var link = await CreateAsync(Request("few", clickLimit: 20));

        var responses = await Task.WhenAll(Enumerable.Range(0, 50).Select(_ => Client.GetAsync("/few")));

        Assert.Equal(20, responses.Count(r => r.StatusCode == HttpStatusCode.Found));
        Assert.Equal(30, responses.Count(r => r.StatusCode == HttpStatusCode.Gone));
        link = await GetAsync(link.Id);
        Assert.Equal(20, link.ClickCount);
        Assert.Equal(20, link.DailyClicks.Sum(c => c.Count));
        Assert.False(link.IsActive);
    }

    [Fact]
    public async Task Shows_a_page_when_a_browser_cannot_open_the_link()
    {
        await CreateAsync(Request("old", expiresAt: DateTime.UtcNow.AddMinutes(-1)));
        await CreateAsync(Request("off"));

        foreach (var (path, status) in new[]
        {
            ("/gym", HttpStatusCode.NotFound), ("/old", HttpStatusCode.Gone), ("/off/page", HttpStatusCode.NotFound)
        })
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Accept.ParseAdd("text/html,*/*;q=0.8");

            var response = await Client.SendAsync(request);

            Assert.Equal(status, response.StatusCode);
            Assert.Contains("<title>Piccino</title>", await response.Content.ReadAsStringAsync());
            Assert.Equal(status, (await Client.GetAsync(path)).StatusCode);
        }
    }
}
