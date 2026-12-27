namespace Piccino.Models;

public class LinkGroup
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public List<GroupLink> Links { get; set; } = [];

    public IEnumerable<GroupLink> GetOrderedLinks() => Links.OrderBy(l => l.Position).ThenBy(l => l.ShortLinkId);
}
