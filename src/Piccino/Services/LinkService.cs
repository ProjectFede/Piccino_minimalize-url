using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Piccino.Contracts;
using Piccino.Data;
using Piccino.Models;
using QRCoder;
using QRCoder.Exceptions;

namespace Piccino.Services;

public class LinkService(PiccinoDbContext db)
{
    private const int StatisticsDays = 30;
    private const int MaxSuggestedLength = 24;
    private const int UniqueConstraintError = 2067;

    private static readonly string[] SecondLevelDomains = ["ac", "co", "com", "edu", "gov", "net", "org"];

    public async Task<List<LinkResponse>> GetAllAsync(string? search, LinkStatus? status, string? tag)
    {
        var query = LinksWithDetails().AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{EscapeLike(search.Trim())}%";
            query = query.Where(l =>
                EF.Functions.Like(l.Code, pattern, "\\")
                || EF.Functions.Like(l.Title, pattern, "\\")
                || EF.Functions.Like(l.TargetUrl, pattern, "\\"));
        }

        if (!string.IsNullOrWhiteSpace(tag))
        {
            var tagName = tag.Trim();
            query = query.Where(l => l.Tag!.Name == tagName);
        }

        var links = await query
            .OrderByDescending(l => l.ClickCount)
            .ThenByDescending(l => l.Id)
            .ToListAsync();

