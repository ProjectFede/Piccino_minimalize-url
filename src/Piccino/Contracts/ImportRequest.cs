using System.ComponentModel.DataAnnotations;

namespace Piccino.Contracts;

public record ImportRequest(
    [Required(ErrorMessage = "Select at least one link.")]
    [MinLength(1, ErrorMessage = "Select at least one link.")]
    ImportedLink[]? Links);

public record ImportedLink(string? TargetUrl, string? Title);

public record ImportResult(int Added, int Skipped);
