using System.ComponentModel.DataAnnotations;

namespace Piccino.Contracts;

public record DeleteLinksRequest(
    [Required(ErrorMessage = "Select at least one link.")]
    [MinLength(1, ErrorMessage = "Select at least one link.")]
    int[]? Ids);

public record ChangeTagRequest(
    [Required(ErrorMessage = "Select at least one link.")]
    [MinLength(1, ErrorMessage = "Select at least one link.")]
    int[]? Ids,
    int? TagId);

public record PinLinksRequest(
    [Required(ErrorMessage = "Choose the links to pin.")]
    [MaxLength(PinLinksRequest.MaxLinks, ErrorMessage = "You can pin up to 5 links. Unpin one first.")]
    int[]? Ids)
{
    public const int MaxLinks = 5;
}
