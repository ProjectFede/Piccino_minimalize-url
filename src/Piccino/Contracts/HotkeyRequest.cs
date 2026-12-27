using System.ComponentModel.DataAnnotations;

namespace Piccino.Contracts;

public record HotkeyRequest(
    [Required]
    [RegularExpression(@"(Ctrl\+Alt\+Shift|Ctrl\+Alt|Ctrl\+Shift|Alt\+Shift)\+[A-Z0-9]",
        ErrorMessage = "Use two of Ctrl, Alt and Shift, plus a letter or a number.")]
    string Keys);
