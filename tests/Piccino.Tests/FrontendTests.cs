namespace Piccino.Tests;

public class FrontendTests : ApiTest
{
    [Fact]
    public async Task Serves_frontend_files()
    {
        foreach (var (path, type) in new[] { ("/", "text/html"), ("/js/app.js", "text/javascript"), ("/fonts/space-grotesk.woff2", "font/woff2") })
        {
            var response = await Client.GetAsync(path);

            Assert.Equal(type, response.Content.Headers.ContentType?.MediaType);
            Assert.True(response.Headers.CacheControl?.NoCache);
        }
    }
}
