using System.Net;
using System.Net.Http.Json;
using Piccino.Contracts;

namespace Piccino.Tests;

public class BulkTests : ApiTest
{
    private Task<HttpResponseMessage> DeleteAsync(params int[] ids) =>
        Client.PostAsJsonAsync("/api/links/delete", new DeleteLinksRequest(ids));

    private Task<HttpResponseMessage> ChangeTagAsync(int? tagId, params int[] ids) =>
        Client.PutAsJsonAsync("/api/links/tag", new ChangeTagRequest(ids, tagId));

    [Fact]
    public async Task Deletes_all_the_selected_links_or_none()
    {
        var a = await CreateAsync(Request("a"));
        var b = await CreateAsync(Request("b"));
        await Client.GetAsync("/a");

        var response = await DeleteAsync(a.Id, 99, b.Id);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(["a", "b"], await GetCodesAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await DeleteAsync(a.Id)).StatusCode);
        Assert.Equal(["b"], await GetCodesAsync());
    }

    [Fact]
    public async Task Changes_and_removes_tag_of_selected_links()
    {
        var work = await CreateTagAsync("work");
        var study = await CreateTagAsync("study");
        var a = await CreateAsync(Request("a", tagId: work));
        var b = await CreateAsync(Request("b"));
        var c = await CreateAsync(Request("c", tagId: work));

        Assert.Equal(HttpStatusCode.NoContent, (await ChangeTagAsync(study, a.Id, b.Id)).StatusCode);

        Assert.Equal("study", (await GetAsync(a.Id)).Tag?.Name);
        Assert.Equal("study", (await GetAsync(b.Id)).Tag?.Name);
        Assert.Equal("work", (await GetAsync(c.Id)).Tag?.Name);

        Assert.Equal(HttpStatusCode.NoContent, (await ChangeTagAsync(null, a.Id, c.Id)).StatusCode);

        Assert.Null((await GetAsync(a.Id)).Tag);
        Assert.Equal("study", (await GetAsync(b.Id)).Tag?.Name);
        Assert.Null((await GetAsync(c.Id)).Tag);
    }
}
