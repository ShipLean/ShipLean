// Inspection's test ids (SHIP-1398 K9), the twin of ShipLean.Client/src/features/inspectionMetrics/testIds.ts (TestIdPinTests).
namespace ShipLean.TestSupport.TestIds;

public static class InspectionMetricsTestIds
{
    // Page and shared parts
    public const string Page = "inspection-metrics-page";
    public const string Header = "inspection-metrics-header";
    public const string HeaderTitle = "inspection-metrics-header-title";
    public const string Caveat = "inspection-metrics-caveat";
    public const string Loading = "inspection-metrics-loading";
    public const string Error = "inspection-metrics-error";
    public const string ErrorRetry = "inspection-metrics-error-retry";
    public const string Empty = "inspection-metrics-empty";
    public const string NoWork = "inspection-metrics-no-work";
    public const string NoWeeksInRange = "inspection-metrics-no-weeks-in-range";
    public const string ViewTabs = "inspection-metrics-view-tabs";
    public const string ViewTab = "inspection-metrics-view-tab";
    public const string RangePicker = "inspection-metrics-range-picker";
    public const string RangeOption = "inspection-metrics-range-option";
    public const string CutPicker = "inspection-metrics-cut-picker";
    public const string CutOption = "inspection-metrics-cut-option";
    public const string CoverageBanner = "inspection-metrics-coverage-banner";
    public const string CoverageBannerLink = "inspection-metrics-coverage-banner-link";

    // Menu
    public const string MenuItem = "inspection-metrics-menu-item";
    public const string MenuOverview = "inspection-metrics-menu-overview";
    public const string MenuLeadTime = "inspection-metrics-menu-lead-time";

    // Overview
    public const string Overview = "inspection-metrics-overview";
    public const string OverviewLeadCard = "inspection-metrics-overview-lead-card";
    public const string OverviewLeadCardValue = "inspection-metrics-overview-lead-card-value";
    public const string OverviewLeadCardChange = "inspection-metrics-overview-lead-card-change";
    public const string OverviewLeadCardSoFar = "inspection-metrics-overview-lead-card-so-far";
    public const string OverviewLongest = "inspection-metrics-overview-longest";
    public const string OverviewLongestRow = "inspection-metrics-overview-longest-row";

    // Lead-time chart
    public const string Chart = "inspection-metrics-chart";
    public const string ChartBar = "inspection-metrics-chart-bar";
    public const string ChartDot = "inspection-metrics-chart-dot";
    public const string ChartDotLabel = "inspection-metrics-chart-dot-label";
    public const string ChartSoFar = "inspection-metrics-chart-so-far";
    public const string ChartAxisName = "inspection-metrics-chart-axis-name";
    public const string ChartEmpty = "inspection-metrics-chart-empty";

    // Lead time
    public const string LeadTime = "inspection-metrics-lead-time";
    public const string LeadTimeRule = "inspection-metrics-lead-time-rule";
    public const string LeadTimeRuleDrawing = "inspection-metrics-lead-time-rule-drawing";
    public const string Longest = "inspection-metrics-longest";
    public const string LongestRow = "inspection-metrics-longest-row";
    public const string PeriodRows = "inspection-metrics-period-rows";
    public const string PeriodRow = "inspection-metrics-period-row";
    public const string PeriodRowSplit = "inspection-metrics-period-row-split";
    public const string SplitSegment = "inspection-metrics-split-segment";
    public const string QuarterRow = "inspection-metrics-quarter-row";
    public const string CutTable = "inspection-metrics-cut-table";
    public const string CutRow = "inspection-metrics-cut-row";
    public const string CutCell = "inspection-metrics-cut-cell";
    public const string CutName = "inspection-metrics-cut-name";
    public const string LeftOut = "inspection-metrics-left-out";
    public const string LeftOutRow = "inspection-metrics-left-out-row";

    // One sprint
    public const string Period = "inspection-metrics-period";
    public const string PeriodHeader = "inspection-metrics-period-header";
    public const string PeriodStats = "inspection-metrics-period-stats";
    public const string PeriodTabs = "inspection-metrics-period-tabs";
    public const string PeriodTabTasks = "inspection-metrics-period-tab-tasks";
    public const string PeriodTabFeatures = "inspection-metrics-period-tab-features";
    public const string TaskRows = "inspection-metrics-task-rows";
    public const string TaskRow = "inspection-metrics-task-row";
    public const string TaskRowEndedBy = "inspection-metrics-task-row-ended-by";
    public const string FeatureRows = "inspection-metrics-feature-rows";
    public const string FeatureRow = "inspection-metrics-feature-row";
    public const string Rail = "inspection-metrics-rail";
    public const string RailSegment = "inspection-metrics-rail-segment";
    public const string RailEvent = "inspection-metrics-rail-event";
    public const string RailNotCounted = "inspection-metrics-rail-not-counted";
    public const string RailTimelineLink = "inspection-metrics-rail-timeline-link";
    public const string RailEmpty = "inspection-metrics-rail-empty";

