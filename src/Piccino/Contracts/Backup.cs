using System.ComponentModel.DataAnnotations;
using Piccino.Models;

namespace Piccino.Contracts;

public record Backup(BackupTag[] Tags, BackupLink[] Links, BackupGroup[] Groups, string[]? Pinned = null);

public record BackupTag(string Name, TagColor Color) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) =>
        new TagRequest(Name).Validate(validationContext);
}

public record BackupLink(
    string Code,
    string TargetUrl,
    string Title,
    DateTime CreatedAt,
    DateTime? ExpiresAt,
    int? ClickLimit,
    [Range(0, int.MaxValue)] int ClickCount,
    string? Tag,
    DailyClicksResponse[] DailyClicks,
    bool AcceptsExtra = false,
    bool IsKept = false) : IValidatableObject
{
    public bool CanRestore() => LinkRequest.IsValidUrl(TargetUrl) || !LinkRequest.IsWebUrl(TargetUrl);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) => CanRestore()
        ? new LinkRequest(TargetUrl, null, Title, null, ExpiresAt, ClickLimit)
            .Validate(validationContext)
            .Concat(LinkRequest.CheckCode(Code, nameof(Code)))
        : [];
}

public record BackupGroup(string Name, string[] Links) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) =>
        LinkRequest.CheckCode(Name, nameof(Name));
}
