using System.Net;
using System.Net.Http.Json;
using Piccino.Contracts;

namespace Piccino.Tests;

public class ImportTests : ApiTest
{
    private Task<HttpResponseMessage> ImportAsync(params ImportedLink[] links) =>
        Client.PostAsJsonAsync("/api/links/import", new ImportRequest(links), Json);

    [Fact]
    public async Task Creates_names_and_skips_saved_addresses()
    {
        await CreateAsync(Request("saved", "https://example.com/saved"));

        var response = await ImportAsync(
            new("https://github.com/a", "A"),
            new("https://github.com/b", null),
            new("https://github.com/a", null),
            new("https://example.com/saved", null),
            new("https:///example.com", null),
            new("http://192.168.1.300", null),
            new("javascript:alert(1)", null),
            new(null, null));

        Assert.Equal(new ImportResult(2, 6), await response.Content.ReadFromJsonAsync<ImportResult>());
        Assert.Equal(["github-2", "github", "saved"], await GetCodesAsync());
        Assert.Equal(HttpStatusCode.BadRequest, (await ImportAsync()).StatusCode);
    }
}
