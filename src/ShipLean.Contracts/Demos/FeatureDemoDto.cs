using ShipLean.Contracts.Refs;

namespace ShipLean.Contracts.Demos;

// A Feature's demo as the Demo page and section show it. Band, the labels and the messages are whole sentences made by the server. Run, Video, Chapters,
// YouTube and AgentSaid have the sprint demo's shapes. FinishedLabel is the day the Feature finished (null while it isn't finished), BuiltInLabel
// how long it took (null when nobody started work). Closed and Total count Covered: the Feature's stories and bugs.
// Notices is empty when there is nothing to say.
public sealed record FeatureDemoDto(
    string FeatureKey,
    string FeatureTitle,
    StateRef State,
    bool Show,
    FeatureDemoStatus Status,
    FeatureDemoBandDto Band,
    SprintDemoRunDto? Run,
    SprintDemoVideoDto? Video,
    IReadOnlyList<SprintDemoChapterDto> Chapters,
    string? ScriptHtml,
    SprintDemoYouTubeDto YouTube,
    FeatureDemoActionsDto Actions,
    SprintDemoAgentSaidDto? AgentSaid,
    string? AnalyticsWarning,
    string? FinishedLabel,
    string? BuiltInLabel,
    int Closed,
    int Total,
    bool FromBeforeReopen,
    IReadOnlyList<FeatureDemoCoveredDto> Covered,
    IReadOnlyList<DemoNoticeDto> Notices);