    // JSON for agents
    public const string Json = "inspection-metrics-json";
    public const string JsonCopy = "inspection-metrics-json-copy";
    public const string JsonBody = "inspection-metrics-json-body";

    // Review round 1 appends
    public const string PeriodPrev = "inspection-metrics-period-prev";
    public const string PeriodNext = "inspection-metrics-period-next";
    public const string PeriodBack = "inspection-metrics-period-back";
    public const string PeriodQuarter = "inspection-metrics-period-quarter";
    public const string CoverageChip = "inspection-metrics-coverage-chip";
    public const string HeaderJsonLink = "inspection-metrics-header-json-link";
    public const string RailOpenItem = "inspection-metrics-rail-open-item";
    public const string TaskRowReviews = "inspection-metrics-task-row-reviews";
    public const string TaskRowCommits = "inspection-metrics-task-row-commits";
    public const string JsonBack = "inspection-metrics-json-back";

    // Quality (QT0, SHIP-1398 QK6): the Quality view, the Overview quality card and the menu item
    public const string MenuQuality = "inspection-metrics-menu-quality";
    public const string Quality = "inspection-metrics-quality";
    public const string QualityEmpty = "inspection-metrics-quality-empty";
    public const string QualityCard = "inspection-metrics-quality-card";
    public const string QualityCardValue = "inspection-metrics-quality-card-value";
    public const string QualityChart = "inspection-metrics-quality-chart";
    public const string QualityChartBar = "inspection-metrics-quality-chart-bar";
    public const string QualityPeriodRows = "inspection-metrics-quality-period-rows";
    public const string QualityPeriodRow = "inspection-metrics-quality-period-row";
    public const string QualityQuarterRow = "inspection-metrics-quality-quarter-row";
    public const string QualityBugRows = "inspection-metrics-quality-bug-rows";
    public const string QualityBugRow = "inspection-metrics-quality-bug-row";
    public const string QualityBugCausedBy = "inspection-metrics-quality-bug-caused-by";
    public const string QualityBugAddCausedBy = "inspection-metrics-quality-bug-add-caused-by";
    public const string QualityBugFoundBeforeRelease = "inspection-metrics-quality-bug-found-before-release";
    public const string OverviewQualityCard = "inspection-metrics-overview-quality-card";
    public const string OverviewQualityCardValue = "inspection-metrics-overview-quality-card-value";
    public const string OverviewQualityCardChange = "inspection-metrics-overview-quality-card-change";
    public const string OverviewQualityCardSoFar = "inspection-metrics-overview-quality-card-so-far";
    public const string OverviewQualityBySprint = "inspection-metrics-overview-quality-by-sprint";
    public const string OverviewQualityEmpty = "inspection-metrics-overview-quality-empty";
    // QT5 append: one severity's part of a sprint's bar
    public const string QualityChartSegment = "inspection-metrics-quality-chart-segment";
    public const string QualityLegendFound = "inspection-metrics-quality-legend-found";

    // Cost (CT0, SHIP-1398 CK4): the Cost view, the Overview tokens card and the menu item
    public const string MenuCost = "inspection-metrics-menu-cost";
    public const string Cost = "inspection-metrics-cost";
    public const string CostOff = "inspection-metrics-cost-off";
    public const string CostUnavailable = "inspection-metrics-cost-unavailable";
    public const string CostCard = "inspection-metrics-cost-card";
    public const string CostCardValue = "inspection-metrics-cost-card-value";
    public const string CostChart = "inspection-metrics-cost-chart";
    public const string CostChartBar = "inspection-metrics-cost-chart-bar";
    public const string CostPeriodRows = "inspection-metrics-cost-period-rows";
    public const string CostPeriodRow = "inspection-metrics-cost-period-row";
    public const string CostQuarterRow = "inspection-metrics-cost-quarter-row";
    public const string CostNotKept = "inspection-metrics-cost-not-kept";
    public const string CostMostTokensRows = "inspection-metrics-cost-most-tokens-rows";
    public const string CostMostTokensRow = "inspection-metrics-cost-most-tokens-row";
    public const string CostFeatureRows = "inspection-metrics-cost-feature-rows";
    public const string CostFeatureRow = "inspection-metrics-cost-feature-row";
    public const string OverviewTokensCard = "inspection-metrics-overview-tokens-card";
    public const string OverviewTokensCardValue = "inspection-metrics-overview-tokens-card-value";
    public const string OverviewTokensCardChange = "inspection-metrics-overview-tokens-card-change";
    public const string OverviewTokensCardSoFar = "inspection-metrics-overview-tokens-card-so-far";
    public const string OverviewTokensEmpty = "inspection-metrics-overview-tokens-empty";
    // CT4 append: each of the Cost view's three cards, and a Most tokens row's link
    public const string CostCardPerTask = "inspection-metrics-cost-card-per-task";
    public const string CostCardPerMergedPr = "inspection-metrics-cost-card-per-merged-pr";
    public const string CostCardWithRuns = "inspection-metrics-cost-card-with-runs";
    public const string CostMostTokensLink = "inspection-metrics-cost-most-tokens-link";
}
