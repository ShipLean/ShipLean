namespace ShipLean.Contracts.Demos;

// Numbers and AgentSaid were added for the phone design (SHIP-1810 P7 and P5); StatusMessage still carries the whole sentence.
// AnalyticsWarning is set only on a Ready demo whose chapters file says its analytics were unreachable.
// Notices is empty when there is nothing to say.
public sealed record SprintDemoDto(
    Guid SprintId,
    string SprintName,
    SprintDemoStatus Status,
    string? StatusMessage,
    SprintDemoRunDto? Run,
    SprintDemoVideoDto? Video,
    IReadOnlyList<SprintDemoChapterDto> Chapters,
    IReadOnlyList<SprintDemoFeatureDto> Features,
    string? ScriptHtml,
    SprintDemoYouTubeDto YouTube,
    SprintDemoActionsDto Actions,
    SprintDemoNumbersDto Numbers,
    SprintDemoAgentSaidDto? AgentSaid,
    string? AnalyticsWarning,
    IReadOnlyList<DemoNoticeDto> Notices);
