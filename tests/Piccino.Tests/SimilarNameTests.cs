using System.Net.Http.Json;
using Piccino.Contracts;

namespace Piccino.Tests;

public class SimilarNameTests : ApiTest
{
    private async Task<string?> FindAsync(string name) =>
        (await Client.GetFromJsonAsync<SimilarName>($"/api/links/similar?name={name}"))!.Name;

    [Theory]
    [InlineData("trian", "trains")]
    [InlineData("TRAINS1", "trains")]
    [InlineData("trins", "trains")]
    [InlineData("hg", "gh")]
    [InlineData("g", "gh")]
    [InlineData("mornin", "morning")]
    [InlineData("free", "freecodecamp")]
    [InlineData("camp", "freecodecamp")]
    [InlineData("github", "gh")]
    [InlineData("gitub", "gh")]
    [InlineData("pintrest", "pi")]
    [InlineData("won", "winSCP")]
    [InlineData("wim", "winSCP")]
    [InlineData("wni", "winSCP")]
    [InlineData("wnscp", "winSCP")]
    [InlineData("frexcode", "freecodecamp")]
    [InlineData("qwerty", null)]
    [InlineData("zzz", null)]
    [InlineData("fr", null)]
    [InlineData("xy", null)]
    [InlineData("calendar", null)]
    [InlineData("", null)]
    public async Task Finds_the_closest_name(string name, string? expected)
    {
        await CreateAsync(Request("trains"));
        await CreateAsync(Request("gh", title: "My GitHub"));
        await CreateAsync(Request("freecodecamp"));
        await CreateAsync(Request("winSCP"));
        await CreateAsync(Request("pi", "https://it.pinterest.com", "Boards"));
        await CreateGroupAsync("morning");

        Assert.Equal(expected, await FindAsync(name));
    }

    [Fact]
    public async Task Prefers_the_closest_then_the_most_used()
    {
        await CreateAsync(Request("maps"));
        await CreateAsync(Request("mail"));
        await CreateAsync(Request("main"));
        await Client.GetAsync("/mail");

        Assert.Equal("mail", await FindAsync("mai"));
        Assert.Equal("maps", await FindAsync("map"));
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
