using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Piccino.Services;

namespace Piccino.Controllers;

[ApiController]
public partial class RedirectController(LinkService links, GroupService groups) : ControllerBase
{
    [HttpGet("/{code:regex(^[[a-zA-Z0-9-]]+$)}")]
    [HttpGet("/{code:regex(^(?!(api|openapi|scalar)$)[[a-zA-Z0-9-]]+(|%2F.*)$)}/{**extra}")]
    [ResponseCache(NoStore = true)]
    public async Task<IActionResult> Open()
    {
        var (code, extra) = ReadPath();
        var result = await links.RegisterClickAsync(code, extra);
        if (result.Outcome == ClickOutcome.Registered)
        {
            return Redirect(result.TargetUrl!);
        }

        if (result.Outcome == ClickOutcome.Expired)
        {
            return Problem(
                statusCode: StatusCodes.Status410Gone,
                title: "Link expired",
                detail: $"/{code} has expired or reached its click limit.");
        }

        if (result.Outcome == ClickOutcome.InvalidExtra)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid extra part",
                detail: "The extra part can't contain \"..\".");
        }

        var group = result.Outcome == ClickOutcome.NotFound ? await groups.FindAsync(code) : null;
        if (group is not null && extra == "")
        {
            return Redirect($"/#group={group.Id}");
        }

        if (group is not null || result.Outcome == ClickOutcome.ExtraNotAccepted)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Extra part not accepted",
                detail: $"/{code} doesn't accept an extra part.");
        }

        return Request.Headers.Accept.ToString().Contains("text/html")
            ? Redirect($"/#new={code}")
            : Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Link not found",
                detail: $"/{code} does not exist.");
    }

    private (string Code, string Extra) ReadPath()
    {
        var path = HttpContext.Features.GetRequiredFeature<IHttpRequestFeature>().RawTarget.Split('?')[0];
        if (!path.StartsWith('/'))
        {
            path = Request.Path.ToUriComponent();
        }

        var separator = SeparatorPattern().Match(path, 1);
        if (!separator.Success)
        {
            return (Uri.UnescapeDataString(path[1..]), "");
        }

        var extra = path[(separator.Index + separator.Length)..];
        return (
            Uri.UnescapeDataString(path[1..separator.Index]),
            separator.Value == "/" ? extra : SeparatorPattern().Replace(extra, "/"));
    }

    [GeneratedRegex("/|%2F", RegexOptions.IgnoreCase)]
    private static partial Regex SeparatorPattern();
}
