using System.Diagnostics;
using ShipLean.Backups;
using ShipLean.Backups.Rules;
using ShipLean.Contracts.Backups.Dtos;
using ShipLean.Contracts.Errors;

namespace ShipLean.Application.Features.Backups.Admin;

// The backup package's settings rules, with its errors as validation ApiExceptions whose Field is the DTO path. Only
// ShipLean knows what a value left out means, so the missing blocks and the saved values are decided here or by
// BackupAdmin.
public static class BackupSaveRules
{
    public const string DestinationField = "destination";
    public const string ProviderField = "destination.provider";
    public const string S3Field = "destination.s3";
    public const string BucketField = "destination.s3.bucket";
    public const string RegionField = "destination.s3.region";
    public const string EndpointField = "destination.s3.endpointUrl";
    public const string PrefixField = "destination.s3.prefix";
    public const string AccessKeyIdField = "destination.s3.accessKeyId";
    public const string SecretKeyField = "destination.s3.secretKey";
    public const string CronField = "cron";
    public const string KeepCountField = "keepCount";
    public const string PassphraseField = "passphrase";

    // The destination trimmed and normalised: a blank endpoint or access key ID is null, a non-empty prefix ends in "/".
    // SecretKey stays as sent: null keeps the saved one, "" clears it.
    public static S3DestinationSaveDto Destination(BackupDestinationSaveDto? destination)
    {
        if (destination is null)
        {
            throw ApiException.Validation("Choose where backups go.", DestinationField);
        }
        var s3 = destination.Provider switch
        {
            BackupProvider.S3 => destination.S3 ?? throw ApiException.Validation("Enter the S3 settings.", S3Field),
            _ => throw ApiException.Validation("Choose a supported destination.", ProviderField),
        };
        var checkedS3 = Checked(BackupSettingsRules.Destination(new BackupDestinationConfig(
            BackupDestinationConfig.S3Provider,
            new S3DestinationConfig(s3.Region, s3.EndpointUrl, s3.Bucket, s3.Prefix, s3.ForcePathStyle, s3.AccessKeyId, s3.SecretKey)))).S3!;
        return new S3DestinationSaveDto(
            checkedS3.Region, checkedS3.EndpointUrl, checkedS3.Bucket, checkedS3.Prefix, checkedS3.ForcePathStyle,
            checkedS3.AccessKeyId, checkedS3.SecretKey);
    }

    public static string Cron(string? cron, BackupSettingsRules rules) => Checked(rules.Cron(cron));

    public static int KeepCount(int keepCount) => Checked(BackupSettingsRules.KeepCount(keepCount));

    // A new passphrase as typed, or null to keep the saved one.
    public static string? Passphrase(string? passphrase, bool saved)
        => passphrase is null && saved ? null : Checked(BackupSettingsRules.Passphrase(passphrase));

    private static T Checked<T>(BackupRuleResult<T> result)
        => result.Error is { } error ? throw ApiException.Validation(error.Message, FieldPath(error.Field)) : result.Value!;

    // No folder field: ShipLean only sends the package an S3 destination.
    private static string FieldPath(string field) => field switch
    {
        BackupSettingsRules.ProviderField => ProviderField,
        BackupSettingsRules.BucketField => BucketField,
        BackupSettingsRules.RegionField => RegionField,
        BackupSettingsRules.EndpointUrlField => EndpointField,
        BackupSettingsRules.PrefixField => PrefixField,
        BackupSettingsRules.AccessKeyIdField => AccessKeyIdField,
        BackupSettingsRules.SecretKeyField => SecretKeyField,
        BackupSettingsRules.CronField => CronField,
        BackupSettingsRules.KeepCountField => KeepCountField,
        BackupSettingsRules.PassphraseField => PassphraseField,
        _ => throw new UnreachableException($"The backup package named an unknown field ({field})."),
    };
}
