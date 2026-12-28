using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Piccino.Services;

namespace Piccino.Controllers;

[ApiController]
public partial class RedirectController(LinkService links, GroupService groups) : ControllerBase
{
    [HttpGet("/{code:regex(^[[a-zA-Z0-9-]]+$)}")]
    [HttpGet("/{code:regex(^(?!(api|openapi|scalar)$)[[a-zA-Z0-9-]]+(|( |%2F).*)$)}/{**extra}")]
    [ResponseCache(NoStore = true)]
    public async Task<IActionResult> Open()
    {
        if (Request.Headers["Sec-Purpose"].ToString().Contains("prefetch"))
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        var (code, extra, query) = ReadPath();
        var result = await links.RegisterClickAsync(code, extra, query);
        if (result.Outcome == ClickOutcome.Registered)
        {
            return Redirect(result.TargetUrl!);
        }

        var group = result.Outcome == ClickOutcome.NotFound ? await groups.FindAsync(code) : null;
        if (group is not null && extra == "")
        {
            return Redirect($"/#group={group.Id}");
        }

        return result.Outcome switch
        {
            ClickOutcome.Expired => Error(
                StatusCodes.Status410Gone, "Link expired", $"/{code} has expired or reached its click limit."),
            ClickOutcome.InvalidExtra => Error(
                StatusCodes.Status400BadRequest, "Invalid extra part", "The extra part can't contain \"..\"."),
            ClickOutcome.NotFound when group is null => Error(
                StatusCodes.Status404NotFound, "Link not found", $"/{code} does not exist."),
            _ => Error(
                StatusCodes.Status404NotFound, "Extra part not accepted", $"/{code} doesn't accept an extra part.")
        };
    }

    private IActionResult Error(int status, string title, string detail)
    {
        if (!Request.Headers.Accept.ToString().Contains("text/html"))
        {
            return Problem(statusCode: status, title: title, detail: detail);
        }

        Response.StatusCode = status;
        return File("~/index.html", "text/html; charset=utf-8");
    }

    private (string Code, string Extra, string Query) ReadPath()
    {
        var query = Request.QueryString.ToUriComponent().TrimStart('?');
        var path = HttpContext.Features.GetRequiredFeature<IHttpRequestFeature>().RawTarget.Split('?')[0];
        if (!path.StartsWith('/'))
        {
            path = Request.Path.ToUriComponent();
        }

        var separator = SeparatorPattern().Match(path, 1);
        if (!separator.Success)
        {
            return (Uri.UnescapeDataString(path[1..]), "", query);
        }

        var code = Uri.UnescapeDataString(path[1..separator.Index]);
        var extra = path[(separator.Index + separator.Length)..];
        if (separator.Value == "/")
        {
            return (code, extra, query);
        }

        var parts = QueryStartPattern().Split(extra, 2);
        return (
            code,
            parts[0].Replace("%2F", "/", StringComparison.OrdinalIgnoreCase),
            parts.Length == 1 ? query : parts[1]
                .Replace("%3D", "=", StringComparison.OrdinalIgnoreCase)
                .Replace("%26", "&", StringComparison.OrdinalIgnoreCase));
    }

    [GeneratedRegex("/|%2F|%20", RegexOptions.IgnoreCase)]
    private static partial Regex SeparatorPattern();

    [GeneratedRegex("%3F", RegexOptions.IgnoreCase)]
    private static partial Regex QueryStartPattern();
}
