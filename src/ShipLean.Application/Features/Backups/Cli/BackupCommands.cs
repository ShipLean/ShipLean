using Microsoft.Extensions.Configuration;
using ShipLean.Backups;
using ShipLean.Backups.Cli;

namespace ShipLean.Application.Features.Backups.Cli;

// The restore verbs of the image (`decrypt-backup`, `restore-blobs`), which come from the backup package. Program.cs
// hands them the arguments before it builds the web host, so they never start the app: the package reads the
// SHIPLEAN_BACKUP_* settings from the configuration, and restore-blobs puts into ShipLean's blob store.
public static class BackupCommands
{
    private static readonly BackupCliOptions Options = new(
        ShipLeanBackups.Options, ShipLeanFileTarget.Open, "SHIPLEAN_BLOB_*", ShipLeanBackups.FilesMode);

    public static bool Handles(string verb) => BackupCli.Handles(verb);

    public static Task<int> RunAsync(IReadOnlyList<string> args, TextReader input, TextWriter output, TextWriter error)
        => RunAsync(args, input, output, error, new ConfigurationBuilder().AddEnvironmentVariables().Build());

    // configuration is the only source of settings: the host's appsettings and user secrets are never read.
    public static Task<int> RunAsync(IReadOnlyList<string> args, TextReader input, TextWriter output, TextWriter error, IConfiguration configuration)
        => BackupCli.RunAsync(args, input, output, error, configuration, Options);
}
