using System.Net;
using System.Net.Http.Json;
using Piccino.Contracts;
using Piccino.Models;

namespace Piccino.Tests;

public class TagTests : ApiTest
{
    private async Task<TagSummary[]> GetTagsAsync() =>
        (await Client.GetFromJsonAsync<TagSummary[]>("/api/tags", Json))!;

    private Task<HttpResponseMessage> PutAsync(int id, TagRequest request) =>
        Client.PutAsJsonAsync($"/api/tags/{id}", request, Json);

    [Fact]
    public async Task Lists_tags_with_link_count()
    {
        var work = await CreateTagAsync("work", TagColor.Pink);
        await CreateTagAsync("home", TagColor.Blue);
        await CreateAsync(Request("a", tagId: work));
        await CreateAsync(Request("b", tagId: work));

        var tags = await GetTagsAsync();

        Assert.Equal([("home", TagColor.Blue, 0), ("work", TagColor.Pink, 2)], tags.Select(t => (t.Name, t.Color, t.LinkCount)));
        Assert.Contains("\"color\":\"pink\"", await Client.GetStringAsync("/api/links"));
    }

    [Fact]
    public async Task Renames_and_recolors_tag_in_its_links()
    {
        var id = await CreateTagAsync("work", TagColor.Blue);
        var link = await CreateAsync(Request("a", tagId: id));

        var response = await PutAsync(id, new("office", TagColor.Orange));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new TagResponse(id, "office", TagColor.Orange), (await GetAsync(link.Id)).Tag);

        await CreateTagAsync("Università");
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(id, new("OFFICE"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await PutAsync(id, new("UNIVERSITÀ"))).StatusCode);
        Assert.Equal(
            HttpStatusCode.Conflict,
            (await Client.PostAsJsonAsync("/api/tags", new TagRequest("università"), Json)).StatusCode);
    }

    [Fact]
    public async Task Deleting_tag_keeps_its_links()
    {
        var id = await CreateTagAsync("work");
        var link = await CreateAsync(Request("a", tagId: id));

        var response = await Client.DeleteAsync($"/api/tags/{id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Null((await GetAsync(link.Id)).Tag);
        Assert.Empty(await GetTagsAsync());
    }
}
