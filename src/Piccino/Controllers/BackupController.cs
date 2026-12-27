using Microsoft.AspNetCore.Mvc;
using Piccino.Contracts;
using Piccino.Services;

namespace Piccino.Controllers;

[ApiController]
[Route("api/backup")]
public class BackupController(BackupService backups, AutomaticBackup automatic) : ControllerBase
{
    [HttpGet]
    public Task<Backup> Create() => backups.CreateAsync();

    [HttpPost]
    public Task<ImportResult> Restore(Backup backup) => backups.RestoreAsync(backup);

    [HttpGet("automatic")]
    public AutomaticBackupResponse GetAutomatic() => new(automatic.IsEnabled, automatic.Last, automatic.Folder);

    [HttpPut("automatic")]
    public async Task<IActionResult> EnableAutomatic()
    {
        await automatic.EnableAsync();
        return NoContent();
    }

    [HttpDelete("automatic")]
    public IActionResult DisableAutomatic()
    {
        automatic.Disable();
        return NoContent();
    }
}
