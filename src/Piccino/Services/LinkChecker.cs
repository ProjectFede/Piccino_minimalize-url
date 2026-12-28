using Microsoft.EntityFrameworkCore;
using Piccino.Contracts;
using Piccino.Data;

namespace Piccino.Services;

public class LinkChecker(PiccinoDbContext db, IHttpClientFactory clients)
{
    public const string ClientName = "links";

    private const int SitesAtOnce = 5;
    private const int MaxRedirects = 5;
    private const int NoAnswer = 0;

    public async Task<CheckResult?> CheckAsync(CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var links = await db.ShortLinks.AsNoTracking()
            .Where(l => (l.ExpiresAt == null || l.ExpiresAt > now) && (l.ClickLimit == null || l.ClickCount < l.ClickLimit))
            .Select(l => new { l.Id, l.TargetUrl })
            .ToListAsync(cancellationToken);
        var sites = links.Where(l => !new Uri(l.TargetUrl).IsLoopback).ToList();
        var errors = new int?[sites.Count];

        await Parallel.ForAsync(
            0,
            sites.Count,
            new ParallelOptions { MaxDegreeOfParallelism = SitesAtOnce, CancellationToken = cancellationToken },
            async (index, token) => errors[index] = await FindErrorAsync(new Uri(sites[index].TargetUrl), token));

        if (sites.Count > 1 && errors.All(e => e == NoAnswer))
        {
            return null;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        foreach (var (site, error) in sites.Zip(errors))
        {
            await db.ShortLinks
                .Where(l => l.Id == site.Id && l.TargetUrl == site.TargetUrl)
                .ExecuteUpdateAsync(
                    s => s.SetProperty(l => l.CheckedAt, now).SetProperty(l => l.CheckError, error), cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new(sites.Count, errors.Count(e => e is not null));
    }

    private async Task<int?> FindErrorAsync(Uri address, CancellationToken cancellationToken)
    {
        using var client = clients.CreateClient(ClientName);
        try
        {
            var page = address;
            for (var i = 0; i <= MaxRedirects; i++)
            {
                using var response = await client.GetAsync(page, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                var status = (int)response.StatusCode;
                if (status is StatusCodes.Status404NotFound or StatusCodes.Status410Gone)
                {
                    return status;
                }

                if (status is < 300 or >= 400
                    || !Uri.TryCreate(page, response.Headers.Location, out var next)
                    || (next.Scheme != Uri.UriSchemeHttp && next.Scheme != Uri.UriSchemeHttps)
                    || !next.Host.Equals(address.Host, StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                page = next;
            }

            return null;
        }
        catch (HttpRequestException exception)
        {
            return exception.HttpRequestError is HttpRequestError.NameResolutionError or HttpRequestError.ConnectionError
                ? NoAnswer
                : null;
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return NoAnswer;
        }
    }
}
