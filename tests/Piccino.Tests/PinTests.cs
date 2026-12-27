using System.Net;
using System.Net.Http.Json;
using Piccino.Contracts;

namespace Piccino.Tests;

public class PinTests : ApiTest
{
    private Task<HttpResponseMessage> PinAsync(params int[] ids) =>
        Client.PutAsJsonAsync("/api/links/pinned", new PinLinksRequest(ids));

    private async Task<string[]> GetPinnedAsync() =>
        [.. (await Client.GetFromJsonAsync<LinkResponse[]>("/api/links", Json))!
            .Where(l => l.PinOrder is not null)
            .OrderBy(l => l.PinOrder)
            .Select(l => l.Code)];

    private async Task<int[]> CreateManyAsync(int count)
    {
        var ids = new int[count];
        for (var i = 0; i < count; i++)
        {
            ids[i] = (await CreateAsync(Request($"link-{i}"))).Id;
        }

        return ids;
    }

    [Fact]
    public async Task Saves_up_to_five_pinned_links_in_the_chosen_order()
    {
        var ids = await CreateManyAsync(6);
        Assert.Empty(await GetPinnedAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await PinAsync(ids[2], ids[0])).StatusCode);
        Assert.Equal(["link-2", "link-0"], await GetPinnedAsync());

        await PinAsync(ids[0], ids[1], ids[2]);
        Assert.Equal(["link-0", "link-1", "link-2"], await GetPinnedAsync());

        Assert.Equal(HttpStatusCode.BadRequest, (await PinAsync(ids)).StatusCode);
        Assert.Equal(3, (await GetPinnedAsync()).Length);

        await PinAsync();
        Assert.Empty(await GetPinnedAsync());
    }
}
