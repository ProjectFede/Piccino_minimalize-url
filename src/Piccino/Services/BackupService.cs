using Microsoft.EntityFrameworkCore;
using Piccino.Contracts;
using Piccino.Data;
using Piccino.Models;

namespace Piccino.Services;

public class BackupService(PiccinoDbContext db)
{
    public async Task<Backup> CreateAsync()
    {
        var tags = await db.Tags.AsNoTracking().OrderBy(t => t.Name).ToListAsync();
        var links = await db.ShortLinks.AsNoTracking()
            .Include(l => l.Tag)
            .Include(l => l.DailyClicks)
            .OrderBy(l => l.Id)
            .ToListAsync();
        var groups = await db.Groups.AsNoTracking().Include(g => g.Links).ThenInclude(l => l.Link).OrderBy(g => g.Name).ToListAsync();

        return new(
            [.. tags.Select(t => new BackupTag(t.Name, t.Color))],
            [.. links.Select(l => new BackupLink(
                l.Code, l.TargetUrl, l.Title, l.CreatedAt, l.ExpiresAt, l.ClickLimit, l.ClickCount, l.Tag?.Name,
                [.. l.DailyClicks.OrderBy(c => c.Date).Select(c => new DailyClicksResponse(c.Date, c.Count))],
                l.AcceptsExtra,
                l.IsKept))],
            [.. groups.Select(g => new BackupGroup(g.Name, [.. g.GetOrderedLinks().Select(l => l.Link.Code)]))],
            [.. links.Where(l => l.PinOrder is not null).OrderBy(l => l.PinOrder).Select(l => l.Code)]);
    }

    public async Task<ImportResult> RestoreAsync(Backup backup)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();

        var tags = (await db.Tags.ToListAsync())
            .DistinctBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(t => t.Name, StringComparer.OrdinalIgnoreCase);
        foreach (var saved in backup.Tags)
        {
            var tag = new Tag { Name = saved.Name.Trim(), Color = saved.Color };
            if (tags.TryAdd(tag.Name, tag))
            {
                db.Tags.Add(tag);
            }
        }

        var links = await db.ShortLinks.ToDictionaryAsync(l => l.Code, StringComparer.OrdinalIgnoreCase);
        var groups = await db.Groups.Select(g => g.Name).ToHashSetAsync(StringComparer.OrdinalIgnoreCase);
        var pinned = links.Values.Where(l => l.PinOrder is not null).ToList();
        var added = new HashSet<ShortLink>();
        foreach (var saved in backup.Links.Where(l => l.CanRestore()))
        {
            var link = new ShortLink
            {
                Code = saved.Code,
                TargetUrl = saved.TargetUrl,
                Title = saved.Title,
                CreatedAt = saved.CreatedAt,
                ExpiresAt = saved.ExpiresAt,
                ClickLimit = saved.ClickLimit,
                ClickCount = saved.ClickCount,
                AcceptsExtra = saved.AcceptsExtra,
                IsKept = saved.IsKept,
                Tag = saved.Tag is null ? null : tags.GetValueOrDefault(saved.Tag),
                DailyClicks = [.. saved.DailyClicks
                    .DistinctBy(c => c.Date)
                    .Select(c => new DailyClicks { Date = c.Date, Count = c.Count })]
            };
            if (!groups.Contains(link.Code) && links.TryAdd(link.Code, link))
            {
                db.ShortLinks.Add(link);
                await db.SaveChangesAsync();
                added.Add(link);
            }
        }

        var order = pinned.Max(l => l.PinOrder) ?? -1;
        foreach (var link in (backup.Pinned ?? [])
            .Select(code => added.FirstOrDefault(l => l.Code.Equals(code, StringComparison.OrdinalIgnoreCase)))
            .OfType<ShortLink>()
            .Distinct()
            .Take(PinLinksRequest.MaxLinks - pinned.Count))
        {
            link.PinOrder = ++order;
        }

        foreach (var saved in backup.Groups)
        {
            if (!links.ContainsKey(saved.Name) && groups.Add(saved.Name))
            {
                db.Groups.Add(new()
                {
                    Name = saved.Name,
                    Links = [.. saved.Links
                        .Select(code => links.GetValueOrDefault(code))
                        .OfType<ShortLink>()
                        .Distinct()
                        .Select((link, position) => new GroupLink { Link = link, Position = position })]
                });
            }
        }

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return new(added.Count, backup.Links.Length - added.Count);
    }
}
