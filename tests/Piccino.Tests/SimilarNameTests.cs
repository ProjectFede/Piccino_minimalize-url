using System.Net.Http.Json;
using Piccino.Contracts;

namespace Piccino.Tests;

public class SimilarNameTests : ApiTest
{
    private async Task<string?> FindAsync(string name) =>
        (await Client.GetFromJsonAsync<SimilarName>($"/api/links/similar?name={name}"))!.Name;

    [Fact]
    public async Task Finds_the_closest_name()
    {
        await CreateAsync(Request("trains"));
        await CreateAsync(Request("gh", title: "My GitHub"));
        await CreateAsync(Request("winSCP"));
        await CreateAsync(Request("pi", "https://it.pinterest.com", "Boards"));
        await CreateGroupAsync("morning");

        foreach (var (name, expected) in new[]
        {
            ("trian", "trains"), ("hg", "gh"), ("github", "gh"), ("won", "winSCP"), ("pintrest", "pi"), ("mornin", "morning"),
            ("fr", null), ("calendar", null), ("", null)
        })
        {
            Assert.Equal(expected, await FindAsync(name));
        }
    }

    [Fact]
    public async Task Skips_links_that_no_longer_work()
    {
        await CreateAsync(Request("trains", expiresAt: DateTime.UtcNow.AddMinutes(-1)));
        await CreateAsync(Request("train", clickLimit: 1));
        await Client.GetAsync("/train");

        Assert.Null(await FindAsync("trian"));
    }
}
