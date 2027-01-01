using System.Text.Json;
using ShipLean.Contracts.Persisted;

namespace ShipLean.TestSupport.Contracts.Criteria;

// One entry of criteria-contract-cases.json. Item holds field values by field id; Matches is null for an invalid case.
// SprintsOn is the project's sprints setting. Matches is what a filter answers; RuleMatches, given when sprints are off,
// is what a card style or swimlane rule answers.
public sealed record CriteriaCase(string Name, CriteriaJson Criteria, JsonElement Item, bool Valid, bool? Matches, bool SprintsOn = true, bool? RuleMatches = null);
