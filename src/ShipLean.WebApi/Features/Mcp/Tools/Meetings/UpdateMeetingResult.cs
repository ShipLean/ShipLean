using System.Text.Json.Serialization;
using ShipLean.Contracts.Mcp;

namespace ShipLean.WebApi.Features.Mcp.Tools.Meetings;

public sealed record UpdateMeetingResult(
    string? Project,
    string OpenUrl,
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("revision")] int Revision,
    [property: JsonPropertyName("transcript_replaced")] bool TranscriptReplaced,
    [property: JsonPropertyName("summary_replaced")] bool SummaryReplaced,
    [property: JsonPropertyName("message")] string Message) : McpResult(Project, OpenUrl);
