using Microsoft.AspNetCore.Mvc;
using Piccino.Contracts;
using Piccino.Services;

namespace Piccino.Controllers;

[ApiController]
[Route("api/shortcut")]
public class ShortcutController(Shortcuts shortcuts, Hotkey hotkey) : ControllerBase
{
    [HttpGet]
    public bool CanCreate() => shortcuts.IsSupported && !shortcuts.IsOnDesktop;

    [HttpPut]
    public IActionResult Create()
    {
        if (OperatingSystem.IsWindows() && CanCreate())
        {
            shortcuts.AddToDesktop();
        }

        return NoContent();
    }

    [HttpGet("hotkey")]
    public HotkeyResponse GetHotkey() => new(hotkey.Keys);

    [HttpPut("hotkey")]
    public IActionResult SetHotkey(HotkeyRequest request) =>
        OperatingSystem.IsWindows() && !hotkey.TrySet(request.Keys)
            ? Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Shortcut in use",
                detail: $"Another program is already using {request.Keys.Replace('+', ' ')}. Choose other keys.")
            : NoContent();

    [HttpDelete("hotkey")]
    public IActionResult RemoveHotkey()
    {
        if (OperatingSystem.IsWindows())
        {
            hotkey.Remove();
        }

        return NoContent();
    }
}
