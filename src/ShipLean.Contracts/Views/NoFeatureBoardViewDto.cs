using ShipLean.Contracts.Boards;
using ShipLean.Contracts.Persisted;

namespace ShipLean.Contracts.Views;

// GET of the No Feature board: the project's Taskboard (columns, people rows, parent states and settings, as for
// TaskboardViewDto) over the work NoFeatureSummaryDto counts. Rows are the parentless stories and bugs with their tasks,
// and the row with a null Parent holds the parentless tasks. That row is always there and last, even when empty. Closed
// rows are not limited. No sections.
public sealed record NoFeatureBoardViewDto(
    Guid BoardId,
    NoFeatureSummaryDto Summary,
    IReadOnlyList<TaskboardColumnDto> Columns,
    IReadOnlyList<TaskboardRowDto> Rows,
    IReadOnlyList<TaskboardPersonRowDto> PeopleRows,
    IReadOnlyList<BoardTypeStatesDto> ParentStates,
    IReadOnlyList<StyleRuleJson> StyleRules,
    IReadOnlyList<CardFieldSettingJson> CardFields,
    CardAnnotationsJson Annotations);
