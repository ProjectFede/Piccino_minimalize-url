using Piccino.Models;

namespace Piccino.Contracts;

public record GroupResponse(int Id, string Name, int[] LinkIds)
{
    public static GroupResponse From(LinkGroup group) => new(group.Id, group.Name, [.. group.GetOrderedLinks().Select(l => l.ShortLinkId)]);
}

public record GroupOpened(int Opened, int Skipped);
