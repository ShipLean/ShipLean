using ShipLean.Contracts.Attachments;
using ShipLean.WebApi.Features.Mcp.Planning.Capture;

namespace ShipLean.WebApi.Features.Mcp.Planning;

// The names of the live files on the Feature a plan goes under, listed once for a preview. Names are compared ignoring letter case.
public sealed class PlanFeatureFiles
{
    private readonly HashSet<string> _names;

    private PlanFeatureFiles(string key, HashSet<string> names)
    {
        Key = key;
        _names = names;
    }

    public string Key { get; }

    public bool Has(string name) => _names.Contains(name);

    public static async Task<PlanFeatureFiles> ReadAsync(IAttachmentStore attachments, CapturePlanTarget feature, CancellationToken cancellationToken)
    {
        var files = await attachments.ListAsync(feature.Id, cancellationToken);
        return new PlanFeatureFiles(feature.Key, files.Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase));
    }
}
