using System.Net;
using System.Net.Http.Json;
using Piccino.Contracts;

namespace Piccino.Tests;

public class ShortcutTests : ApiTest
{
    [Fact]
    public async Task Creates_desktop_shortcut_once()
    {
        var canCreate = await Client.GetStringAsync("/api/shortcut") == "true";

        var response = await Client.PutAsync("/api/shortcut", null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(canCreate, File.Exists(ShortcutPath));
        Assert.Equal(OperatingSystem.IsWindows(), canCreate);
        Assert.Equal("false", await Client.GetStringAsync("/api/shortcut"));
    }

    [Fact]
    public async Task Turns_start_with_windows_on_and_off()
    {
        var startup = await Client.GetFromJsonAsync<StartupResponse>("/api/startup");
        Assert.Equal(new(OperatingSystem.IsWindows(), false), startup);

        await Client.PutAsync("/api/startup", null);
        startup = await Client.GetFromJsonAsync<StartupResponse>("/api/startup");
        Assert.Equal(OperatingSystem.IsWindows(), startup!.IsEnabled);
        Assert.Equal(OperatingSystem.IsWindows(), File.Exists(StartupPath));

        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync("/api/startup")).StatusCode);
        Assert.False(File.Exists(StartupPath));
    }

    [Fact]
    public async Task Uses_only_a_valid_and_free_hotkey()
    {
        foreach (var keys in new[] { "", "Ctrl+P", "Ctrl+Alt+F1", "Alt+Ctrl+K" })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await SetHotkeyAsync(keys)).StatusCode);
        }

        var chosen = OperatingSystem.IsWindows() ? "Ctrl+Alt+Shift+9" : null;
        Assert.Equal(HttpStatusCode.NoContent, (await SetHotkeyAsync("Ctrl+Alt+Shift+9")).StatusCode);
        Assert.Equal(chosen, await GetHotkeyAsync());

        Hotkey.IsFree = false;
        Assert.Equal(
            OperatingSystem.IsWindows() ? HttpStatusCode.Conflict : HttpStatusCode.NoContent,
            (await SetHotkeyAsync("Ctrl+Shift+7")).StatusCode);
        Assert.Equal(chosen, await GetHotkeyAsync());

        Hotkey.IsFree = true;
        await Client.DeleteAsync("/api/shortcut/hotkey");
        Hotkey.Restore();
        Assert.Null(await GetHotkeyAsync());
    }

    private Task<HttpResponseMessage> SetHotkeyAsync(string keys) =>
        Client.PutAsJsonAsync("/api/shortcut/hotkey", new HotkeyRequest(keys));

    private async Task<string?> GetHotkeyAsync() =>
        (await Client.GetFromJsonAsync<HotkeyResponse>("/api/shortcut/hotkey"))!.Keys;
}
