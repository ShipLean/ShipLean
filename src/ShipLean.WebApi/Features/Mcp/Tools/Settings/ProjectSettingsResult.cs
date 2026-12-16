using System.Text.Json.Serialization;
using ShipLean.Contracts.Mcp;

namespace ShipLean.WebApi.Features.Mcp.Tools.Settings;

// A project's settings. With a section asked for, only that one is set. Inspection is null while it is off for the instance.
internal sealed record ProjectSettingsResult(
    string? Project,
    string OpenUrl,
    [property: JsonPropertyName("can_edit")] bool CanEdit,
    [property: JsonPropertyName("general")] GeneralSettingsLine? General,
    [property: JsonPropertyName("sprints")] SprintSettingsLine? Sprints,
    [property: JsonPropertyName("states")] IReadOnlyList<StateSettingsLine>? States,
    [property: JsonPropertyName("members")] IReadOnlyList<MemberSettingsLine>? Members,
    [property: JsonPropertyName("issue_intake")] IssueIntakeSettingsLine? IssueIntake,
    [property: JsonPropertyName("demos")] DemoSettingsLine? Demos,
    [property: JsonPropertyName("youtube")] YouTubeSettingsLine? YouTube,
    [property: JsonPropertyName("inspection")] InspectionSettingsLine? Inspection) : McpResult(Project, OpenUrl);
