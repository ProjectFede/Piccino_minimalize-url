using System.Net;

namespace Piccino.Tests;

public class FrontendTests : ApiTest
{
    [Theory]
    [InlineData("/", "text/html")]
    [InlineData("/js/app.js", "text/javascript")]
    [InlineData("/fonts/space-grotesk.woff2", "font/woff2")]
    public async Task Serves_frontend_files(string path, string contentType)
    {
        var response = await Client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(contentType, response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoCache);
    }
}
