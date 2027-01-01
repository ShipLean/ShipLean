using System.Diagnostics;
using Dapper;
using Microsoft.Extensions.Configuration;
using Npgsql;
using ShipLean.Application.Features.Backups.Config;
using ShipLean.Application.Features.Backups.Runs;
using ShipLean.Application.Identity;
using ShipLean.Application.Storage;
using ShipLean.Backups;
using ShipLean.Backups.Rules;
using ShipLean.Backups.Schedule;
using ShipLean.Contracts;
using ShipLean.Contracts.Backups.Dtos;
using ShipLean.Contracts.Cron;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Refs;
using ShipLean.Core;
using BackupHealth = ShipLean.Contracts.Backups.Dtos.BackupHealth;
using BackupHealthRule = ShipLean.Backups.Rules.BackupHealthRule;
using BackupRunState = ShipLean.Backups.BackupRunState;

namespace ShipLean.Application.Features.Backups.Admin;

// The Backups tab over the backup_settings row and the run log. Saves are optimistic on updated_at, so two saves that
// read the same row can't both hand out the next passphrase generation. Secrets go in through BackupSecrets and come
// out only as the secret key's last four; the passphrase never comes out.
public sealed class BackupAdmin(
    BackupSettingsRows rows,
    IBackupRunStore runStore,
    IBackupLock backupLock,
    IBackupCron cron,
    BackupSettingsRules rules,
    BackupSecrets secrets,
    IBackupDestinationFactory destinations,
    IBackupTrigger trigger,
    BlobStoreChoice blobStore,
    IConfiguration configuration,
    NpgsqlDataSource dataSource,
    TimeProvider time,
    IViewerZone viewerZone) : IBackupAdmin
{
    public const string DefaultCron = "0 2 * * *";
    public const int DefaultKeepCount = 14;
    public const int HistoryRuns = 20;
    public const string ConflictMessage = "Backup settings changed while you were editing. Reload and try again.";
    public const string NothingSaved = "Set up backups first: save a destination, a schedule and a passphrase.";
    public const string BusyMessage = "A backup is already running.";
    public const string NotConfiguredMessage = "Backups are not set up. Save the backup settings first.";

    private const string UsersSql = "SELECT " + UserRefs.Columns + " FROM app_user u WHERE u.id = ANY(@ids)";

    public async Task<BackupSettingsDto> GetAsync(CancellationToken cancellationToken)
        => await PresentAsync(await rows.ReadAsync(cancellationToken), cancellationToken);

    public async Task<BackupSettingsDto> SaveAsync(BackupSaveDto body, Guid userId, CancellationToken cancellationToken)
    {
        var s3 = BackupSaveRules.Destination(body.Destination);
        var expression = BackupSaveRules.Cron(body.Cron, rules);
        var keepCount = BackupSaveRules.KeepCount(body.KeepCount);

        var saved = await rows.ReadAsync(cancellationToken);
        var passphrase = BackupSaveRules.Passphrase(body.Passphrase, saved?.Passphrase is not null);
        var (protectedSecret, secretLast4) = ProtectedSecret(s3, saved);
        var now = time.GetUtcNow();

        var (protectedPassphrase, generation, setAt) = passphrase is null || IsSavedPassphrase(saved, passphrase)
            ? (saved!.Passphrase, saved.PassphraseGeneration, saved.PassphraseSetAt)
            : (secrets.Protect(passphrase), (saved?.PassphraseGeneration ?? 0) + 1, now);

        var row = new BackupSettingsRow(
            body.Enabled,
            BackupStoredDestination.S3Provider,
            Stored(s3).ToJson(),
            protectedSecret,
            secretLast4,
            expression,
            keepCount,
            body.IncludeAttachments,
            protectedPassphrase,
            generation,
            setAt,
            now,
            userId);
        if (!await rows.TryWriteAsync(row, saved?.UpdatedAt, cancellationToken))
        {
            throw ApiException.Conflict(ConflictMessage);
        }
        return await GetAsync(cancellationToken);
    }

    public async Task<BackupTestResultDto> TestAsync(BackupDestinationSaveDto destination, CancellationToken cancellationToken)
    {
        var s3 = BackupSaveRules.Destination(destination);
        var saved = await rows.ReadAsync(cancellationToken);
        var secretKey = PlainSecret(s3, saved);
        var config = new BackupDestinationConfig(
            BackupStoredDestination.S3Provider,
            new S3DestinationConfig(s3.Region, s3.EndpointUrl, s3.Bucket, s3.Prefix, s3.ForcePathStyle, s3.AccessKeyId, secretKey));
        BackupProbeResult probe;
        try
        {
            await using var target = destinations.Create(config);
            probe = await target.ProbeAsync(cancellationToken);
        }
        catch (BackupDestinationException e)
        {
            // The destination could not be made (or refused before writing): nothing was written.
            return new BackupTestResultDto(false, BackupTestStep.Write, e.Message);
        }
        return new BackupTestResultDto(probe.Ok, probe.Ok ? null : Step(probe.Step), probe.Message);
    }

    public Task<CronPreviewDto> PreviewCronAsync(string cron, CancellationToken cancellationToken)
        => Task.FromResult(Preview(cron ?? string.Empty));

    public async Task<BackupRunDto> RunNowAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (await rows.ReadAsync(cancellationToken) is null)
        {
            throw ApiException.NotConfigured(NothingSaved);
        }
        var result = await trigger.RequestAsync(BackupTriggerKind.Manual, userId.ToString(), null, cancellationToken);
        var run = result.Run ?? throw Refused(result.Refusal);
        var users = await UsersAsync([run], cancellationToken);
        return BackupRunLabels.ToDto(run, StartedBy(run, users), time, viewerZone.Zone);
    }

    // The package refuses without throwing; these are the errors the API has always answered with.
    private static Exception Refused(BackupRefusal? refusal) => refusal switch
    {
        BackupRefusal.Busy => ApiException.Conflict(BusyMessage),
        BackupRefusal.NotConfigured => ApiException.NotConfigured(NotConfiguredMessage),
        BackupRefusal.Stopping => new InvalidOperationException(InProcessBackupTrigger.WorkerStoppedError),
        _ => new InvalidOperationException($"A manual backup was refused ({refusal})."),
    };

    private async Task<BackupSettingsDto> PresentAsync(BackupSettingsRow? row, CancellationToken cancellationToken)
    {
        var recent = await runStore.RecentAsync(HistoryRuns, cancellationToken);
        var lastSuccess = await runStore.LastSuccessAsync(cancellationToken);
        var leaseHeld = recent.Count > 0 && recent[0].State == BackupRunState.Running && await backupLock.IsHeldAsync(cancellationToken);
        var users = await UsersAsync(recent, cancellationToken);
        var state = row is null ? null : new BackupScheduleState(row.Enabled, row.Cron, row.UpdatedAt);
        var health = Health(BackupHealthRule.Compute(state, recent, leaseHeld, lastSuccess, cron, time.GetUtcNow()));
        var expression = row?.Cron ?? DefaultCron;
        var lastSuccessAt = lastSuccess?.FinishedAt;
        return new BackupSettingsDto(
            Enabled: row?.Enabled ?? false,
            Destination: row?.Destination is null ? null : Present(row),
            Cron: expression,
            Schedule: Preview(expression),
            KeepCount: row?.KeepCount ?? DefaultKeepCount,
            IncludeAttachments: row?.IncludeAttachments ?? false,
            AttachmentStore: new BackupAttachmentStoreDto(BackupAttachmentStore.Kind(blobStore.Kind), BackupAttachmentStore.InDatabase(blobStore, configuration)),
            PassphraseGeneration: row?.PassphraseGeneration ?? 0,
            PassphraseSetAt: row?.PassphraseSetAt,
            PassphraseSetLabel: Label(row?.PassphraseSetAt),
            Health: health,
            LastSuccessAt: lastSuccessAt,
            LastSuccessLabel: Label(lastSuccessAt),
            Runs: [.. recent.Select(r => BackupRunLabels.ToDto(r, StartedBy(r, users), time, viewerZone.Zone))],
            Regions: BackupRegions.All,
            UpdatedAt: row?.UpdatedAt,
            UpdatedLabel: Label(row?.UpdatedAt));
    }

    private static BackupDestinationDto Present(BackupSettingsRow row)
    {
        var stored = BackupStoredDestination.Parse(row.Destination!);
        return new BackupDestinationDto(
            BackupProvider.S3,
            new S3DestinationDto(stored.Region, stored.EndpointUrl, stored.Bucket, stored.Prefix, stored.ForcePathStyle, stored.AccessKeyId,
                row.DestinationSecret is null ? null : row.SecretLast4));
    }

    // Runs happen in this process, so none is ever queued and no worker can be late.
    private static BackupHealth Health(ShipLean.Backups.BackupHealth health) => health switch
    {
        ShipLean.Backups.BackupHealth.NotConfigured => BackupHealth.NotConfigured,
        ShipLean.Backups.BackupHealth.Running => BackupHealth.Running,
        ShipLean.Backups.BackupHealth.Failing => BackupHealth.Failing,
        ShipLean.Backups.BackupHealth.Overdue => BackupHealth.Overdue,
        ShipLean.Backups.BackupHealth.NeverRun => BackupHealth.NeverRun,
        ShipLean.Backups.BackupHealth.Ok => BackupHealth.Ok,
        _ => throw new UnreachableException($"ShipLean queues no backups, so its health can't be {health}."),
    };

    private CronPreviewDto Preview(string expression)
    {
        var preview = cron.Preview(expression, time.GetUtcNow());
        return new CronPreviewDto(preview.Valid, preview.Error, preview.Description, [.. preview.NextRuns.Select(at => new CronRunDto(at, DisplayDate.Format(at)))]);
    }

    private string? Label(DateTimeOffset? value) => value is { } at ? DisplayDate.Relative(at, time.GetUtcNow(), viewerZone.Zone) : null;

    // secretKey null keeps the saved secret, "" clears it (the rules already made accessKeyId null), a value replaces it.
    // Keeping needs an access key ID to keep it with and a saved secret to keep.
    private (string? Protected, string? LastFour) ProtectedSecret(S3DestinationSaveDto s3, BackupSettingsRow? saved)
    {
        if (s3.SecretKey is { Length: > 0 } secret)
        {
            return (secrets.Protect(secret), BackupSecrets.LastFour(secret));
        }
        if (s3.SecretKey is not null)
        {
            return (null, null);
        }
        var kept = KeptSecret(s3, saved);
        return kept is null ? (null, null) : (kept, saved!.SecretLast4);
    }

    private string? PlainSecret(S3DestinationSaveDto s3, BackupSettingsRow? saved)
    {
        if (s3.SecretKey is not null)
        {
            return s3.SecretKey.Length == 0 ? null : s3.SecretKey;
        }
        if (KeptSecret(s3, saved) is not { } kept)
        {
            return null;
        }
        return secrets.TryUnprotect(kept)
               ?? throw ApiException.Validation("The saved secret key can no longer be read. Enter the secret key again.", BackupSaveRules.SecretKeyField);
    }

    // The saved secret (still protected) that a null secretKey keeps, or null when there are no keys at all.
    private static string? KeptSecret(S3DestinationSaveDto s3, BackupSettingsRow? saved)
    {
        var savedSecret = saved?.DestinationSecret;
        if (s3.AccessKeyId is null)
        {
            return savedSecret is null
                ? null
                : throw ApiException.Validation("Enter the access key ID, or remove the keys to use the AWS default credential chain.", BackupSaveRules.AccessKeyIdField);
        }
        return savedSecret ?? throw ApiException.Validation("Enter the secret key for this access key ID.", BackupSaveRules.SecretKeyField);
    }

    // A saved passphrase the key ring can no longer open counts as different, so typing it again starts a new generation.
    private bool IsSavedPassphrase(BackupSettingsRow? saved, string passphrase)
        => saved?.Passphrase is { } current && string.Equals(secrets.TryUnprotect(current), passphrase, StringComparison.Ordinal);

    private static BackupStoredDestination Stored(S3DestinationSaveDto s3)
        => new(s3.Region, s3.EndpointUrl, s3.Bucket, s3.Prefix, s3.ForcePathStyle, s3.AccessKeyId);

    private static BackupTestStep Step(string? step) => step switch
    {
        BackupProbeResult.WriteStep => BackupTestStep.Write,
        BackupProbeResult.ReadStep => BackupTestStep.Read,
        BackupProbeResult.DeleteStep => BackupTestStep.Delete,
        _ => throw new InvalidOperationException($"A failed probe named no known step ({step})."),
    };

    // RequestedBy is the app_user id the run was started with.
    private static UserRef? StartedBy(BackupRun run, IReadOnlyDictionary<Guid, UserRef> users)
        => run.RequestedBy is { } id && users.TryGetValue(Guid.Parse(id), out var user) ? user : null;

    private async Task<IReadOnlyDictionary<Guid, UserRef>> UsersAsync(IReadOnlyList<BackupRun> runs, CancellationToken cancellationToken)
    {
        var ids = runs.Where(r => r.RequestedBy is not null).Select(r => Guid.Parse(r.RequestedBy!)).Distinct().ToArray();
        if (ids.Length == 0)
        {
            return new Dictionary<Guid, UserRef>();
        }
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var users = await connection.QueryAsync<UserRef>(new CommandDefinition(UsersSql, new { ids }, cancellationToken: cancellationToken));
        return users.ToDictionary(u => u.Id);
    }
}
