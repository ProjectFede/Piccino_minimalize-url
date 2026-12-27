namespace Piccino.Contracts;

public record AutomaticBackupResponse(bool IsEnabled, DateOnly? Last, string Folder);
