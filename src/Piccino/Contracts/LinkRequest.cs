using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace Piccino.Contracts;

public partial record LinkRequest(
    string? TargetUrl,
    string? Code,
    string? Title,
    int? TagId,
    DateTime? ExpiresAt,
    int? ClickLimit,
    bool AcceptsExtra = false) : IValidatableObject
{
    public static readonly string[] ReservedCodes = ["api", "openapi", "scalar"];

    public string? TargetUrl { get; init; } = Clean(TargetUrl);
    public string? Code { get; init; } = Clean(Code);
    public string? Title { get; init; } = Clean(Title);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!IsValidUrl(TargetUrl))
        {
            yield return new("Enter a valid address starting with http:// or https://.", [nameof(TargetUrl)]);
        }

        if (Code is not null)
        {
            foreach (var error in CheckCode(Code, nameof(Code)))
            {
                yield return error;
            }
        }

        if (Title?.Length > 200)
        {
            yield return new("The title can have up to 200 characters.", [nameof(Title)]);
        }

        if (ClickLimit < 1)
        {
            yield return new("The click limit must be at least 1.", [nameof(ClickLimit)]);
        }
    }

    public static bool IsValidUrl(string? url) => IsWebUrl(url) && !IsWrongIpAddress(new(url!));

    public static bool IsWebUrl(string? url) =>
        url is { Length: <= 2048 }
        && Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    public static IEnumerable<ValidationResult> CheckCode(string code, string member)
    {
        if (!CodePattern().IsMatch(code))
        {
            yield return new("The short name must have 1 to 30 letters, numbers or hyphens.", [member]);
        }
        else if (ReservedCodes.Contains(code, StringComparer.OrdinalIgnoreCase))
        {
            yield return new($"/{code} is reserved by Piccino. Choose another name.", [member]);
        }
    }

    private static bool IsWrongIpAddress(Uri uri) =>
        uri.HostNameType != UriHostNameType.IPv4 && uri.Host.TrimEnd('.').Split('.')[^1].All(char.IsAsciiDigit);

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    [GeneratedRegex(@"^[a-zA-Z0-9-]{1,30}\z")]
    private static partial Regex CodePattern();
}
