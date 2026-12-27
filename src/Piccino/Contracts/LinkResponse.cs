using Piccino.Models;

namespace Piccino.Contracts;

public record TagResponse(int Id, string Name, TagColor Color)
{
    public static TagResponse From(Tag tag) => new(tag.Id, tag.Name, tag.Color);
}

public record DailyClicksResponse(DateOnly Date, int Count);

public record LinkResponse(
    int Id,
    string Code,
    string TargetUrl,
    string Title,
    DateTime CreatedAt,
    DateTime? ExpiresAt,
    int? ClickLimit,
    int ClickCount,
    bool IsActive,
    bool AcceptsExtra,
    int? PinOrder,
    bool IsKept,
    DateTime? CheckedAt,
    int? CheckError,
    TagResponse? Tag,
    IReadOnlyList<DailyClicksResponse> DailyClicks)
{
    public static LinkResponse From(ShortLink link) => new(
        link.Id,
        link.Code,
        link.TargetUrl,
        link.Title,
        link.CreatedAt,
        link.ExpiresAt,
        link.ClickLimit,
        link.ClickCount,
        (link.ExpiresAt is null || link.ExpiresAt > DateTime.UtcNow)
            && (link.ClickLimit is null || link.ClickCount < link.ClickLimit),
        link.AcceptsExtra,
        link.PinOrder,
        link.IsKept,
        link.CheckedAt,
        link.CheckError,
        link.Tag is null ? null : TagResponse.From(link.Tag),
        [.. link.DailyClicks.OrderBy(c => c.Date).Select(c => new DailyClicksResponse(c.Date, c.Count))]);
}
