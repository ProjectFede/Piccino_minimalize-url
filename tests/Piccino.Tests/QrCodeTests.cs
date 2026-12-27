using System.Net;

namespace Piccino.Tests;

public class QrCodeTests : ApiTest
{
    [Fact]
    public async Task Returns_an_image_if_the_address_fits()
    {
        var longest = await CreateAsync(Request("a", "https://example.com/".PadRight(2048, 'a')));
        var tooLong = await CreateAsync(Request("b", "https://example.com/".PadRight(2048, 'è')));

        Assert.StartsWith("<svg", await Client.GetStringAsync($"/api/links/{longest.Id}/qr"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Client.GetAsync($"/api/links/{tooLong.Id}/qr")).StatusCode);
    }
}
