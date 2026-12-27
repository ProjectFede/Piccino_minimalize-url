namespace Piccino.Models;

public class GroupLink
{
    public int LinkGroupId { get; set; }
    public int ShortLinkId { get; set; }
    public ShortLink Link { get; set; } = null!;
    public int Position { get; set; }
}
