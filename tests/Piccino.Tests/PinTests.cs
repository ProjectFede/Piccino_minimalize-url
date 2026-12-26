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
    public async Task Saves_pinned_links_in_the_chosen_order()
    {
        var ids = await CreateManyAsync(3);
        Assert.Empty(await GetPinnedAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await PinAsync(ids[2], ids[0])).StatusCode);
        Assert.Equal(["link-2", "link-0"], await GetPinnedAsync());

        await PinAsync(ids[0], ids[1], ids[2]);
        Assert.Equal(["link-0", "link-1", "link-2"], await GetPinnedAsync());

        await PinAsync();
        Assert.Empty(await GetPinnedAsync());
    }

    [Fact]
    public async Task Pins_up_to_five_links()
    {
        var ids = await CreateManyAsync(6);

        Assert.Equal(HttpStatusCode.NoContent, (await PinAsync(ids[..5])).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PinAsync(ids)).StatusCode);

        Assert.Equal(5, (await GetPinnedAsync()).Length);
    }

    [Fact]
    public async Task Changes_nothing_when_a_link_is_missing()
    {
        var ids = await CreateManyAsync(2);
        await PinAsync(ids[0]);

        Assert.Equal(HttpStatusCode.NotFound, (await PinAsync(ids[1], 99)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Client.PutAsJsonAsync("/api/links/pinned", new { })).StatusCode);

        Assert.Equal(["link-0"], await GetPinnedAsync());
    }

    [Fact]
    public async Task Keeps_the_pin_when_the_link_changes_and_forgets_deleted_links()
    {
        var ids = await CreateManyAsync(3);
        await PinAsync(ids);

        await Client.PutAsJsonAsync($"/api/links/{ids[0]}", Request("renamed"), Json);
        await Client.DeleteAsync($"/api/links/{ids[1]}");

        Assert.Equal(["renamed", "link-2"], await GetPinnedAsync());
    }
}
