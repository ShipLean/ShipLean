using Agoda.IoC.Core;
using ShipLean.Contracts.Attachments;
using ShipLean.Contracts.Errors;
using ShipLean.Contracts.Projects;
using ShipLean.Contracts.TaskChanges;
using ShipLean.WebApi.Features.Mcp.Planning.Capture;
using ShipLean.WebApi.Features.Mcp.Tools.Planning;

namespace ShipLean.WebApi.Features.Mcp.Planning;

// The checks of a plan's tasks against the repository it works in (the repo argument), run by the capture_plan preview after
// the shape rules: PlanQuoteCheck and PlanOwnedSpecCheck. PlanMockupCheck runs with them and needs no repository: it reads the project's UI source
// folders and the files on the Feature the plan goes under. A repository the code host can't read (repo_unreadable) is a warning, not an error, so a
// token problem doesn't block planning.
[RegisterPerRequest]
public sealed class PlanCodeChecks(ICodeHost host, IRepoAddresses addresses, IAttachmentStore attachments, IProjectSettings settings)
{
    public async Task<IReadOnlyList<PlanFinding>> CheckAsync(CapturePlanInput plan, Guid projectId, CapturePlanTarget? feature, CancellationToken cancellationToken)
    {
        var findings = new List<PlanFinding>();
        PlanRepoFiles? files = null;
        var unreadable = false;
        if (!string.IsNullOrWhiteSpace(plan.Repo))
        {
            try
            {
                files = new PlanRepoFiles(host, await addresses.ParseAsync(plan.Repo, cancellationToken), plan.SharedBranch!);
            }
            catch (ApiException exception) when (exception.Code == ApiErrorCodes.RepoUnreadable)
            {
                unreadable = true;
            }
        }

        if (!unreadable)
        {
            await PlanQuoteCheck.CheckAsync(plan, files, findings, cancellationToken);
            await PlanOwnedSpecCheck.CheckAsync(plan, files, findings, cancellationToken);
        }

        // Files on the Feature need no repository, so they are checked when the code host can't read it too.
        var folders = await settings.UiSourceFoldersAsync(projectId, cancellationToken);
        var featureFiles = feature is null ? null : await PlanFeatureFiles.ReadAsync(attachments, feature, cancellationToken);
        PlanMockupCheck.Check(plan, folders, featureFiles, findings);

        if (unreadable || files is { Unreadable: true })
        {
            findings.Add(new PlanFinding(PlanFindingSeverity.Warning, "repo",
                $"ShipLean can't read {plan.Repo} on its code host (repo_unreadable), so the briefs' quotes and the tasks' owned files were not checked against it. Check the address, or ask an instance admin about the GitHub or GitLab token."));
        }

        return findings;
    }
}
