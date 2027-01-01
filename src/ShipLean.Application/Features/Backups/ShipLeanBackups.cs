using ShipLean.Backups;

namespace ShipLean.Application.Features.Backups;

/// <summary>
/// ShipLean's names for the backup package. Backups already made are found and restored by these names, so none may change.
/// </summary>
public static class ShipLeanBackups
{
    public static readonly BackupsOptions Options = new("shiplean", "ShipLean", "SHIPLEAN_BACKUP_")
    {
        FilesName = "attachments",
    };

    /// <summary>How attachments are stored. The file source and the restore commands must agree on it.</summary>
    public const FileCopyMode FilesMode = FileCopyMode.OneObjectPerFile;
}
