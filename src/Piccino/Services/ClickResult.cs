namespace Piccino.Services;

public enum ClickOutcome
{
    Registered,
    NotFound,
    Expired,
    ExtraNotAccepted,
    InvalidExtra
}

public record ClickResult(ClickOutcome Outcome, string? TargetUrl = null);