        return [.. links
            .Select(LinkResponse.From)
            .Where(l => status is null || l.IsActive == (status == LinkStatus.Active))];
    }

    public Task<ShortLink?> FindAsync(int id) => LinksWithDetails().SingleOrDefaultAsync(l => l.Id == id);

    public async Task<LinkSuggestion> SuggestAsync(string url)
    {
        var uri = new Uri(url);
        var name = SuggestNames(uri)[0];
        var title = uri.HostNameType == UriHostNameType.Dns && !name.StartsWith("xn--")
            ? char.ToUpperInvariant(name[0]) + name[1..]
            : uri.Host;
        return new(await GenerateCodeAsync(url), title, RemoveTracking(url));
    }

    public async Task<string?> FindSimilarAsync(string name)
    {
        var now = DateTime.UtcNow;
        var links = await db.ShortLinks
            .Where(l => (l.ExpiresAt == null || l.ExpiresAt > now) && (l.ClickLimit == null || l.ClickCount < l.ClickLimit))
            .Select(l => new { l.Code, l.Title, l.TargetUrl, l.ClickCount })
            .ToListAsync();
        var groups = await db.Groups.Select(g => new { g.Name, Words = "", Clicks = 0 }).ToListAsync();

        return links
            .Select(l => new { Name = l.Code, Words = $"{l.Title} {SuggestNames(new Uri(l.TargetUrl))[0]}", Clicks = l.ClickCount })
            .Concat(groups)
            .Select(c => new { c.Name, c.Clicks, Rank = Rank(name.ToLowerInvariant(), c.Name.ToLowerInvariant(), c.Words.ToLowerInvariant()) })
            .Where(c => c.Rank is not null)
            .OrderBy(c => c.Rank)
            .ThenByDescending(c => c.Clicks)
            .FirstOrDefault()?.Name;
    }

    public async Task<(SaveResult Result, ShortLink Link)> CreateAsync(LinkRequest request)
    {
        var link = new ShortLink
        {
            Code = string.Empty,
            TargetUrl = request.TargetUrl!,
            Title = request.TargetUrl!,
            CreatedAt = DateTime.UtcNow
        };
        db.ShortLinks.Add(link);

        return (await SaveAsync(link, request with { TargetUrl = RemoveTracking(request.TargetUrl!) }), link);
    }

    public async Task<ImportResult> ImportAsync(ImportedLink[] links)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var knownUrls = await db.ShortLinks.Select(l => l.TargetUrl).ToHashSetAsync();
        var added = 0;

        foreach (var request in links
            .Select(l => new LinkRequest(l.TargetUrl, null, l.Title, null, null, null))
            .Where(r => !r.Validate(new(r)).Any() && knownUrls.Add(r.TargetUrl!)))
        {
            db.ShortLinks.Add(new()
            {
                Code = await GenerateCodeAsync(request.TargetUrl!),
                TargetUrl = request.TargetUrl!,
                Title = request.Title ?? new Uri(request.TargetUrl!).Host,
                CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
            added++;
        }

        await transaction.CommitAsync();
        return new(added, links.Length - added);
    }

    public Task<SaveResult> UpdateAsync(ShortLink link, LinkRequest request) => SaveAsync(link, request);

    public Task DeleteAsync(ShortLink link) => db.ShortLinks.Where(l => l.Id == link.Id).ExecuteDeleteAsync();

    public async Task<SaveResult> DeleteManyAsync(int[] ids)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var deleted = await db.ShortLinks.Where(l => ids.Contains(l.Id)).ExecuteDeleteAsync();
        if (deleted != ids.Distinct().Count())
        {
            return SaveResult.UnknownLink;
        }

        await transaction.CommitAsync();
        return SaveResult.Saved;
    }

    public async Task<SaveResult> ChangeTagAsync(int[] ids, int? tagId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (tagId is not null && !await db.Tags.AnyAsync(t => t.Id == tagId))
        {
            return SaveResult.UnknownTag;
        }

        var updated = await db.ShortLinks
            .Where(l => ids.Contains(l.Id))
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.TagId, tagId));
        if (updated != ids.Distinct().Count())
        {
            return SaveResult.UnknownLink;
        }

        await transaction.CommitAsync();
        return SaveResult.Saved;
    }

    public async Task<bool> KeepAsync(int id) =>
        await db.ShortLinks.Where(l => l.Id == id).ExecuteUpdateAsync(s => s.SetProperty(l => l.IsKept, true)) > 0;

    public async Task<SaveResult> PinAsync(int[] ids)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var links = await db.ShortLinks.Where(l => l.PinOrder != null || ids.Contains(l.Id)).ToListAsync();
        if (ids.Except(links.Select(l => l.Id)).Any())
        {
            return SaveResult.UnknownLink;
        }

        foreach (var link in links)
        {
            var order = Array.IndexOf(ids, link.Id);
            link.PinOrder = order < 0 ? null : order;
        }

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return SaveResult.Saved;
    }

    public async Task<ClickResult> RegisterClickAsync(string code, string extra = "", string query = "")
    {
        if (GoesToParent(extra))
        {
            return new(ClickOutcome.InvalidExtra);
        }

        var link = await db.ShortLinks.AsNoTracking().SingleOrDefaultAsync(l => l.Code == code);
        if (link is null)
        {
            return new(ClickOutcome.NotFound);
        }

        if (extra != "" && !link.AcceptsExtra)
        {
            return new(ClickOutcome.ExtraNotAccepted);
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        var now = DateTime.UtcNow;
        var updated = await db.ShortLinks
            .Where(l => l.Id == link.Id
                && (l.ExpiresAt == null || l.ExpiresAt > now)
                && (l.ClickLimit == null || l.ClickCount < l.ClickLimit))
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.ClickCount, l => l.ClickCount + 1));
        if (updated == 0)
        {
            return new(ClickOutcome.Expired);
        }

        var today = DateOnly.FromDateTime(DateTime.Now);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO DailyClicks (ShortLinkId, Date, Count) VALUES ({link.Id}, {today}, 1)
            ON CONFLICT (ShortLinkId, Date) DO UPDATE SET Count = Count + 1
            """);
        await transaction.CommitAsync();

        var url = ToAsciiUrl(link.TargetUrl);
        return new(ClickOutcome.Registered, link.AcceptsExtra && extra + query != "" ? AddExtra(url, extra, query) : url);
    }

    public static string? CreateQrCode(ShortLink link)
    {
        try
        {
            using var data = QRCodeGenerator.GenerateQrCode(ToAsciiUrl(link.TargetUrl), QRCodeGenerator.ECCLevel.L);
            using var svg = new SvgQRCode(data);
            return svg.GetGraphic(4, "#000000", "#ffffff", sizingMode: SvgQRCode.SizingMode.ViewBoxAttribute);
        }
        catch (DataTooLongException)
        {
            return null;
        }
    }

    private IQueryable<ShortLink> LinksWithDetails()
    {
        var firstDay = DateOnly.FromDateTime(DateTime.Now).AddDays(1 - StatisticsDays);
        return db.ShortLinks
            .Include(l => l.Tag)
            .Include(l => l.DailyClicks.Where(c => c.Date >= firstDay));
    }

    private async Task<SaveResult> SaveAsync(ShortLink link, LinkRequest request)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();

        link.Code = request.Code ?? (link.Id == 0 ? await GenerateCodeAsync(request.TargetUrl!) : link.Code);
        if (await db.IsNameUsedAsync(link.Code, linkId: link.Id))
        {
            return SaveResult.CodeInUse;
        }

        link.Tag = await db.Tags.SingleOrDefaultAsync(t => t.Id == request.TagId);
        if (request.TagId is not null && link.Tag is null)
        {
            return SaveResult.UnknownTag;
        }

        if (link.TargetUrl != request.TargetUrl)
        {
            link.CheckedAt = null;
            link.CheckError = null;
        }

        link.TargetUrl = request.TargetUrl!;
        link.Title = request.Title ?? new Uri(request.TargetUrl!).Host;
        link.ExpiresAt = request.ExpiresAt?.ToUniversalTime();
        link.ClickLimit = request.ClickLimit;
        link.AcceptsExtra = request.AcceptsExtra;

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is SqliteException { SqliteExtendedErrorCode: UniqueConstraintError })
        {
            return SaveResult.CodeInUse;
        }

        await transaction.CommitAsync();
        return SaveResult.Saved;
    }

    private async Task<string> GenerateCodeAsync(string url)
    {
        var names = SuggestNames(new Uri(url));
        var numbered = Enumerable.Range(2, int.MaxValue - 2).Select(number => $"{names[0]}-{number}");

        foreach (var code in names.Concat(numbered))
        {
            if (!LinkRequest.ReservedCodes.Contains(code) && !await db.IsNameUsedAsync(code))
            {
                return code;
            }
        }

        throw new InvalidOperationException("No short name available.");
    }

    private static string[] SuggestNames(Uri uri)
    {
        if (uri.HostNameType != UriHostNameType.Dns)
        {
            return [ToCode(uri.Host)];
        }

        var labels = uri.IdnHost.ToLowerInvariant().Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (labels.Length > 1 && labels[0] == "www")
        {
            labels = labels[1..];
        }

        var siteIndex = Math.Max(0, labels.Length - 2);
        if (siteIndex > 0 && SecondLevelDomains.Contains(labels[siteIndex]))
        {
            siteIndex--;
        }

        var site = ToCode(labels[siteIndex]);
        return siteIndex == 0 ? [site] : [site, ToCode($"{site}-{labels[siteIndex - 1]}")];
    }

    private static string ToCode(string value)
    {
        var characters = value.Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-').ToArray();
        var code = new string(characters).Trim('-');
        return code.Length > MaxSuggestedLength ? code[..MaxSuggestedLength].TrimEnd('-') : code;
    }

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    private static int? Rank(string typed, string name, string words)
    {
        var (whole, start) = Compare(typed, name);
        var longest = Math.Max(typed.Length, name.Length);
        if (whole <= Math.Max(1, longest / 3) && whole < longest)
        {
            return whole;
        }

        if (typed.Length < 3)
        {
            return null;
        }

        if ($"{name} {words}".Contains(typed))
        {
            return 100;
        }

        var allowed = typed.Length / 3;
        if (start <= allowed)
        {
            return 200 + start;
        }

        return typed.Length > 3 && words.Split(' ').Any(word => word.Length > 2 && Compare(typed, word).Start <= allowed)
            ? 300
            : null;
    }

    private static (int Whole, int Start) Compare(string a, string b)
    {
        var distances = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++)
        {
            for (var j = 0; j <= b.Length; j++)
            {
                if (i == 0 || j == 0)
                {
                    distances[i, j] = i + j;
                    continue;
                }

                var changed = distances[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1);
                distances[i, j] = Math.Min(changed, Math.Min(distances[i - 1, j], distances[i, j - 1]) + 1);
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                {
                    distances[i, j] = Math.Min(distances[i, j], distances[i - 2, j - 2] + 1);
                }
            }
        }

        return (distances[a.Length, b.Length], Enumerable.Range(0, b.Length + 1).Min(j => distances[a.Length, j]));
    }

    private static bool GoesToParent(string extra)
    {
        var decoded = Uri.UnescapeDataString(extra);
        while (decoded != extra)
        {
            extra = decoded;
            decoded = Uri.UnescapeDataString(extra);
        }

        return extra.Split('/', '\\').Contains("..");
    }

    private static string AddExtra(string url, string extra, string query)
    {
        var builder = new UriBuilder(url);
        if (extra != "")
        {
            builder.Path = $"{builder.Path.TrimEnd('/')}/{extra.TrimStart('/')}";
        }

        builder.Query = string.Join('&', new[] { builder.Query.TrimStart('?'), query }.Where(q => q != ""));
        return builder.Uri.AbsoluteUri;
    }

    private static string RemoveTracking(string url)
    {
        var end = url.IndexOf('#') is var hash and >= 0 ? hash : url.Length;
        var start = url.IndexOf('?');
        if (start < 0 || start > end)
        {
            return url;
        }

        var parameters = url[(start + 1)..end].Split('&');
        var kept = parameters.Where(p => !p.StartsWith("utm_", StringComparison.OrdinalIgnoreCase)).ToArray();
        return kept.Length == parameters.Length
            ? url
            : $"{url[..start]}{(kept.Length > 0 ? "?" : "")}{string.Join('&', kept)}{url[end..]}";
    }

    private static string ToAsciiUrl(string url)
    {
        var uri = new Uri(url);
        return new UriBuilder(uri) { Host = uri.IdnHost }.Uri.AbsoluteUri;
    }
}
